using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using DotNet.Testcontainers.Networks;
using Testcontainers.PostgreSql;

namespace KogdaIgra.CompatTests;

/// <summary>
/// Окружение сайта, одинаковое для обеих целей: Postgres со схемой PHP-версии и засевом плюс
/// поддельный сервер входа.
/// </summary>
internal sealed class TestEnvironment : IAsyncDisposable
{
    /// <summary>Образ, который публикует CI PHP-репозитория.</summary>
    public const string DefaultImageName = "ghcr.io/joinrpg/kogda-igra:latest";

    /// <summary>Переменная окружения для подмены образа.</summary>
    public const string ImageEnvironmentVariable = "KOGDA_IGRA_IMAGE";

    /// <summary>
    /// Образ PHP-версии. По умолчанию — опубликованный в ghcr.io: пакет публичный,
    /// анонимный pull работает. Подменить (например, на локально собранный из соседнего
    /// чекаута PHP-репозитория) можно через <see cref="ImageEnvironmentVariable"/> —
    /// см. docs/compat-tests.md. Нужен и для прогона порта: из него берётся схема.
    /// </summary>
    public static string ImageName =>
        Environment.GetEnvironmentVariable(ImageEnvironmentVariable) is { Length: > 0 } custom
            ? custom
            : DefaultImageName;

    public const string DatabaseName = "kogdaigra";
    public const string DatabaseUser = "kogdauser";
    public const string DatabasePassword = "kogdapass";

    /// <summary>Имя, под которым PHP-контейнер видит БД (POSTGRES_SERVER в compose).</summary>
    public const string DatabaseNetworkAlias = "kogda-db";

    /// <summary>Имя, под которым PHP-контейнер видит поддельный сервер входа.</summary>
    public const string IdentityNetworkAlias = "joinrpg-id";

    private const int IdentityPort = 8080;

    private INetwork? network;
    private PostgreSqlContainer? database;
    private DatabaseSchema? schema;
    private IContainer? identityProvider;
    private string? identityRequestLog;

    /// <summary>Сеть, в которой живут контейнеры окружения.</summary>
    public INetwork Network => network ?? throw NotStarted();

    /// <summary>Строка подключения к БД сайта с хоста.</summary>
    public string ConnectionString => database?.GetConnectionString() ?? throw NotStarted();

    /// <summary>Адрес поддельного сервера входа с хоста; PHP ходит на него по <see cref="IdentityNetworkAlias"/>.</summary>
    public Uri IdentityProviderUrl => identityProvider is null
        ? throw NotStarted()
        : new Uri($"http://{identityProvider.Hostname}:{identityProvider.GetMappedPublicPort(IdentityPort)}/");

    public async Task StartAsync()
    {
        network = new NetworkBuilder().Build();

        // Версия прода PHP-версии: dev и prod — одна и та же СУБД в Yandex Cloud
        // (видно по utils/migrate-db в PHP-репозитории), pg_dump отчитался о 15.18.
        // docker-compose.yml PHP-репозитория указывает 14.2 — он отстал от реальности.
        database = new PostgreSqlBuilder("postgres:15.18")
            .WithDatabase(DatabaseName)
            .WithUsername(DatabaseUser)
            .WithPassword(DatabasePassword)
            .WithNetwork(Network)
            .WithNetworkAliases(DatabaseNetworkAlias)
            .Build();

        await database.StartAsync();

        // Поддельный сервер входа поднимается до сайта: приложению нужен его адрес.
        // Работает по обычному HTTP — адрес берётся из JOINRPG_ID_BASE, так что
        // сертификат не нужен и PHP-код не меняется. Подробности — в docs/compat-tests.md.
        identityRequestLog = Path.Combine(Path.GetTempPath(), $"kogda-oidc-{Guid.NewGuid():N}");
        _ = Directory.CreateDirectory(identityRequestLog);

        // Журнал пишет Apache в контейнере от www-data, а каталог на хосте принадлежит
        // пользователю, запустившему тесты. На Linux (CI) с правами 755 запись молча
        // не проходит — мок пишет через @file_put_contents, — и журнал остаётся пустым.
        // Docker Desktop на Windows права не проверяет, поэтому локально это не видно.
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(
                identityRequestLog,
                UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute
                    | UnixFileMode.GroupRead | UnixFileMode.GroupWrite | UnixFileMode.GroupExecute
                    | UnixFileMode.OtherRead | UnixFileMode.OtherWrite | UnixFileMode.OtherExecute);
        }

        identityProvider = new ContainerBuilder(ImageName)
            .WithNetwork(Network)
            .WithNetworkAliases(IdentityNetworkAlias)
            .WithPortBinding(IdentityPort, assignRandomHostPort: true)
            .WithBindMount(Path.Combine(RepositoryLayout.Root.FullName, "oidc-mock"), "/var/www/html")
            .WithBindMount(identityRequestLog, "/requests")
            .WithWaitStrategy(Wait.ForUnixContainer().UntilInternalTcpPortIsAvailable(8080))
            .Build();

        await identityProvider.StartAsync();

        // Поддельный сервер входа запущен из образа сайта, поэтому схема читается из него же:
        // так она одинакова для обеих целей и не требует поднимать PHP-сайт ради прогона порта.
        schema = await DatabaseSchema.ReadFromSiteAsync(identityProvider);
        await schema.ApplyAsync(database, DatabaseUser, DatabaseName);
        await TestData.SeedAsync(database, DatabaseUser, DatabaseName);
    }

    public async Task ResetDatabaseAsync(CancellationToken cancellationToken)
    {
        if (database is null || schema is null)
        {
            throw NotStarted();
        }

        await schema.ResetAsync(database, DatabaseUser, DatabaseName, cancellationToken);
        await TestData.SeedAsync(database, DatabaseUser, DatabaseName, cancellationToken);
    }

    /// <summary>Журнал поддельного сервера входа: строка JSON на запрос.</summary>
    public IReadOnlyList<string> ReadIdentityProviderRequests()
    {
        var log = Path.Combine(identityRequestLog ?? throw NotStarted(), "requests.log");
        return File.Exists(log) ? File.ReadAllLines(log) : [];
    }

    private static InvalidOperationException NotStarted() => new("Окружение тестов не поднято.");

    public async ValueTask DisposeAsync()
    {
        if (database is not null)
        {
            await database.DisposeAsync();
        }

        if (identityProvider is not null)
        {
            await identityProvider.DisposeAsync();
        }

        // Сеть удаляется последней: пока в ней есть контейнеры, docker её не отдаст.
        if (network is not null)
        {
            await network.DisposeAsync();
        }

        if (identityRequestLog is not null && Directory.Exists(identityRequestLog))
        {
            try
            {
                Directory.Delete(identityRequestLog, recursive: true);
            }
            catch (IOException)
            {
                // Каталог мог остаться занятым docker-демоном; для теста это неважно.
            }
        }
    }
}
