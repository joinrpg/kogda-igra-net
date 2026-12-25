namespace KogdaIgra.CompatTests;

/// <summary>
/// Контракт страницы статистики <c>/stat/</c>. Открыта всем.
/// Таблица строится по годам из <c>ki_years_cache</c>, а числа считаются
/// подзапросами по <c>ki_games</c> (<c>appcode/logic/stat.php</c>).
/// </summary>
[ClassDataSource<SiteFixture>(Shared = SharedType.PerTestSession)]
public class StatisticsTests(SiteFixture site)
{
    private async Task<string> GetStatisticsAsync()
    {
        using var client = site.CreateClient();
        var body = await client.GetStringAsync("/stat/");
        await Assert.That(SiteResponse.ContainsDatabaseError(body)).IsFalse();
        return body;
    }

    [Test]
    public async Task PageIsPublicAndTitled()
    {
        site.SkipIfUnavailable();

        var document = SiteResponse.Parse(await GetStatisticsAsync());

        await Assert.That(document.Title).IsEqualTo("КогдаИгра: Статистика");
    }

    [Test]
    public async Task TableHasYearAndEventColumns()
    {
        site.SkipIfUnavailable();

        var text = SiteResponse.Parse(await GetStatisticsAsync()).Body!.TextContent;

        await Assert.That(text).Contains("Год");
        await Assert.That(text).Contains("Мероприятия");
        await Assert.That(text).Contains("% Отмен и переносов");
    }

    [Test]
    public async Task CurrentYearIsListed()
    {
        site.SkipIfUnavailable();

        var text = SiteResponse.Parse(await GetStatisticsAsync()).Body!.TextContent;

        // Год попадает в таблицу через ki_years_cache, который засеян фикстурами.
        await Assert.That(text).Contains(TestData.CurrentYear.ToString());
    }

    [Test]
    public async Task RowsCountEventsAndGames()
    {
        site.SkipIfUnavailable();

        var document = SiteResponse.Parse(await GetStatisticsAsync());
        var rows = document.QuerySelectorAll("table tr")
            .Select(tr => tr.QuerySelectorAll("td").Select(td => int.Parse(td.TextContent)).ToArray())
            .Where(cells => cells.Length > 0)
            .ToDictionary(cells => cells[0], cells => string.Join(" ", cells.Skip(1)));

        // Следующий год: две игры, обе состоятся.
        await Assert.That(rows[TestData.CurrentYear + 1]).IsEqualTo("2 2 0 2 2 0");

        // Прошлый: отменён конвент — среди событий отмены есть, среди игр нет. Остальное зависит от месяца запуска.
        var lastYear = rows[TestData.CurrentYear - 1].Split(' ').Select(int.Parse).ToArray();
        await Assert.That(lastYear[1]).IsEqualTo(lastYear[0] - 1);
        await Assert.That(lastYear[2]).IsEqualTo(100 / lastYear[0]);
        await Assert.That(lastYear[5]).IsEqualTo(0);
    }

    [Test]
    public async Task DisclaimerIsShown()
    {
        site.SkipIfUnavailable();

        var text = SiteResponse.Parse(await GetStatisticsAsync()).Body!.TextContent;

        await Assert.That(text).Contains("предварительной, нечеткой и неофициальной");
    }
}
