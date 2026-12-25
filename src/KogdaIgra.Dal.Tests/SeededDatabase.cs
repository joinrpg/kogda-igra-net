using DotNet.Testcontainers.Builders;
using KogdaIgra.Dal.Repositories;
using KogdaIgra.Domain.Calendar;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using TUnit.Core.Interfaces;

namespace KogdaIgra.Dal.Tests;

/// <summary>
/// Postgres со схемой PHP-версии и засевом compat-тестов (<c>db/testdata/games.sql</c>). Поднимается один раз
/// на прогон, поэтому тест записи работает только со строками, которые сам и завёл.
/// </summary>
/// <remarks>
/// Схема живёт в образе PHP-версии (db/README.md), поэтому образ запускается, но не как сайт, а только
/// чтобы прочитать из него <c>/db-init</c>.
/// </remarks>
public sealed class SeededDatabase : IAsyncInitializer, IAsyncDisposable
{
    private const string DatabaseName = "kogdaigra";
    private const string DatabaseUser = "kogdauser";

    /// <summary>Слитая запись — в засеве compat-тестов такой нет, а у Dal для неё отдельный вариант поиска.</summary>
    public const int MergedGameId = 920;

    private PostgreSqlContainer? database;

    /// <summary>Почему база не поднялась; локально тесты тогда пропускаются, в CI — падают.</summary>
    public string? StartupFailure { get; private set; }

    public async Task InitializeAsync()
    {
        try
        {
            await StartAsync();
        }
        catch (Exception e) when (!IsCi)
        {
            StartupFailure = e.Message;
        }
    }

    private async Task StartAsync()
    {
        database = new PostgreSqlBuilder("postgres:15.18")
            .WithDatabase(DatabaseName)
            .WithUsername(DatabaseUser)
            .WithPassword("kogdapass")
            .Build();

        await database.StartAsync();

        var schemaSource = new ContainerBuilder(ImageName)
            .WithEntrypoint("sleep")
            .WithCommand("infinity")
            .Build();

        await using (schemaSource)
        {
            await schemaSource.StartAsync();
            var schema = await DatabaseSchema.ReadFromSiteAsync(schemaSource);
            await schema.ApplyAsync(database, DatabaseUser, DatabaseName);
        }

        await TestData.SeedAsync(database, DatabaseUser, DatabaseName);

        await using var context = CreateContext();
        _ = await context.Database.ExecuteSqlAsync($"""
            INSERT INTO ki_games (id, name, type, polygon, sub_region_id, deleted_flag, redirect_id)
            VALUES ({MergedGameId}, '', 1, 900, 3, 1, {TestData.Games.Active});
            INSERT INTO ki_updates (ki_update_id, game_id, update_date, ki_update_type_id, user_id)
            VALUES (9120, {MergedGameId}, NOW() - INTERVAL '4 months', 1, 0);
            """);

        // Случаи, которых нет в засеве compat-тестов. Все поля заполнены, чтобы игры не попадали в чужие очереди.
        var year = TestData.CurrentYear;
        _ = await context.Database.ExecuteSqlAsync($"""
            INSERT INTO ki_games (id, name, uri, type, polygon, mg, email, show_flags, status, comment, sub_region_id,
                                  deleted_flag, hide_email, players_count, review_count, photo_count, vk_likes, allrpg_info_id)
            VALUES ({OverlappingConventionId}, 'Конвент в те же дни', '', 5, 900, 'МГ', 'conv@example.com', 0, 0, '', 3,
                    0, 0, 70, 0, 0, 0, 20101),
                   ({AdjacentGameId}, 'Игра на следующий день', '', 1, 900, {MasterGroupWithPatternCharacters}, 'next@example.com', 0, 0, '', 3,
                    0, 0, 70, 0, 0, 0, 20102),
                   ({NewThisWeekGameId}, 'Только что добавленная игра', '', 1, 900, 'МГ', 'new@example.com', 0, 0, '', 3,
                    0, 0, 70, 0, 0, 0, 20103),
                   ({InvalidEmailGameId}, 'Игра с битой почтой', '', 1, 900, 'МГ', 'не почта', 0, 0, '', 3,
                    0, 0, 70, 0, 0, 0, 20104);
            INSERT INTO ki_game_date (game_date_id, game_id, "begin", "time", hidden_flag, "order")
            VALUES (9921, {OverlappingConventionId}, make_date({year}, 7, 17), 1, 0, 0),
                   (9922, {AdjacentGameId}, make_date({year}, 7, 18), 1, 0, 0),
                   (9923, {NewThisWeekGameId}, make_date({year + 1}, 8, 1), 1, 0, 0),
                   (9924, {InvalidEmailGameId}, make_date({year}, 2, 1), 1, 0, 0);
            INSERT INTO ki_updates (ki_update_id, game_id, update_date, ki_update_type_id, user_id)
            VALUES (9921, {OverlappingConventionId}, NOW() - INTERVAL '4 months', 1, 0),
                   (9922, {AdjacentGameId}, NOW() - INTERVAL '4 months', 1, 0),
                   (9923, {NewThisWeekGameId}, NOW() - INTERVAL '3 days', 1, 0),
                   (9924, {InvalidEmailGameId}, NOW() - INTERVAL '4 months', 1, 0);
            """);

        // Полигон «Неизвестен» (0) — в засеве его строки нет, как может не оказаться и в любой базе; и полигон с
        // sub_region_id = 0 — значение по умолчанию в схеме.
        _ = await context.Database.ExecuteSqlAsync($"""
            INSERT INTO ki_polygons (polygon_id, polygon_name, sub_region_id, meta_polygon, deleted_flag)
            VALUES ({PolygonWithoutRegionId}, 'Полигон без региона', 0, 0, 0);
            INSERT INTO ki_games (id, name, uri, type, polygon, mg, email, show_flags, status, comment, sub_region_id,
                                  deleted_flag, hide_email, players_count, review_count, photo_count, vk_likes, allrpg_info_id)
            VALUES ({OnUnknownPolygonGameId}, 'Игра на неизвестном полигоне', '', 1, 0, 'МГ', 'unknown@example.com', 0, 0, '', 3,
                    0, 0, 70, 0, 0, 0, 20105),
                   ({OnPolygonWithoutRegionGameId}, 'Игра на полигоне без региона', '', 1, {PolygonWithoutRegionId}, 'МГ',
                    'noregion@example.com', 0, 0, '', 3, 0, 0, 70, 0, 0, 0, 20106);
            INSERT INTO ki_game_date (game_date_id, game_id, "begin", "time", hidden_flag, "order")
            VALUES (9925, {OnUnknownPolygonGameId}, make_date({year}, 2, 10), 1, 0, 0),
                   (9926, {OnPolygonWithoutRegionGameId}, make_date({year}, 2, 20), 1, 0, 0);
            INSERT INTO ki_updates (ki_update_id, game_id, update_date, ki_update_type_id, user_id)
            VALUES (9925, {OnUnknownPolygonGameId}, NOW() - INTERVAL '4 months', 1, 0),
                   (9926, {OnPolygonWithoutRegionGameId}, NOW() - INTERVAL '4 months', 1, 0);
            """);

        // Одна почта у двух учёток, с разницей только в регистре: в проде такие пары есть (вопрос 9c).
        _ = await context.Database.ExecuteSqlAsync($"""
            INSERT INTO users (user_id, username, email, create_date)
            VALUES (9910, 'shared-first', {SharedEmail}, CURRENT_DATE),
                   (9911, 'shared-second', upper({SharedEmail}), CURRENT_DATE);
            """);
    }

