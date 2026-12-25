namespace KogdaIgra.CompatTests;

/// <summary>
/// Контракт лент изменений <c>/lenta/*</c> — рабочий инструмент модераторов.
/// Все ленты закрыты правом <c>EDIT_GAMES</c> и показывают записи <c>ki_updates</c>
/// за последние три месяца (<c>appcode/logic/updates.php</c>).
/// </summary>
[ClassDataSource<SiteFixture>(Shared = SharedType.PerTestSession)]
public class UpdatesFeedTests(SiteFixture site)
{
    private async Task<string> GetAsModeratorAsync(string url)
    {
        using var client = await site.CreateLoggedInClientAsync(TestData.ModeratorUserId);
        var body = await client.GetStringAsync(url);
        await Assert.That(SiteResponse.ContainsDatabaseError(body)).IsFalse();
        return body;
    }

    [Test]
    [Arguments("/lenta/internal/")]
    [Arguments("/lenta/patrol/")]
    [Arguments("/lenta/photo/")]
    [Arguments("/lenta/photo-patrol/")]
    [Arguments("/lenta/polygon/")]
    public async Task FeedIsClosedToAnonymousVisitor(string url)
    {
        site.SkipIfUnavailable();

        using var client = site.CreateClient(followRedirects: false);
        using var response = await client.GetAsync(url);

        // check_edit_priv() не прошёл — return_to_main(), то есть 302 на /.
        await Assert.That((int)response.StatusCode).IsEqualTo(302);
        await Assert.That(response.Headers.Location!.OriginalString).IsEqualTo("/");
    }

    [Test]
    [Arguments("/lenta/internal/", "Лента изменений :: Внутреняя")]
    [Arguments("/lenta/patrol/", "Лента изменений :: Патруль")]
    [Arguments("/lenta/photo/", "Лента изменений :: Фотоотчеты")]
    [Arguments("/lenta/polygon/", "Лента изменений :: Полигоны")]
    public async Task FeedTitleIsRenderedForModerator(string url, string pageName)
    {
        site.SkipIfUnavailable();

        var document = SiteResponse.Parse(await GetAsModeratorAsync(url));

        // Заголовок БЕЗ префикса «КогдаИгра: », в отличие от всех остальных страниц:
        // ленты зовут write_header() напрямую, минуя TopMenu::get_page_title().
        // Опечатка «Внутреняя» — тоже из исходника, воспроизводится как есть.
        await Assert.That(document.Title).IsEqualTo(pageName);
    }

    [Test]
    public async Task InternalFeedShowsRecentUpdates()
    {
        site.SkipIfUnavailable();

        var text = SiteResponse.Parse(await GetAsModeratorAsync("/lenta/internal/")).Body!.TextContent;

        // Общая лента показывает все свежие правки — и модератора, и анонимные.
        await Assert.That(text).Contains(TestData.ActiveGameName);
        await Assert.That(text).Contains(TestData.SaintPetersburgGameName);
    }

    [Test]
    public async Task PatrolFeedHidesOwnUpdates()
    {
        site.SkipIfUnavailable();

        var text = SiteResponse.Parse(await GetAsModeratorAsync("/lenta/patrol/")).Body!.TextContent;

        // «Патруль» — это ku.user_id <> мой: свои правки проверять незачем.
        // Правка модератора сделана над активной игрой, анонимная — над петербургской.
        await Assert.That(text).Contains(TestData.SaintPetersburgGameName);
        await Assert.That(text).DoesNotContain(TestData.ActiveGameName);
    }

    [Test]
    public async Task PersonalFeedShowsOnlyThatUsersUpdates()
    {
        site.SkipIfUnavailable();

        // /lenta/user/<id> разворачивается .htaccess в index.php?id=<id>.
        var body = await GetAsModeratorAsync($"/lenta/user/{TestData.ModeratorUserId}");
        var document = SiteResponse.Parse(body);

        await Assert.That(document.Title)
            .IsEqualTo($"Лента изменений {TestData.ModeratorUserName}");

        var text = document.Body!.TextContent;
        await Assert.That(text).Contains(TestData.ActiveGameName);
        await Assert.That(text).DoesNotContain(TestData.SaintPetersburgGameName);
    }

    [Test]
    public async Task PersonalFeedWithoutUserRedirectsToHomePage()
    {
        site.SkipIfUnavailable();

        using var client = await site.CreateLoggedInClientAsync(
            TestData.ModeratorUserId, followRedirects: false);
        using var response = await client.GetAsync("/lenta/user/index.php");

        await Assert.That((int)response.StatusCode).IsEqualTo(302);
        await Assert.That(response.Headers.Location!.OriginalString).IsEqualTo("/");
    }

    [Test]
    public async Task IpFeedShowsUpdatesFromThatAddress()
    {
        site.SkipIfUnavailable();

        var body = await GetAsModeratorAsync($"/lenta/ip/{TestData.AnonymousUpdateIp}");
        var document = SiteResponse.Parse(body);

        // У ленты по IP заголовок задаётся только через TopMenu, write_header там
        // вызывается без аргумента — поэтому префикс на месте, в отличие от других лент.
        await Assert.That(document.Title).IsEqualTo($"КогдаИгра: Лента {TestData.AnonymousUpdateIp}");
        await Assert.That(document.Body!.TextContent).Contains(TestData.SaintPetersburgGameName);
    }

