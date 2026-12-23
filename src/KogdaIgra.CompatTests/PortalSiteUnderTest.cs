using KogdaIgra.Dal;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace KogdaIgra.CompatTests;

/// <summary>
/// Порт: <c>KogdaIgra.Portal</c> в процессе тестов, но на настоящем Kestrel и настоящем порту, так что тесты
/// ходят в него по HTTP, как и в PHP-версию. Типы внутри приложения не подменяются, меняются только настройки.
/// </summary>
internal sealed class PortalSiteUnderTest : ISiteUnderTest
{
    private PortalFactory? factory;

    public async Task<Uri> StartAsync(TestEnvironment environment)
    {
        // Порт выбираем сами, как и для PHP: публичный адрес сайта — часть его настроек.
        var port = PhpSiteUnderTest.FindFreePort();
        factory = new PortalFactory(environment.ConnectionString, $"127.0.0.1:{port}");
        factory.UseKestrel(port);
        factory.StartServer();

        var addresses = factory.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()
            ?? throw new InvalidOperationException("Kestrel не сообщил свой адрес.");
        var baseUrl = new Uri(addresses.Addresses.Single());

        // Страница может открыться и без базы, а проба видит её сама. Проверяется тело:
        // без базы проба отвечает Degraded, но тоже с HTTP 200.
        using var client = new HttpClient { BaseAddress = baseUrl };
        var health = await client.GetStringAsync("/health/ready");
        return health == "Healthy"
            ? baseUrl
            : throw new InvalidOperationException($"Портал не видит базу: /health/ready отвечает «{health}».");
    }

    /// <summary>
    /// Входа в портале ещё нет, он появится в joinrpg/kogda-igra-net#89, и тогда же — этот метод. Обходной вход
    /// в боевом коде не нужен: приложение живёт в процессе тестов, поэтому харнесс возьмёт из его контейнера
    /// настройки cookie-аутентификации и зашифрует билет теми же ключами (<c>TicketDataFormat.Protect</c>) —
    /// аналог файла сессии, который подкладывается PHP-версии.
    /// </summary>
    public Task<string> CreateSessionCookieAsync(int userId, CancellationToken cancellationToken)
        => throw new NotSupportedException(
            "Входа в портале ещё нет (joinrpg/kogda-igra-net#89): тесту под пользователем нужна пометка [NotPorted].");

    public async ValueTask DisposeAsync()
    {
        if (factory is not null)
        {
            await factory.DisposeAsync();
            factory = null;
        }
    }

    private sealed class PortalFactory(string connectionString, string host) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            // Как на проде: со страницей ошибки вместо отладочной и без appsettings.Development.json.
            _ = builder.UseEnvironment("Production");

            // UseSetting, а не ConfigureAppConfiguration: Program читает настройки ещё до сборки приложения.
            _ = builder.UseSetting($"ConnectionStrings:{Registration.ConnectionStringName}", connectionString);

            // Тесты ходят по http, прокси с X-Forwarded-Proto перед порталом здесь нет.
            _ = builder.UseSetting("HttpsRedirection:Enabled", "false");

            _ = builder.UseSetting("Site:Host", host);
            _ = builder.UseSetting("Site:Banner", SiteFixture.BannerText);
        }
    }
}
