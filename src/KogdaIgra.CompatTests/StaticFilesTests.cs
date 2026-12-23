namespace KogdaIgra.CompatTests;

/// <summary>Файлы, которые сайт отдаёт как есть. На часть из них ссылаются снаружи: баннеры, поиск в браузере.</summary>
[ClassDataSource<SiteFixture>(Shared = SharedType.PerTestSession)]
public class StaticFilesTests(SiteFixture site)
{
    [Test]
    [Arguments("/default.css")]
    [Arguments("/favicon.ico")]
    [Arguments("/sitemap.txt")]
    [Arguments("/img/kogda-igra.png")]
    [Arguments("/img/kogda-igra.gif")]
    [Arguments("/img/userinfo.gif")]
    [Arguments("/img/telegram.png")]
    [Arguments("/img/vk.png")]
    [Arguments("/img/banners/kogra-igra-88x31.gif")]
    [Arguments("/img/banners/kogra-igra-88x31.png")]
    [Arguments("/img/game-type-icons/pole.jpg")]
    public async Task FileIsServed(string path)
    {
        site.SkipIfUnavailable();

        using var client = site.CreateClient();
        using var response = await client.GetAsync(path);

        await Assert.That((int)response.StatusCode).IsEqualTo(200);
        await Assert.That(response.Content.Headers.ContentType!.MediaType).IsNotEqualTo("text/html");
        await Assert.That((await response.Content.ReadAsByteArrayAsync()).Length).IsGreaterThan(0);
    }

    [Test]
    public async Task OpenSearchDescriptionPointsToSearch()
    {
        site.SkipIfUnavailable();

        using var client = site.CreateClient();
        var body = await client.GetStringAsync("/opensearch.xml");

        await Assert.That(body).Contains("/search.php?search={searchTerms}");
        await Assert.That(body).Contains("/api/search-suggest/?search={searchTerms}");
    }

    [Test]
    public async Task RobotsAreKeptAwayFromSearchResults()
    {
        site.SkipIfUnavailable();

        using var client = site.CreateClient();
        var body = await client.GetStringAsync("/robots.txt");

        await Assert.That(body).Contains("Disallow: /find/");
    }
}
