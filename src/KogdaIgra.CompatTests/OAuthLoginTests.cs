using System.Collections.Specialized;
using System.Text.Json;
using System.Web;

namespace KogdaIgra.CompatTests;

/// <summary>
/// Контракт входа через JoinRPG — <c>/login/joinrpg/</c>.
/// Authorization Code flow с PKCE; учётные записи сопоставляются по адресу почты.
/// <para>
/// Сервер входа подменён: его адрес — настройка сайта, поэтому харнесс поднимает свой по обычному HTTP.
/// Сертификат не нужен, PHP-код не меняется.
/// </para>
/// </summary>
[ClassDataSource<SiteFixture>(Shared = SharedType.PerTestSession)]
public class OAuthLoginTests(SiteFixture site)
{
    [Before(HookType.Test)]
    [After(HookType.Test)]
    public async Task ResetDatabase()
    {
        if (site.StartupFailure is null)
        {
            await site.ResetDatabaseAsync();
        }
    }

    /// <summary>
    /// Начатый вход: клиент с живой сессией и то, что сайт отправил на сервер входа. Адрес возврата берётся
    /// оттуда же, как его взял бы настоящий сервер: у PHP и порта он разный (docs/divergences.md).
    /// </summary>
    private sealed record LoginAttempt(HttpClient Client, NameValueCollection Query) : IDisposable
    {
        public string State => Query["state"]!;

        public string RedirectUri => Query["redirect_uri"]!;

        /// <summary>Возврат с сервера входа. Поддельный сервер отдаст nonce обратно в id_token; PHP его не шлёт.</summary>
        public Task<HttpResponseMessage> ReturnAsync(string code, string? state = null)
            => Client.GetAsync(
                $"{RedirectUri}?code={Uri.EscapeDataString($"{code}~{Query["nonce"]}")}&state={Uri.EscapeDataString(state ?? State)}");

        public void Dispose() => Client.Dispose();
    }

    /// <summary>Проходит первый шаг. Без него обратный вызов отвергается: сравнивать state будет не с чем.</summary>
    private async Task<LoginAttempt> StartLoginAsync()
    {
        var client = site.CreateClient(followRedirects: false);
        using var response = await client.GetAsync("/login/joinrpg/");
        return new LoginAttempt(client, HttpUtility.ParseQueryString(response.Headers.Location!.Query));
    }

    private async Task<long> UserCountAsync(string email)
        => await Database.CountAsync(site.ConnectionString, "users", $"email = '{email}'");

    [Test]
    public async Task LoginRedirectsToAuthorizationEndpointWithPkce()
    {
        site.SkipIfUnavailable();

        using var client = site.CreateClient(followRedirects: false);
        using var response = await client.GetAsync("/login/joinrpg/");

        await Assert.That((int)response.StatusCode).IsEqualTo(302);

        var location = response.Headers.Location!;
        var query = HttpUtility.ParseQueryString(location.Query);

        await Assert.That(location.AbsolutePath).IsEqualTo("/connect/authorize");
        await Assert.That(query["client_id"]).IsEqualTo(SiteFixture.OAuthClientId);
        await Assert.That(query["response_type"]).IsEqualTo("code");
        await Assert.That(query["code_challenge_method"]).IsEqualTo("S256");
        await Assert.That(new Uri(query["redirect_uri"]!).Authority).IsEqualTo(site.BaseUrl.Authority);

        // Без scope email сервер не сообщит почту, а учётка ищется по ней.
        var scopes = query["scope"]!.Split(' ');
        await Assert.That(scopes).Contains("openid");
        await Assert.That(scopes).Contains("email");

        // Точные значения у порта задаёт общий пакет (docs/divergences.md), а контракт PHP закреплён целиком.
        if (CurrentTarget.Value == CompatTarget.Php)
        {
            await Assert.That(query["scope"]).IsEqualTo("openid email");
            await Assert.That(query["redirect_uri"]).IsEqualTo($"http://{site.BaseUrl.Authority}/login/joinrpg/");
        }

        // state и challenge генерируются из случайных байтов и кодируются
        // в base64url — без символов +, / и хвостовых =.
        foreach (var name in new[] { "state", "code_challenge" })
        {
            var value = query[name]!;
            await Assert.That(value).IsNotEmpty();
            await Assert.That(value).DoesNotContain("+");
            await Assert.That(value).DoesNotContain("/");
            await Assert.That(value).DoesNotContain("=");
        }
    }