    /// <summary>Почта, записанная у двух учёток.</summary>
    public const string SharedEmail = "shared@example.com";

    /// <summary>Игра на полигоне по умолчанию «Неизвестен» (0), строки которого в засеве нет.</summary>
    public const int OnUnknownPolygonGameId = 925;

    /// <summary>Игра на настоящем полигоне с <c>sub_region_id = 0</c>.</summary>
    public const int OnPolygonWithoutRegionGameId = 926;

    public const int PolygonWithoutRegionId = 930;

    /// <summary>Конвент 17 июля — последний день активной игры (15–17 июля): пересечение.</summary>
    public const int OverlappingConventionId = 921;

    /// <summary>18 июля — на следующий день после активной игры: общих дней нет (в PHP — «пересечение», #158).</summary>
    public const int AdjacentGameId = 922;

    /// <summary>Мастерская группа той же игры — единственная строка базы со спецсимволами <c>ILIKE</c>.</summary>
    public const string MasterGroupWithPatternCharacters = @"МГ 100%_\";

    /// <summary>Будущая игра, добавленная три дня назад, — блок «новые за неделю».</summary>
    public const int NewThisWeekGameId = 923;

    /// <summary>Непустая, но невалидная почта: в домене это «нет почты».</summary>
    public const int InvalidEmailGameId = 924;

    private static string ImageName =>
        Environment.GetEnvironmentVariable("KOGDA_IGRA_IMAGE") is { Length: > 0 } custom
            ? custom
            : "ghcr.io/joinrpg/kogda-igra:latest";

    private static bool IsCi =>
        Environment.GetEnvironmentVariable("CI") is { Length: > 0 } value
            && !string.Equals(value, "false", StringComparison.OrdinalIgnoreCase);

    public void SkipIfUnavailable() => Skip.When(StartupFailure is not null, $"База не поднялась: {StartupFailure}");

    public KogdaIgraDbContext CreateContext() => new(Options);

    private DbContextOptions<KogdaIgraDbContext> Options
        => new DbContextOptionsBuilder<KogdaIgraDbContext>()
            .UseNpgsql(database?.GetConnectionString() ?? throw new InvalidOperationException($"БД не поднята: {StartupFailure}"))
            .Options;

    public CalendarClock Clock { get; } = new(TimeProvider.System);

    /// <summary>
    /// Часы репозиториев, которые пишут журнал о своих играх. База на все тесты одна, и свежие события попали бы
    /// в «изменённые за неделю», которые в это же время проверяет другой тест.
    /// </summary>
    private static CalendarClock LastYearClock { get; } = new(new LastYearTimeProvider());

    private sealed class LastYearTimeProvider : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => base.GetUtcNow().AddYears(-1);
    }

    internal GameRepository Games => new(new Factory(this), Clock);

    internal GeographyRepository Geography => new(new Factory(this), LastYearClock);

    internal ReviewRepository Reviews => new(new Factory(this), LastYearClock);

    internal PhotoRepository Photos => new(new Factory(this), LastYearClock);

    internal UserRepository Users => new(new Factory(this), Clock);

    public async ValueTask DisposeAsync()
    {
        if (database is not null)
        {
            await database.DisposeAsync();
        }
    }

    private sealed class Factory(SeededDatabase owner) : IDbContextFactory<KogdaIgraDbContext>
    {
        public KogdaIgraDbContext CreateDbContext() => owner.CreateContext();
    }
}
