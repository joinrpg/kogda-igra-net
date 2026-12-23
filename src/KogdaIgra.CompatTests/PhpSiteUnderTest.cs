using System.Net.Sockets;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Configurations;
using DotNet.Testcontainers.Containers;

namespace KogdaIgra.CompatTests;

/// <summary>
/// PHP-оригинал как чёрный ящик: образ из ghcr.io поверх <see cref="TestEnvironment"/>, ровно в той
/// конфигурации, что описана в docker-compose.yml PHP-репозитория (ADR 0001).
/// </summary>
internal sealed class PhpSiteUnderTest : ISiteUnderTest
{
    /// <summary>
    /// Переменная окружения с каталогом, куда складывать сырые данные покрытия PHP.
    /// Имеет смысл только вместе с образом, собранным из <c>coverage/Dockerfile</c>.
    /// </summary>
    public const string CoverageEnvironmentVariable = "COMPAT_COVERAGE_DIR";

    /// <summary>
    /// Хосты, обращения к которым не должны уходить наружу во время тестов.
    /// </summary>
    private static readonly string[] UnreachableExternalHosts =
    [
        "api.vkontakte.ru",
        "api.eu.mailgun.net",
        "id.joinrpg.ru",
        "devid.joinrpg.ru",
    ];

    private IContainer? site;

    public async Task<Uri> StartAsync(TestEnvironment environment)
    {
        // Порт выбираем сами: PHP-приложению нужно знать свой публичный адрес (SITENAME_HOST)
        // ещё до старта, поэтому случайный порт от Testcontainers тут не подходит.
        var hostPort = FindFreePort();

        var builder = new ContainerBuilder(TestEnvironment.ImageName)
            .WithNetwork(environment.Network)
            .WithPortBinding(hostPort, 8080)
            .WithEnvironment("POSTGRES_SERVER", TestEnvironment.DatabaseNetworkAlias)
            .WithEnvironment("POSTGRES_PORT", "5432")
            .WithEnvironment("POSTGRES_DATABASE", TestEnvironment.DatabaseName)
            .WithEnvironment("POSTGRES_USER", TestEnvironment.DatabaseUser)
            .WithEnvironment("POSTGRES_PASSWORD", TestEnvironment.DatabasePassword)
            .WithEnvironment("SITENAME_HOST", $"localhost:{hostPort}")
            .WithEnvironment("SITENAME_SCHEME", "http")
            .WithEnvironment("SITE_BANNER", SiteFixture.BannerText)
            .WithEnvironment("JOINRPG_ID_BASE", $"http://{TestEnvironment.IdentityNetworkAlias}:8080")
            .WithEnvironment("JOINRPG_CLIENT_ID", SiteFixture.OAuthClientId)
            .WithEnvironment("JOINRPG_CLIENT_SECRET", SiteFixture.OAuthClientSecret)
            // MAILGUN_KEY намеренно не задан: без него Email::mg_send выходит первой
            // же строкой, и почта наружу не уходит (требование ADR 0001).
            // Ключи OAuth, наоборот, заданы — вход проверяется против поддельного
            // сервера, поднятого в TestEnvironment.
            .WithWaitStrategy(Wait.ForUnixContainer().UntilInternalTcpPortIsAvailable(8080));

        // Внешние хосты уводятся в никуда. Ключей для почты и OAuth в окружении нет,
        // поэтому туда обращений и так не будет, а вот VK приложение дёргает без
        // всяких ключей: без этой подмены тест эндпоинта лайков стучался бы
        // в настоящий api.vkontakte.ru с машины разработчика и из CI.
        //
        // 127.0.0.1 внутри контейнера — это сам контейнер, где на 443 никто
        // не слушает, так что соединение отвергается сразу, без ожидания таймаута.
        foreach (var host in UnreachableExternalHosts)
        {
            builder = builder.WithExtraHost(host, "127.0.0.1");
        }

        // Замер покрытия PHP: каталог с хоста подключается внутрь, и образ с Xdebug
        // складывает туда по файлу на запрос. Включается только переменной окружения,
        // на обычный прогон не влияет — см. coverage/README.md.
        var coverageDirectory = Environment.GetEnvironmentVariable(CoverageEnvironmentVariable);
        if (!string.IsNullOrWhiteSpace(coverageDirectory))
        {
            _ = Directory.CreateDirectory(coverageDirectory);
            builder = builder.WithBindMount(Path.GetFullPath(coverageDirectory), "/coverage-data");
        }

        site = builder.Build();

        await site.StartAsync();

        return new Uri($"http://localhost:{hostPort}/");
    }

    /// <summary>
    /// Вход в PHP-версии идёт только через OAuth JoinRPG, но авторизация опирается лишь
    /// на <c>$_SESSION['user_id']</c> (<c>appcode/user_funcs.php</c>), а сессии PHP в этом
    /// образе хранит файлами в <c>/tmp</c>. Поэтому харнесс кладёт готовый файл сессии
    /// в контейнер и присылает соответствующую cookie — PHP-код при этом не меняется
    /// и не подменяется, что и требует ADR 0001.
    /// </summary>
    public async Task<string> CreateSessionCookieAsync(int userId, CancellationToken cancellationToken)
    {
        if (site is null)
        {
            throw new InvalidOperationException("PHP-сайт не поднят.");
        }

        // Идентификатор сессии произвольный: PHP берёт его из cookie как есть.
        var sessionId = $"compattest{userId:D6}";

        // Формат сериализации сессий PHP по умолчанию: <ключ>|<значение в serialize()>.
        var payload = $"user_id|i:{userId};";

        await site.CopyAsync(
            System.Text.Encoding.UTF8.GetBytes(payload),
            $"/tmp/sess_{sessionId}",
            // Файл создаётся от root, а Apache работает под www-data — без права
            // на запись PHP не сможет обновить сессию и молча начнёт новую.
            fileMode: UnixFileModes.UserRead | UnixFileModes.UserWrite
                | UnixFileModes.GroupRead | UnixFileModes.GroupWrite
                | UnixFileModes.OtherRead | UnixFileModes.OtherWrite,
            ct: cancellationToken);

        return $"PHPSESSID={sessionId}";
    }

    internal static int FindFreePort()
    {
        var listener = new TcpListener(System.Net.IPAddress.Loopback, 0);
        listener.Start();
        try
        {
            return ((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
        }
        finally
        {
            listener.Stop();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (site is not null)
        {
            await site.DisposeAsync();
            site = null;
        }
    }
}
