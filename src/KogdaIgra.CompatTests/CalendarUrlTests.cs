namespace KogdaIgra.CompatTests;

/// <summary>
/// Адреса календаря — правила <c>public_html/.htaccess</c> и разбор параметров в <c>index.php</c>.
/// Раздел узнаётся по заголовку страницы, список игр проверяют остальные тесты.
/// </summary>
[ClassDataSource<SiteFixture>(Shared = SharedType.PerTestSession)]
public class CalendarUrlTests(SiteFixture site)
{
    private const string AllRegions = "Все игры";
    private const string Moscow = "Москва и Центральный регион";

    private async Task CheckTitleAsync(string url, string region, int year)
    {
        using var client = site.CreateClient(followRedirects: false);
        using var response = await client.GetAsync(url);
        var body = await response.Content.ReadAsStringAsync();

        await Assert.That((int)response.StatusCode).IsEqualTo(200);
        await Assert.That(SiteResponse.ContainsDatabaseError(body)).IsFalse();
        await Assert.That(SiteResponse.Parse(body).Title).IsEqualTo($"КогдаИгра: {region}\u00a0{year}");
    }

    [Test]
    [Arguments("spb", "Северо-Запад")]
    [Arguments("msk", Moscow)]
    [Arguments("ural", "Урал")]
    [Arguments("sibir", "Сибирь")]
    [Arguments("south", "Юг России")]
    [Arguments("dv", "Дальний Восток")]
    [Arguments("volga", "Поволжье")]
    [Arguments("ua", "Украина")]
    [Arguments("bel", "Беларусь")]
    [Arguments("foreign", "Зарубежье")]
    // Старые адреса: Казахстан теперь в «Зарубежье», а региона nw в справочнике больше нет.
    [Arguments("kz", "Зарубежье")]
    [Arguments("nw", AllRegions)]
    [Arguments("konvent", AllRegions)]
    public async Task SectionOpensWithAndWithoutYear(string section, string region)
    {
        site.SkipIfUnavailable();

        await CheckTitleAsync($"/{section}/", region, TestData.CurrentYear);
        await CheckTitleAsync($"/{section}", region, TestData.CurrentYear);
        await CheckTitleAsync($"/{section}/2020/", region, 2020);
        await CheckTitleAsync($"/{section}/2020", region, 2020);
    }

    [Test]
    [Arguments("/2020", AllRegions, 2020)]
    [Arguments("/2020/", AllRegions, 2020)]
    [Arguments("/best/2020/", AllRegions, 2020)]
    [Arguments("/best/msk/2020/", Moscow, 2020)]
    [Arguments("/best/nosuchregion/2020/", AllRegions, 2020)]
    // Год по умолчанию у этого адреса записан в .htaccess.
    [Arguments("/best/msk/", Moscow, 2014)]
    [Arguments("/?region_name=msk&year=2020", Moscow, 2020)]
    [Arguments("/?region=99&year=2020", AllRegions, 2020)]
    [Arguments("/index.php?region=3&year=2020", Moscow, 2020)]
    // Старый код kz понимает только раздел /kz/.
    [Arguments("/best/kz/2020/", AllRegions, 2020)]
    [Arguments("/?region_name=kz&year=2020", AllRegions, 2020)]
    // Короткий адрес важнее параметров.
    [Arguments("/msk/2020/?year=2019&region=2", Moscow, 2020)]
    public async Task AddressSelectsRegionAndYear(string url, string region, int year)
    {
        site.SkipIfUnavailable();

        await CheckTitleAsync(url, region, year);
    }

    [Test]
    public async Task ZeroYearMeansCurrent()
    {
        site.SkipIfUnavailable();

        await CheckTitleAsync("/?year=0", AllRegions, TestData.CurrentYear);
    }

    [Test]
    [Arguments("/1000/")]
    [Arguments("/2011garbage")]
    [Arguments("/msk/abc/")]
    [Arguments("/nosuchregion/2020/")]
    [Arguments("/best/")]
    [Arguments("/?year=")]
    [Arguments("/?year=2011garbage")]
    [Arguments("/?year=-1")]
    public async Task MalformedAddressIsNotFound(string url)
    {
        site.SkipIfUnavailable();

        using var client = site.CreateClient(followRedirects: false);
        using var response = await client.GetAsync(url);

        await Assert.That((int)response.StatusCode).IsEqualTo(404);
        await Assert.That(await response.Content.ReadAsStringAsync()).Contains("Страница не найдена");
    }

    [Test]
    [Arguments("/1980/")]
    [Arguments("/msk/2050/")]
    [Arguments("/best/1950/")]
    [Arguments("/?year=99999999999999999999")]
    public async Task YearOutsideRangeRedirectsToHomePage(string url)
    {
        site.SkipIfUnavailable();

        using var client = site.CreateClient(followRedirects: false);
        using var response = await client.GetAsync(url);

        await Assert.That((int)response.StatusCode).IsEqualTo(302);
        await Assert.That(response.Headers.Location!.OriginalString).IsEqualTo("/");
    }

    [Test]
    public async Task ConventionSectionShowsOnlyConventions()
    {
        site.SkipIfUnavailable();

        using var client = site.CreateClient();
        var document = SiteResponse.Parse(await client.GetStringAsync($"/konvent/{TestData.CurrentYear - 1}/"));

        var games = document.QuerySelectorAll("#calendar td.game_name").Select(td => td.TextContent.Trim());
        await Assert.That(string.Join("|", games)).IsEqualTo(TestData.CancelledConventionName);
    }
}