    [Test]
    public async Task EachLoginAttemptGetsFreshState()
    {
        site.SkipIfUnavailable();

        using var first = await StartLoginAsync();
        using var second = await StartLoginAsync();

        await Assert.That(first.State).IsNotEqualTo(second.State);
    }

    [Test]
    public async Task SuccessfulCallbackCreatesUserByEmail()
    {
        site.SkipIfUnavailable();

        const string email = "новичок@example.com";

        using var login = await StartLoginAsync();
        using var response = await login.ReturnAsync(email);

        await Assert.That((int)response.StatusCode).IsEqualTo(302);
        await Assert.That(response.Headers.Location!.OriginalString).IsEqualTo("/");

        // Пользователя с таким адресом не было — он заводится, имя — сам адрес.
        await Assert.That(await UserCountAsync(email)).IsEqualTo(1);

        var home = SiteResponse.Parse(await login.Client.GetStringAsync("/")).Body!.TextContent;
        await Assert.That(home).Contains(email);
        await Assert.That(home).Contains("Выйти");
        await Assert.That(home).DoesNotContain("Войти через JoinRPG");
    }

    [Test]
    public async Task CallbackLinksExistingAccountByEmail()
    {
        site.SkipIfUnavailable();

        // Учётки сопоставляются по адресу почты — это и есть способ связать
        // аккаунт JoinRPG с уже существующим здесь.
        const string email = "moderator@example.com";

        var before = await Database.CountAsync(site.ConnectionString, "users", "1 = 1");

        using var login = await StartLoginAsync();
        using var response = await login.ReturnAsync(email);

        // Новая запись не создаётся: адрес уже принадлежит модератору.
        await Assert.That(await Database.CountAsync(site.ConnectionString, "users", "1 = 1")).IsEqualTo(before);
        await Assert.That(await UserCountAsync(email)).IsEqualTo(1);

        // Вошедший получает права этой учётки.
        var home = SiteResponse.Parse(await login.Client.GetStringAsync("/")).Body!.TextContent;
        await Assert.That(home).Contains("Панель\u00a0управления");
    }

    [Test]
    public async Task ApplicationSendsPkceVerifierAndClientSecret()
    {
        site.SkipIfUnavailable();

        using var login = await StartLoginAsync();
        using var response = await login.ReturnAsync("проверка-обмена@example.com");

        // Смотрим, что именно приложение прислало на сервер входа.
        var exchange = site.IdentityProviderRequests
            .Select(line => JsonDocument.Parse(line).RootElement)
            .Last(r => r.GetProperty("endpoint").GetString() == "token");

        await Assert.That(exchange.GetProperty("grant_type").GetString())
            .IsEqualTo("authorization_code");
        await Assert.That(exchange.GetProperty("client_id").GetString())
            .IsEqualTo(SiteFixture.OAuthClientId);
        await Assert.That(exchange.GetProperty("client_secret").GetString())
            .IsEqualTo(SiteFixture.OAuthClientSecret);

        // PKCE: на обмене отправляется verifier, а не challenge.
        var verifier = exchange.GetProperty("code_verifier").GetString()!;
        await Assert.That(verifier).IsNotEmpty();
        await Assert.That(verifier).DoesNotContain("=");
        await Assert.That(verifier).IsNotEqualTo(login.Query["code_challenge"]);

        // redirect_uri должен совпадать с тем, что уходил на первом шаге.
        await Assert.That(exchange.GetProperty("redirect_uri").GetString()).IsEqualTo(login.RedirectUri);
    }

