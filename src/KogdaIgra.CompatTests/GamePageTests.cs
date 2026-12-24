namespace KogdaIgra.CompatTests;

/// <summary>
/// Контракт страницы игры <c>/game/&lt;id&gt;/</c>.
/// Слаг не используется: <c>ki_games.uri</c> — это внешняя ссылка на сайт игры,
/// а не адрес страницы (uifuncs.php: get_game_profile_link).
/// </summary>
[ClassDataSource<SiteFixture>(Shared = SharedType.PerTestSession)]
public class GamePageTests(SiteFixture site)
{
    private async Task<string> GetGamePageAsync(int gameId)
    {
        using var client = site.CreateClient();
        var body = await client.GetStringAsync($"/game/{gameId}/");
        await Assert.That(SiteResponse.ContainsDatabaseError(body)).IsFalse();
        return body;
    }

    [Test]
    public async Task TitleIsSiteNamePlusGameName()
    {
        site.SkipIfUnavailable();

        var document = SiteResponse.Parse(await GetGamePageAsync(TestData.Games.Active));

        await Assert.That(document.Title).IsEqualTo($"КогдаИгра: {TestData.ActiveGameName}");
    }

    [Test]
    public async Task DeletedGameShowsRemovalNotice()
    {
        site.SkipIfUnavailable();

        // deleted_flag = 1: страница отвечает, но вместо игры — сообщение об удалении.
        var text = SiteResponse.Parse(await GetGamePageAsync(TestData.Games.Deleted)).Body!.TextContent;

        await Assert.That(text).Contains("удалена");
    }

    [Test]
    public async Task GameAwaitingModerationShowsModerationNotice()
    {
        site.SkipIfUnavailable();

        // deleted_flag = -1: игра добавлена пользователем и ещё не одобрена.
        var text = SiteResponse.Parse(
            await GetGamePageAsync(TestData.Games.AwaitingModeration)).Body!.TextContent;

        await Assert.That(text).Contains("модерации");
    }

    [Test]
    public async Task VisibleEmailIsRendered()
    {
        site.SkipIfUnavailable();

        var body = await GetGamePageAsync(TestData.Games.Active);

        await Assert.That(body).Contains("dragon@example.com");
    }

    [Test]
    public async Task HiddenEmailIsNotLeakedToAnonymousVisitor()
    {
        site.SkipIfUnavailable();

        // hide_email = 1 и пользователь не залогинен — адрес не должен появиться
        // в разметке ни ссылкой, ни текстом.
        var body = await GetGamePageAsync(TestData.Games.WithHiddenEmail);

        await Assert.That(body).DoesNotContain("secret@example.com");
    }

    [Test]
    public async Task HeadingIsFollowedByComment()
    {
        site.SkipIfUnavailable();

        var document = SiteResponse.Parse(await GetGamePageAsync(TestData.Games.Active));

        await Assert.That(document.QuerySelector("h1")!.TextContent).IsEqualTo(TestData.ActiveGameName);
        await Assert.That(document.QuerySelector(".game_comment_header")!.TextContent)
            .IsEqualTo($"({TestData.CommentOnlyPhrase})");

        // «Нет нужной игры? Добавьте…» на странице игры не показывается.
        await Assert.That(document.Body!.TextContent).DoesNotContain("Нет нужной игры");
    }

    [Test]
    public async Task GameIsShownAsSingleRowOfCalendar()
    {
        site.SkipIfUnavailable();

        var document = SiteResponse.Parse(await GetGamePageAsync(TestData.Games.WithReviews));
        var row = document.QuerySelectorAll("#calendar tr").Skip(1).Single();

        // В отличие от календаря: дата с годом, название без ссылки, счётчиков рецензий и фото нет.
        await Assert.That(row.QuerySelector(".game_date")!.TextContent.Trim())
            .IsEqualTo($"15–16\u00a0марта\u00a0{TestData.CurrentYear}\u00a0г.");
        await Assert.That(row.QuerySelector(".game_name")!.TextContent.Trim()).IsEqualTo(TestData.WithReviewsGameName);
        await Assert.That(row.QuerySelectorAll(".game_name a").Length).IsEqualTo(0);
        await Assert.That(row.QuerySelector("td")!.TextContent).DoesNotContain("рецензи");
    }