    [Test]
    public async Task IpFeedRejectsMalformedAddress()
    {
        site.SkipIfUnavailable();

        // Адрес проверяется filter_var(FILTER_VALIDATE_IP); «999.999.999.999»
        // проходит маршрут .htaccess (цифры и точки), но валидацию — нет.
        using var client = await site.CreateLoggedInClientAsync(
            TestData.ModeratorUserId, followRedirects: false);
        using var response = await client.GetAsync("/lenta/ip/999.999.999.999");

        await Assert.That((int)response.StatusCode).IsEqualTo(302);
        await Assert.That(response.Headers.Location!.OriginalString).IsEqualTo("/");
    }

    [Test]
    public async Task AnonymousUpdateIsAttributedToAnonymous()
    {
        site.SkipIfUnavailable();

        var text = SiteResponse.Parse(
            await GetAsModeratorAsync($"/lenta/ip/{TestData.AnonymousUpdateIp}")).Body!.TextContent;

        // user_id = 0 не совпадает ни с одним пользователем, username остаётся пустым,
        // и строка подписывается «Аноним» (show_updates.php).
        await Assert.That(text).Contains("Аноним");
    }

    /// <summary>Вошедшему без права <c>EDIT_GAMES</c> ленты закрыты так же, как гостю.</summary>
    [Test]
    [Arguments("/lenta/internal/")]
    [Arguments("/lenta/ip/" + TestData.AnonymousUpdateIp)]
    [Arguments("/lenta/user/9900")]
    public async Task FeedIsClosedToUserWithoutPrivileges(string url)
    {
        site.SkipIfUnavailable();

        using var client = await site.CreateLoggedInClientAsync(TestData.PlainUserId, followRedirects: false);
        using var response = await client.GetAsync(url);

        await Assert.That((int)response.StatusCode).IsEqualTo(302);
        await Assert.That(response.Headers.Location!.OriginalString).IsEqualTo("/");
    }

    /// <summary>
    /// Строка после даты: кто, что сделал и с чем. Записи всех видов — в конце <c>db/testdata/games.sql</c>.
    /// </summary>
    [Test]
    [Arguments("Изменено описание игры", $"Аноним ({TestData.AnonymousUpdateIp}?): Изменено описание игры «{TestData.SaintPetersburgGameName}»")]
    [Arguments("Полигон переименован", "testmoderator: Полигон переименован Тестовый полигон")]
    [Arguments("Добавлена новая рецензия", "testadmin: Добавлена новая рецензия «Игра с отзывами» [Текст рецензии]")]
    [Arguments("Добавлен фотоотчет", "testadmin: Добавлен фотоотчет «Игра с отзывами» Фотограф/https://example.com/фото")]
    [Arguments("Автор ассоциирован", "testmoderator: Автор ассоциирован с ЖЖ testplain Текстовый Автор")]
    [Arguments("example.com/анонс", "Аноним (203.0.113.8?): Игра добавлена пользователем example.com/анонс?to=https://example.org/")]
    [Arguments("events/20777", "Аноним (203.0.113.8?): Игра добавлена пользователем http://inf.allrpg.info/events/20777/")]
    public async Task LineTellsWhoDidWhat(string marker, string expected)
    {
        site.SkipIfUnavailable();

        var text = (await FindLineAsync(marker)).TextContent;

        await Assert.That(string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)))
            .EndsWith($" {expected}");
    }

    [Test]
    [Arguments("Изменено описание игры", $"/lenta/ip/{TestData.AnonymousUpdateIp} /game/905/")]
    [Arguments("Добавлена новая рецензия", "/user/testadmin /game/913/ https://example.com/отзыв")]
    [Arguments("example.com/анонс", "/lenta/ip/203.0.113.8 http://example.com/анонс?to=https://example.org/")]
    public async Task LineLinksToEverythingItMentions(string marker, string expected)
    {
        site.SkipIfUnavailable();

        var links = (await FindLineAsync(marker)).QuerySelectorAll("a").Select(a => a.GetAttribute("href"));

        await Assert.That(string.Join(' ', links)).IsEqualTo(expected);
    }

    /// <summary>«5 июля 2026 года, 9:05» — по московскому времени, часы без нуля впереди.</summary>
    [Test]
    public async Task LineStartsWithMoscowTime()
    {
        site.SkipIfUnavailable();

        var text = (await FindLineAsync("Полигон переименован")).TextContent.Trim();

        await Assert.That(text).StartsWith("2 ");
        await Assert.That(text).Contains(" года, 1:05");
    }

    [Test]
    public async Task PhotoFeedsShowOnlyPhotoUpdates()
    {
        site.SkipIfUnavailable();

        foreach (var url in new[] { "/lenta/photo/", "/lenta/photo-patrol/" })
        {
            var text = SiteResponse.Parse(await GetAsModeratorAsync(url)).Body!.TextContent;
            await Assert.That(text).Contains("Добавлен фотоотчет");
            await Assert.That(text).DoesNotContain("Изменено описание игры");
        }
    }

    [Test]
    public async Task PolygonFeedShowsOnlyPolygonUpdates()
    {
        site.SkipIfUnavailable();

        var text = SiteResponse.Parse(await GetAsModeratorAsync("/lenta/polygon/")).Body!.TextContent;

        await Assert.That(text).Contains("Полигон переименован");
        await Assert.That(text).DoesNotContain("Изменено описание игры");
    }

    /// <summary>Строка полной ленты. Записи об активной игре пропускаются: их добавляют другие тесты.</summary>
    private async Task<AngleSharp.Dom.IElement> FindLineAsync(string marker)
    {
        var rows = SiteResponse.Parse(await GetAsModeratorAsync("/lenta/internal/")).QuerySelectorAll("tr td");
        return rows.First(row => row.TextContent.Contains(marker) && !row.TextContent.Contains(TestData.ActiveGameName));
    }
}