    [Test]
    public async Task CallbackWithWrongStateIsRejected()
    {
        site.SkipIfUnavailable();

        const string email = "подделка@example.com";

        // Чужой state — защита от CSRF.
        using var login = await StartLoginAsync();
        using var response = await login.ReturnAsync(email, state: "не-тот-state");

        await Assert.That((int)response.StatusCode).IsEqualTo(302);
        await Assert.That(await UserCountAsync(email)).IsEqualTo(0);
    }

    [Test]
    public async Task CallbackInAnotherBrowserIsRejected()
    {
        site.SkipIfUnavailable();

        const string email = "без-начала@example.com";

        // state настоящий, но вход начинал другой браузер: так жертву заводят в чужую учётку.
        using var login = await StartLoginAsync();
        using var victim = login with { Client = site.CreateClient(followRedirects: false) };
        using var response = await victim.ReturnAsync(email);

        await Assert.That((int)response.StatusCode).IsEqualTo(302);
        await Assert.That(await UserCountAsync(email)).IsEqualTo(0);
    }

    [Test]
    public async Task StateIsConsumedSoCodeCannotBeReplayed()
    {
        site.SkipIfUnavailable();

        const string first = "первый-вход@example.com";
        const string second = "повтор@example.com";

        using var login = await StartLoginAsync();
        using var ok = await login.ReturnAsync(first);

        // state одноразовый, поэтому повторный вызов с ним уже не проходит.
        using var replay = await login.ReturnAsync(second);

        await Assert.That(await UserCountAsync(first)).IsEqualTo(1);
        await Assert.That(await UserCountAsync(second)).IsEqualTo(0);
    }

    [Test]
    public async Task ProviderErrorIsIgnoredQuietly()
    {
        site.SkipIfUnavailable();

        // Пользователь отказал в доступе: приложение молча возвращает на главную.
        using var login = await StartLoginAsync();
        using var response = await login.Client.GetAsync(
            $"{login.RedirectUri}?error=access_denied&state={Uri.EscapeDataString(login.State)}");

        await Assert.That((int)response.StatusCode).IsEqualTo(302);
        await Assert.That(response.Headers.Location!.OriginalString).IsEqualTo("/");
    }

    [Test]
    [Arguments("deny-token")]
    [Arguments("deny-email")]
    public async Task FailedExchangeDoesNotCreateUser(string code)
    {
        site.SkipIfUnavailable();

        var before = await Database.CountAsync(site.ConnectionString, "users", "1 = 1");

        // deny-token: сервер не отдал access_token.
        // deny-email: токен выдан, но в user_info нет адреса почты.
        using var login = await StartLoginAsync();
        using var response = await login.ReturnAsync(code);

        await Assert.That((int)response.StatusCode).IsEqualTo(302);
        await Assert.That(await Database.CountAsync(site.ConnectionString, "users", "1 = 1"))
            .IsEqualTo(before);
        await Assert.That(await login.Client.GetStringAsync("/")).Contains("Войти через JoinRPG");
    }

    /// <summary>
    /// PHP не смотрит, подтверждена ли почта на сервере входа, порт — смотрит (docs/divergences.md). Ожидание
    /// зависит от цели намеренно: расхождение касается безопасности, и непроверенным на порте его не оставить.
    /// </summary>
    [Test]
    public async Task UnverifiedEmailOpensAccountOnlyInPhp()
    {
        site.SkipIfUnavailable();

        using var login = await StartLoginAsync();
        using var response = await login.ReturnAsync("unverified:moderator@example.com");

        await Assert.That((int)response.StatusCode).IsEqualTo(302);

        var home = await login.Client.GetStringAsync("/");
        await Assert.That(home.Contains("Выйти")).IsEqualTo(CurrentTarget.Value == CompatTarget.Php);
    }
}
