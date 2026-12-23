namespace KogdaIgra.CompatTests;

/// <summary>Редиректы со старых доменов и адресов (<c>public_html/.htaccess</c>).</summary>
[ClassDataSource<SiteFixture>(Shared = SharedType.PerTestSession)]
public class LegacyUrlTests(SiteFixture site)
{
    [Test]
    [Arguments("www.kogda-igra.ru", "/2020/?a=1", "/2020/?a=1")]
    [Arguments("www.kogda-igra.ru", "/", "/")]
    [Arguments("kogda-igra.spb.ru", "/", "/spb/")]
    [Arguments("www.kogda-igra.spb.ru", "/2020/?a=1", "/spb/2020/?a=1")]
    [Arguments("kogda-igra.msk.ru", "/2020/", "/msk/2020/")]
    [Arguments("www.kogda-igra.msk.ru", "/", "/msk/")]
    public async Task OldDomainRedirectsToMainOne(string host, string pathAndQuery, string expected)
    {
        site.SkipIfUnavailable();

        using var client = site.CreateClient(followRedirects: false);
        using var request = new HttpRequestMessage(HttpMethod.Get, pathAndQuery);
        request.Headers.Host = host;
        using var response = await client.SendAsync(request);

        // Схема не закрепляется: PHP уводит на http, а оттуда — редирект на https.
        await Assert.That((int)response.StatusCode).IsEqualTo(301);
        await Assert.That(response.Headers.Location!.Authority).IsEqualTo("kogda-igra.ru");
        await Assert.That(response.Headers.Location!.PathAndQuery).IsEqualTo(expected);
    }

    [Test]
    [Arguments("/reviews/901", "/game/901/")]
    [Arguments("/reviews/901/?a=b", "/game/901/?a=b")]
    public async Task OldReviewPageRedirectsToGame(string pathAndQuery, string expected)
    {
        site.SkipIfUnavailable();

        using var client = site.CreateClient(followRedirects: false);
        using var response = await client.GetAsync(pathAndQuery);

        // Apache присылает полный адрес, порт — относительный: для браузера это одно и то же.
        await Assert.That((int)response.StatusCode).IsEqualTo(301);
        await Assert.That(new Uri(site.BaseUrl, response.Headers.Location!).PathAndQuery).IsEqualTo(expected);

        // Проверяльщики ссылок ходят методом HEAD.
        using var head = await client.SendAsync(new HttpRequestMessage(HttpMethod.Head, pathAndQuery));
        await Assert.That((int)head.StatusCode).IsEqualTo(301);
    }

    [Test]
    [Arguments("/appcode")]
    [Arguments("/appcode/funcs.php")]
    public async Task ApplicationCodeIsNotServed(string path)
    {
        site.SkipIfUnavailable();

        using var client = site.CreateClient(followRedirects: false);
        using var response = await client.GetAsync(path);

        await Assert.That((int)response.StatusCode).IsEqualTo(302);
        await Assert.That(new Uri(site.BaseUrl, response.Headers.Location!).AbsolutePath).IsEqualTo("/");
    }
}
