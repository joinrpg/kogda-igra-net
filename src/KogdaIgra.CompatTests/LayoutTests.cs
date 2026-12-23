using AngleSharp.Html.Dom;

namespace KogdaIgra.CompatTests;

/// <summary>
/// Контракт общего макета (<c>appcode/top_menu.php</c>, <c>TopMenu::show</c>) на страницах вне календаря.
/// Выделение текущего региона и года в самом календаре — в <see cref="HomePageTests"/> и соседях.
/// </summary>
[ClassDataSource<SiteFixture>(Shared = SharedType.PerTestSession)]
public class LayoutTests(SiteFixture site)
{
    private async Task<IHtmlDocument> GetAboutAsync()
    {
        using var client = site.CreateClient();
        var body = await client.GetStringAsync("/about/");
        await Assert.That(SiteResponse.ContainsDatabaseError(body)).IsFalse();
        return SiteResponse.Parse(body);
    }

    [Test]
    public async Task HeadLinksWorkingStylesheetAndSearchDescription()
    {
        site.SkipIfUnavailable();

        var document = await GetAboutAsync();

        await Assert.That(document.QuerySelector("link[rel=search]")!.GetAttribute("href")).IsEqualTo("/opensearch.xml");

        // Адрес таблицы стилей содержит версию для сброса кеша, у каждой цели свою,
        // поэтому проверяется, что по нему действительно лежит CSS.
        var stylesheet = document.QuerySelector("link[rel=stylesheet]")!.GetAttribute("href")!;
        using var client = site.CreateClient();
        var css = await client.GetStringAsync(new Uri(new Uri(site.BaseUrl, "/about/"), stylesheet));
        await Assert.That(css).Contains(".menu_strip");
    }

    [Test]
    public async Task HeaderLinksHomeAndNamesThePage()
    {
        site.SkipIfUnavailable();

        var logo = (await GetAboutAsync()).QuerySelector(".logo_text")!;

        await Assert.That(logo.TextContent.Trim()).IsEqualTo("КогдаИгра: О нас");
        await Assert.That(logo.QuerySelector("a")!.GetAttribute("href")).IsEqualTo("/");
    }

    [Test]
    public async Task SearchFormPostsToSearchPage()
    {
        site.SkipIfUnavailable();

        var form = (await GetAboutAsync()).GetElementById("search_form")!;

        await Assert.That(form.GetAttribute("action")).IsEqualTo("/search.php");
        await Assert.That(form.GetAttribute("method")).IsEqualTo("post");
        await Assert.That(form.QuerySelector("input[type=search]")!.GetAttribute("name")).IsEqualTo("search");
    }

    [Test]
    public async Task RegionStripFollowsReferenceBookExceptUkraine()
    {
        site.SkipIfUnavailable();

        var strip = (await GetAboutAsync()).QuerySelectorAll(".menu_strip")[0];
        var links = strip.QuerySelectorAll("a").Select(a => $"{a.GetAttribute("href")} {a.TextContent.Trim()}");

        // Порядок — по номеру региона. «Украина» (10) из меню убрана прямо в коде, её страница при этом работает.
        await Assert.That(string.Join("\n", links)).IsEqualTo(
            string.Join(
                "\n",
                "/ Все игры",
                "/spb/ Северо-Запад",
                "/msk/ Москва и Центральный регион",
                "/ural/ Урал",
                "/sibir/ Сибирь",
                "/south/ Юг России",
                "/dv/ Дальний Восток",
                "/volga/ Поволжье",
                "/bel/ Беларусь",
                "/foreign/ Зарубежье"));
    }

    [Test]
    public async Task YearStripLinksYearsWithGames()
    {
        site.SkipIfUnavailable();

        var strip = (await GetAboutAsync()).QuerySelectorAll(".menu_strip")[1];

        // Вне календаря текущий год — тоже ссылка, а не выделенная кнопка.
        var current = strip.QuerySelectorAll("a").Single(a => a.TextContent.Trim() == $"{TestData.CurrentYear}");
        await Assert.That(current.GetAttribute("href")).IsEqualTo($"/{TestData.CurrentYear}");
        await Assert.That(strip.QuerySelectorAll(".passive").Length).IsEqualTo(0);
    }

    [Test]
    public async Task ButtonOfCurrentPageIsNotALink()
    {
        site.SkipIfUnavailable();

        var about = await GetAboutAsync();
        await Assert.That(about.QuerySelectorAll(".passive").Select(b => b.TextContent.Trim()).Single()).IsEqualTo("О нас");

        using var client = site.CreateClient();
        var other = SiteResponse.Parse(await client.GetStringAsync("/game/thanks"));
        await Assert.That(other.QuerySelector(".menu_box a[href='/about/']")!.TextContent).IsEqualTo("О нас");
    }

    [Test]
    public async Task AnonymousVisitorIsOfferedToLogInAndToAddGame()
    {
        site.SkipIfUnavailable();

        var document = await GetAboutAsync();
        var menu = document.QuerySelector(".menu_box")!;

        await Assert.That(menu.QuerySelector("a[href='/login/joinrpg/']")!.TextContent).IsEqualTo("Войти через JoinRPG");
        await Assert.That(menu.QuerySelector("form[action='/edit/game?id=']")).IsNotNull();
        await Assert.That(menu.QuerySelector("a[href='/edit/']")).IsNull();

        // Подсказка под меню: форма, бот и почта редакции.
        await Assert.That(document.QuerySelector("body > a[href='/edit/game?id=']")!.TextContent).IsEqualTo("Добавьте");
        await Assert.That(document.QuerySelector("body > a[href='https://t.me/kogda_igra_bot']")).IsNotNull();
        await Assert.That(document.Body!.TextContent).Contains("Нет нужной игры");
    }

    [Test]
    public async Task BannerShowsLevelAndTurnsAddressesIntoLinks()
    {
        site.SkipIfUnavailable();

        // Текст — SiteFixture.BannerText: уровень до двоеточия становится классом, адрес — ссылкой.
        var banner = (await GetAboutAsync()).QuerySelector(".site_banner")!;

        await Assert.That(banner.ClassList.Contains("site_banner_info")).IsTrue();
        await Assert.That(banner.TextContent).IsEqualTo("Проверка <баннера>: https://example.com/news?a=1&b=2 и дальше");
        await Assert.That(banner.QuerySelectorAll("a").Single().GetAttribute("href")).IsEqualTo("https://example.com/news?a=1&b=2");
    }
}
