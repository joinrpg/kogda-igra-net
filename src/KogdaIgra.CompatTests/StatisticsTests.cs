namespace KogdaIgra.CompatTests;

/// <summary>
/// Контракт страницы статистики <c>/stat/</c>. Открыта всем.
/// Таблица строится по годам из <c>ki_years_cache</c>, а числа считаются
/// подзапросами по <c>ki_games</c> (<c>appcode/logic/stat.php</c>).
/// </summary>
[ClassDataSource<SiteFixture>(Shared = SharedType.PerTestSession)]
[NotPorted(88)]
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
    public async Task DisclaimerIsShown()
    {
        site.SkipIfUnavailable();

        var text = SiteResponse.Parse(await GetStatisticsAsync()).Body!.TextContent;

        await Assert.That(text).Contains("предварительной, нечеткой и неофициальной");
    }
}
