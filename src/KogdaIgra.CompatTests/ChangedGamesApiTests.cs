using System.Text.Json;

namespace KogdaIgra.CompatTests;

/// <summary>
/// Контракт <c>/api/game/changed.php</c> — эндпоинта инкрементальной синхронизации.
/// Внешняя система запоминает момент последнего обхода и спрашивает, что поменялось
/// с тех пор (<c>appcode/logic/gamelist.php</c>, <c>get_games_by_timestamp</c>).
/// </summary>
[ClassDataSource<SiteFixture>(Shared = SharedType.PerTestSession)]
public class ChangedGamesApiTests(SiteFixture site)
{
    private async Task<JsonElement> GetChangedAsync(DateTimeOffset since)
    {
        using var client = site.CreateClient();
        var body = await client.GetStringAsync(
            $"/api/game/changed.php?timestamp={since.ToUnixTimeSeconds()}");

        await Assert.That(SiteResponse.ContainsDatabaseError(body)).IsFalse();

        return JsonDocument.Parse(body).RootElement.Clone();
    }

    private static int[] Ids(JsonElement games)
        => [.. games.EnumerateArray().Select(g => g.GetProperty("id").GetInt32())];

    [Test]
    public async Task ReturnsGamesChangedAfterTimestamp()
    {
        site.SkipIfUnavailable();

        // Свежие правки засеяны сутки и двое суток назад.
        var games = await GetChangedAsync(DateTimeOffset.UtcNow.AddDays(-3));
        var ids = Ids(games);

        await Assert.That(ids).Contains(TestData.Games.Active);
        await Assert.That(ids).Contains(TestData.Games.InSaintPetersburg);
    }

    [Test]
    public async Task RespectsTheTimestampBoundary()
    {
        site.SkipIfUnavailable();

        // Между правками: та, что суточной давности, попадает, двухсуточная — нет.
        var ids = Ids(await GetChangedAsync(DateTimeOffset.UtcNow.AddHours(-36)));

        await Assert.That(ids).Contains(TestData.Games.Active);
        await Assert.That(ids).DoesNotContain(TestData.Games.InSaintPetersburg);
    }

    [Test]
    public async Task ReturnsEmptyArrayWhenNothingChanged()
    {
        site.SkipIfUnavailable();

        var games = await GetChangedAsync(DateTimeOffset.UtcNow.AddDays(1));

        await Assert.That(games.ValueKind).IsEqualTo(JsonValueKind.Array);
        await Assert.That(games.GetArrayLength()).IsEqualTo(0);
    }

    [Test]
    public async Task HidesGamesAwaitingModeration()
    {
        site.SkipIfUnavailable();

        // deleted_flag = -1 отфильтровывается явно: наружу не должно попадать то,
        // что ещё не одобрено модератором.
        var ids = Ids(await GetChangedAsync(DateTimeOffset.UnixEpoch));

        await Assert.That(ids).DoesNotContain(TestData.Games.AwaitingModeration);
    }

    [Test]
    public async Task ReportsDeletedGamesSoConsumersCanDropThem()
    {
        site.SkipIfUnavailable();

        // А вот удалённые (deleted_flag = 1) отдаются — иначе потребитель никогда
        // не узнал бы, что игру убрали из календаря, и хранил бы её вечно.
        var games = await GetChangedAsync(DateTimeOffset.UnixEpoch);

        var deleted = games.EnumerateArray()
            .FirstOrDefault(g => g.GetProperty("id").GetInt32() == TestData.Games.Deleted);

        await Assert.That(deleted.ValueKind).IsEqualTo(JsonValueKind.Object);

        // Внимание на тип: deleted_flag приезжает СТРОКОЙ "1", а не числом.
        // Драйвер pgsql отдаёт значения строками, а json_encode так их и сериализует.
        // Порт с типизированной моделью по умолчанию отдал бы число и сломал бы
        // потребителей со строгим разбором.
        await Assert.That(deleted.GetProperty("deleted_flag").GetString()).IsEqualTo("1");
    }

    [Test]
    public async Task EntryCarriesUpdateDateInIsoFormat()
    {
        site.SkipIfUnavailable();

        var games = await GetChangedAsync(DateTimeOffset.UtcNow.AddDays(-3));
        var entry = games.EnumerateArray()
            .First(g => g.GetProperty("id").GetInt32() == TestData.Games.Active);

        // api.php форматирует update_date через DateTime::ATOM — это ISO 8601
        // со смещением, а не unix-время и не строка Postgres.
        var raw = entry.GetProperty("update_date").GetString();

        await Assert.That(DateTimeOffset.TryParse(raw, out _)).IsTrue();
        await Assert.That(raw).Contains("T");
    }

    [Test]
    public async Task EntriesAreMinimalAndNewestFirst()
    {
        site.SkipIfUnavailable();

        var games = await GetChangedAsync(DateTimeOffset.UtcNow.AddDays(-3));

        await Assert.That(Ids(games).AsEnumerable()).IsEquivalentTo([TestData.Games.Active, TestData.Games.InSaintPetersburg]);
        await Assert.That(Ids(games)[0]).IsEqualTo(TestData.Games.Active);
        await Assert.That(string.Join(",", games[0].EnumerateObject().Select(p => p.Name)))
            .IsEqualTo("id,deleted_flag,update_date");
    }

    [Test]
    public async Task MergedGamePointsToTheMainOne()
    {
        site.SkipIfUnavailable();

        try
        {
            await Database.InsertMergedGameAsync(site.ConnectionString, 990, TestData.Games.Active);

            var games = await GetChangedAsync(DateTimeOffset.UtcNow.AddHours(-1));

            // redirect_id — строка. С числом KogdaIgraClient не разберёт весь список, и синхронизация joinrpg.ru встанет.
            await Assert.That(games.GetRawText()).IsEqualTo($"[{{\"id\":990,\"redirect_id\":\"{TestData.Games.Active}\"}}]");
        }
        finally
        {
            await site.ResetDatabaseAsync();
        }
    }

    [Test]
    [Arguments("")]
    [Arguments("?timestamp=abc")]
    [Arguments("?timestamp=1abc")]
    public async Task MissingOrBrokenTimestampMeansFromTheBeginning(string query)
    {
        site.SkipIfUnavailable();

        using var client = site.CreateClient();
        var games = JsonDocument.Parse(await client.GetStringAsync($"/api/game/changed.php{query}")).RootElement;

        // Сид начинается с девятисотых игр, и самая старая правка — несколько месяцев назад.
        await Assert.That(Ids(games)).Contains(TestData.Games.Deleted);
    }
}