    [Test]
    public async Task PreviousDatesAreListed()
    {
        site.SkipIfUnavailable();

        var postponed = SiteResponse.Parse(await GetGamePageAsync(TestData.Games.Active)).Body!.TextContent;
        await Assert.That(postponed).Contains("Старые даты");
        await Assert.That(postponed).Contains($"1–2\u00a0мая\u00a0{TestData.CurrentYear}\u00a0г.");

        var other = SiteResponse.Parse(await GetGamePageAsync(TestData.Games.WithReviews)).Body!.TextContent;
        await Assert.That(other).DoesNotContain("Старые даты");
    }

    [Test]
    public async Task AllrpgProfileIsLinked()
    {
        site.SkipIfUnavailable();

        var document = SiteResponse.Parse(await GetGamePageAsync(TestData.Games.Active));

        await Assert.That(document.QuerySelector($"a[href='http://inf.allrpg.info/events/{TestData.KnownAllrpgId}/']"))
            .IsNotNull();
    }

    [Test]
    public async Task OnlyFutureGameCanBeAddedToGoogleCalendar()
    {
        site.SkipIfUnavailable();

        // 909 — заведомо будущая игра, 908 — заведомо прошедшая.
        var future = SiteResponse.Parse(await GetGamePageAsync(909));
        var link = future.QuerySelectorAll("a").Single(a => a.TextContent == "Добавить в Google Calendar").GetAttribute("href")!;
        var year = TestData.CurrentYear + 1;
        await Assert.That(link).StartsWith("http://www.google.com/calendar/event?action=TEMPLATE&text=");
        await Assert.That(link).Contains($"&dates={year}0601T000000/{year}0601T235900&");
        await Assert.That(link).EndsWith("/game/909/");

        await Assert.That(await GetGamePageAsync(908)).DoesNotContain("Google Calendar");
    }

    [Test]
    public async Task SpecialCharactersInTitleDoNotBreakIt()
    {
        site.SkipIfUnavailable();

        var document = SiteResponse.Parse(await GetGamePageAsync(TestData.Games.CancelledConvention));

        await Assert.That(document.Title).IsEqualTo($"КогдаИгра: {TestData.CancelledConventionName}");
    }

    [Test]
    [Arguments("/game/915/")]
    [Arguments("/game/")]
    [Arguments("/game/0/")]
    public async Task HiddenGameAndEmptyIdRedirectToHomePage(string url)
    {
        site.SkipIfUnavailable();

        // 915 скрыта редактором (show_flags = 1).
        using var client = site.CreateClient(followRedirects: false);
        using var response = await client.GetAsync(url);

        await Assert.That((int)response.StatusCode).IsEqualTo(302);
        await Assert.That(response.Headers.Location!.OriginalString).IsEqualTo("/");
    }

    [Test]
    public async Task UnknownGameShowsMessage()
    {
        site.SkipIfUnavailable();

        await Assert.That(await GetGamePageAsync(99999)).Contains("Игра не найдена");
    }

    [Test]
    [Arguments("")]
    [Arguments("abc")]
    public async Task IdIsAcceptedInQueryOfFullAddress(string garbage)
    {
        site.SkipIfUnavailable();

        using var client = site.CreateClient();
        var document = SiteResponse.Parse(await client.GetStringAsync($"/game/index.php?id={TestData.Games.Active}{garbage}"));

        await Assert.That(document.Title).IsEqualTo($"КогдаИгра: {TestData.ActiveGameName}");
    }

    [Test]
    public async Task NonNumericIdIsNotFound()
    {
        site.SkipIfUnavailable();

        using var client = site.CreateClient();
        using var response = await client.GetAsync("/game/abc/");

        await Assert.That((int)response.StatusCode).IsEqualTo(404);
    }
}
