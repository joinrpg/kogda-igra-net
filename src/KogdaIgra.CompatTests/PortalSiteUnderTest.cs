using System.Security.Claims;
using KogdaIgra.Dal;
using KogdaIgra.Dal.Auth;
using KogdaIgra.Domain.Ids;
using KogdaIgra.Portal.Auth;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;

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
        var authConnectionString = await CreateAuthDatabaseAsync(environment.ConnectionString);
        factory = new PortalFactory(environment, authConnectionString, $"127.0.0.1:{port}");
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

    /// <summary>Служебная база рядом с основной: её создаёт первая же миграция, как у мигратора.</summary>
    private static async Task<string> CreateAuthDatabaseAsync(string siteConnectionString)
    {
        var connectionString = new NpgsqlConnectionStringBuilder(siteConnectionString) { Database = "kogdaigra-auth" }.ConnectionString;
        var options = new DbContextOptionsBuilder<KogdaIgraAuthDbContext>().UseNpgsql(connectionString);
        KogdaIgraAuthDbContext.Configure(options);

        await using var context = new KogdaIgraAuthDbContext(options.Options);
        await context.Database.MigrateAsync();
        return connectionString;
    }

    /// <summary>
    /// Обходного входа в боевом коде нет: приложение живёт в процессе тестов, поэтому харнесс берёт из его
    /// контейнера настройки cookie-аутентификации и шифрует билет теми же ключами — аналог файла сессии,
    /// который подкладывается PHP-версии.
    /// </summary>
    public Task<string> CreateSessionCookieAsync(int userId, CancellationToken cancellationToken)
    {
        const string scheme = CookieAuthenticationDefaults.AuthenticationScheme;
        var options = (factory ?? throw new InvalidOperationException("Портал не поднят.")).Services
            .GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>().Get(scheme);

        var identity = new ClaimsIdentity([SiteUserClaims.Create(new SiteUserIdentification(userId))], scheme);
        var ticket = new AuthenticationTicket(
            new ClaimsPrincipal(identity),
            new AuthenticationProperties { ExpiresUtc = DateTimeOffset.UtcNow.AddHours(1) },
            scheme);
        return Task.FromResult($"{options.Cookie.Name}={options.TicketDataFormat.Protect(ticket)}");
    }

    public async ValueTask DisposeAsync()
    {
        if (factory is not null)
        {
            await factory.DisposeAsync();
            factory = null;
        }
    }

    private sealed class PortalFactory(TestEnvironment environment, string authConnectionString, string host)
        : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            // Как на проде: со страницей ошибки вместо отладочной и без appsettings.Development.json.
            _ = builder.UseEnvironment("Production");

            // UseSetting, а не ConfigureAppConfiguration: Program читает настройки ещё до сборки приложения.
            _ = builder.UseSetting($"ConnectionStrings:{Registration.ConnectionStringName}", environment.ConnectionString);

            _ = builder.UseSetting($"ConnectionStrings:{KogdaIgraAuthDbContext.ConnectionStringName}", authConnectionString);
            _ = builder.UseSetting("JoinRpgOidc:Issuer", environment.IdentityProviderUrl.AbsoluteUri);
            _ = builder.UseSetting("JoinRpgOidc:ClientId", SiteFixture.OAuthClientId);
            _ = builder.UseSetting("JoinRpgOidc:ClientSecret", SiteFixture.OAuthClientSecret);

            // Тесты ходят по http, прокси с X-Forwarded-Proto перед порталом здесь нет.
            _ = builder.UseSetting("HttpsRedirection:Enabled", "false");
            _ = builder.UseSetting("Site:AllowHttpLogin", "true");

            _ = builder.UseSetting("Site:Host", host);
            _ = builder.UseSetting("Site:Banner", SiteFixture.BannerText);
        }
    }
}
