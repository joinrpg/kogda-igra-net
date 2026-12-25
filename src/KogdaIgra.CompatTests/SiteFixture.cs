using System.Net;
using TUnit.Core.Interfaces;

namespace KogdaIgra.CompatTests;

/// <summary>
/// Фикстура compat-тестов: окружение и сайт, выбранный через <see cref="CurrentTarget"/>.
/// Поднимается один раз на прогон. Тесты про то, какая это цель, знать не должны.
/// </summary>
public sealed class SiteFixture : IAsyncInitializer, IAsyncDisposable
{
    /// <summary>Идентификатор клиента, который приложение шлёт при обмене кода.</summary>
    public const string OAuthClientId = "compat-test-client";

    /// <summary>Секрет клиента — проверяется тестами в журнале запросов.</summary>
    public const string OAuthClientSecret = "compat-test-secret";

    /// <summary>Объявление над меню (<c>SITE_BANNER</c>), с которым поднимается сайт: уровень, разметка и адрес.</summary>
    public const string BannerText = "INFO: Проверка <баннера>: https://example.com/news?a=1&b=2 и дальше";

    /// <summary>
    /// Переменная окружения, по которой узнаём CI. GitHub Actions ставит <c>CI=true</c>.
    /// </summary>
    public const string CiEnvironmentVariable = "CI";

    private TestEnvironment? environment;
    private ISiteUnderTest? site;

    /// <summary>
    /// Причина, по которой сайт не поднялся (нет docker, недоступен образ и т.п.).
    /// Тесты используют её, чтобы пропуститься с внятным сообщением, а не упасть.
    /// В CI до пропуска не доходит: там <see cref="InitializeAsync"/> бросает исключение.
    /// </summary>
    public string? StartupFailure { get; private set; }

    /// <summary>
    /// Запущены ли тесты в CI. Там несостоявшийся старт сайта — ошибка: иначе все тесты
    /// пропустятся, и зелёная сборка ничего не проверит. Значение <c>false</c> считается
    /// «не CI», чтобы переменную можно было явно погасить.
    /// </summary>
    private static bool IsCi =>
        Environment.GetEnvironmentVariable(CiEnvironmentVariable) is { Length: > 0 } value
            && !string.Equals(value, "false", StringComparison.OrdinalIgnoreCase);

    /// <summary>Базовый адрес поднятого сайта.</summary>
    public Uri BaseUrl
    {
        get => field ?? throw NotStarted();
        private set;
    }

    /// <summary>
    /// Строка подключения к БД сайта — для ассертов по состоянию таблиц.
    /// Write-тесты обязаны проверять и ответ, и то, что реально легло в базу (ADR 0001).
    /// </summary>
    public string ConnectionString => (environment ?? throw NotStarted()).ConnectionString;

    /// <summary>
    /// Запросы, которые приложение отправило на сервер входа, в порядке поступления.
    /// Каждая строка — JSON с полями запроса.
    /// </summary>
    public IReadOnlyList<string> IdentityProviderRequests
        => (environment ?? throw NotStarted()).ReadIdentityProviderRequests();

    /// <summary>Пропускает тест, если сайт не поднялся. Вызывается первой строкой каждого теста.</summary>
    public void SkipIfUnavailable() => Skip.When(StartupFailure is not null, $"Сайт не поднялся: {StartupFailure}");

    /// <summary>
    /// Клиент, настроенный на <see cref="BaseUrl"/>. Вызывающий владеет результатом.
    /// </summary>
    /// <param name="followRedirects">
    /// Ставить <c>false</c>, когда сам редирект и есть проверяемое поведение:
    /// PHP-версия отвечает редиректом на невалидный ввод, и порт обязан делать так же.
    /// </param>
    public HttpClient CreateClient(bool followRedirects = true)
        => new(new HttpClientHandler { AllowAutoRedirect = followRedirects })
        {
            BaseAddress = BaseUrl,
        };

    /// <summary>Клиент, входящий на сайт как засеянный пользователь.</summary>
    public async Task<HttpClient> CreateLoggedInClientAsync(
        int userId,
        bool followRedirects = true,
        CancellationToken cancellationToken = default)
    {
        var cookie = await (site ?? throw NotStarted()).CreateSessionCookieAsync(userId, cancellationToken);

        // Не заголовком: сайт должен суметь убрать cookie, иначе на порте не проверить выход.
        var cookies = new CookieContainer();
        cookies.SetCookies(BaseUrl, cookie);
        return new HttpClient(new HttpClientHandler { AllowAutoRedirect = followRedirects, CookieContainer = cookies })
        {
            BaseAddress = BaseUrl,
        };
    }

    /// <summary>Приводит БД к чистому, заранее засеянному состоянию. Для write-тестов.</summary>
    public Task ResetDatabaseAsync(CancellationToken cancellationToken = default)
        => (environment ?? throw NotStarted()).ResetDatabaseAsync(cancellationToken);

    public async Task InitializeAsync()
    {
        // Вне try: неверная цель — ошибка запуска, а не повод пропустить тесты.
        var target = CurrentTarget.Value;

        try
        {
            environment = new TestEnvironment();
            await environment.StartAsync();

            site = target switch
            {
                CompatTarget.Php => new PhpSiteUnderTest(),
                CompatTarget.DotNet => new PortalSiteUnderTest(),
                _ => throw new InvalidOperationException($"Нет реализации для цели {target}."),
            };

            BaseUrl = await site.StartAsync(environment);
            await WaitUntilRespondsAsync();
        }
        catch (Exception e)
        {
            StartupFailure = e.Message;
            await DisposeAsync();

            // Исключение из IAsyncInitializer общей фикстуры TUnit превращает в падение
            // каждого теста, которому она нужна, — ровно то, что требуется в CI.
            if (IsCi)
            {
                throw new InvalidOperationException(
                    $"Сайт ({target}) не поднялся, а в CI ({CiEnvironmentVariable}={Environment.GetEnvironmentVariable(CiEnvironmentVariable)}) "
                        + $"это ошибка, а не повод пропустить тесты: {e.Message}",
                    e);
            }
        }
    }

    /// <summary>
    /// Ждём не статус-код, а осмысленный ответ: на сломанной БД PHP отдаёт 200
    /// с текстом SQL-ошибки в теле, так что по коду ответа готовность не определить.
    /// </summary>
    private async Task WaitUntilRespondsAsync()
    {
        using var client = CreateClient();
        var deadline = DateTimeOffset.UtcNow.AddSeconds(60);
        string lastBody;

        do
        {
            lastBody = await client.GetStringAsync("/");
            if (SiteResponse.LooksLikeHtmlPage(lastBody))
            {
                return;
            }

            await Task.Delay(TimeSpan.FromSeconds(1));
        }
        while (DateTimeOffset.UtcNow < deadline);

        throw new InvalidOperationException(
            $"Сайт поднялся, но не отдаёт страницу. Последний ответ: {SiteResponse.Excerpt(lastBody)}");
    }

    private InvalidOperationException NotStarted()
        => new($"Сайт не поднят: {StartupFailure ?? "InitializeAsync не вызывался"}");

    public async ValueTask DisposeAsync()
    {
        if (site is not null)
        {
            await site.DisposeAsync();
            site = null;
        }

        if (environment is not null)
        {
            await environment.DisposeAsync();
            environment = null;
        }
    }
}
