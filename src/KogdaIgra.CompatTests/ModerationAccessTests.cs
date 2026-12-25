namespace KogdaIgra.CompatTests;

/// <summary>
/// Контракт доступа к разделу модерации <c>/edit/</c>.
/// Права проверяются через <c>check_edit_priv()</c> — связку
/// <c>users</c> + <c>user_privs</c> + <c>privs</c> (<c>appcode/user_funcs.php</c>).
/// </summary>
[ClassDataSource<SiteFixture>(Shared = SharedType.PerTestSession)]
public class ModerationAccessTests(SiteFixture site)
{
    /// <summary>
    /// Редактор видит в календаре скрытые игры и почту, а у каждой игры — ссылку «Изменить».
    /// Вошедший без права <c>EDIT_GAMES</c> видит то же, что и гость.
    /// </summary>
    [Test]
    [Arguments(TestData.ModeratorUserId, true)]
    [Arguments(TestData.PlainUserId, false)]
    public async Task OnlyEditorSeesHiddenGamesAndEditLinksInCalendar(int userId, bool isEditor)
    {
        site.SkipIfUnavailable();

        using var client = await site.CreateLoggedInClientAsync(userId);
        var previousYear = SiteResponse.Parse(await client.GetStringAsync($"/{TestData.CurrentYear - 1}/"));
        var currentYear = SiteResponse.Parse(await client.GetStringAsync($"/{TestData.CurrentYear}/"));

        var hiddenRow = previousYear.QuerySelectorAll("#calendar tr")
            .SingleOrDefault(row => row.TextContent.Contains(TestData.HiddenGameName));
        await Assert.That(hiddenRow is not null).IsEqualTo(isEditor);
        await Assert.That(hiddenRow?.GetAttribute("style")).IsEqualTo(isEditor ? "background-color: #C0C0C0" : null);

        var hiddenEmailRow = currentYear.GetElementById($"{TestData.Games.WithHiddenEmail}")!.ParentElement!;
        await Assert.That(hiddenEmailRow.InnerHtml.Contains("mailto:secret@example.com")).IsEqualTo(isEditor);
        await Assert.That(hiddenEmailRow.TextContent.Contains("Скрытый:")).IsEqualTo(isEditor);
        await Assert.That(hiddenEmailRow.QuerySelector("td.game_edit a")?.GetAttribute("href"))
            .IsEqualTo(isEditor ? $"/edit/game?id={TestData.Games.WithHiddenEmail}" : null);

        // Ячеек в строке столько же, сколько заголовков.
        await Assert.That(hiddenEmailRow.Children.Length).IsEqualTo(currentYear.QuerySelectorAll("#calendar th").Length);
    }

    /// <summary>
    /// Прочим PHP тоже находит эту игру, но без почты; порт — нет (<c>docs/divergences.md</c>).
    /// </summary>
    [Test]
    public async Task EditorFindsGameByHiddenEmail()
    {
        site.SkipIfUnavailable();

        using var client = await site.CreateLoggedInClientAsync(TestData.ModeratorUserId);
        var page = SiteResponse.Parse(await client.GetStringAsync("/find/secret@"));

        var row = page.GetElementById($"{TestData.Games.WithHiddenEmail}")?.ParentElement;
        await Assert.That(row).IsNotNull();
        await Assert.That(row!.InnerHtml).Contains("mailto:secret@example.com");
    }

    /// <summary>Иначе после выхода кнопка «Назад» показала бы страницу редактора.</summary>
    [Test]
    public async Task PagesOfSignedInUserAreNotStoredByBrowser()
    {
        site.SkipIfUnavailable();

        using var client = await site.CreateLoggedInClientAsync(TestData.ModeratorUserId);
        using var response = await client.GetAsync("/");

        await Assert.That(response.Headers.CacheControl!.NoStore).IsTrue();
    }

    [Test]
    public async Task UserWithoutPrivilegesSeesOwnNameButNoControlPanel()
    {
        site.SkipIfUnavailable();

        using var client = await site.CreateLoggedInClientAsync(TestData.PlainUserId);
        var text = SiteResponse.Parse(await client.GetStringAsync("/")).Body!.TextContent;

        await Assert.That(text).Contains(TestData.PlainUserName);
        await Assert.That(text).DoesNotContain("Панель");
    }

    [Test]
    public async Task AnonymousVisitorSeesLoginButtonInsteadOfControlPanel()
    {
        site.SkipIfUnavailable();

        using var client = site.CreateClient();
        var text = SiteResponse.Parse(await client.GetStringAsync("/")).Body!.TextContent;

        await Assert.That(text).Contains("Войти через JoinRPG");
        await Assert.That(text).DoesNotContain("Панель");
    }

    [Test]
    public async Task ModeratorSeesControlPanelAndOwnName()
    {
        site.SkipIfUnavailable();

        using var client = await site.CreateLoggedInClientAsync(TestData.ModeratorUserId);
        var text = SiteResponse.Parse(await client.GetStringAsync("/")).Body!.TextContent;

        // Успешный вход виден по трём признакам сразу: имя пользователя, ссылка
        // на панель управления и исчезнувшая кнопка входа.
        await Assert.That(text).Contains(TestData.ModeratorUserName);
        await Assert.That(text).Contains("Панель\u00a0управления");
        await Assert.That(text).DoesNotContain("Войти через JoinRPG");
    }

    [Test]
    [NotPorted(92)]
    public async Task ModerationDashboardIsRenderedForModerator()
    {
        site.SkipIfUnavailable();

        using var client = await site.CreateLoggedInClientAsync(TestData.ModeratorUserId);
        var body = await client.GetStringAsync("/edit/");

        await Assert.That(SiteResponse.ContainsDatabaseError(body)).IsFalse();
        await Assert.That(SiteResponse.LooksLikeHtmlPage(body)).IsTrue();
    }

    [Test]
    public async Task EditorOpensHiddenGame()
    {
        site.SkipIfUnavailable();

        // 915 скрыта редактором (show_flags = 1).
        using var client = await site.CreateLoggedInClientAsync(TestData.ModeratorUserId);
        var document = SiteResponse.Parse(await client.GetStringAsync("/game/915/"));

        await Assert.That(document.QuerySelector("h1")?.TextContent).IsEqualTo(TestData.HiddenGameName);
    }

    [Test]
    public async Task HiddenGameRedirectsUserWithoutPrivilegesToHomePage()
    {
        site.SkipIfUnavailable();

        using var client = await site.CreateLoggedInClientAsync(TestData.PlainUserId, followRedirects: false);
        using var response = await client.GetAsync("/game/915/");

        await Assert.That((int)response.StatusCode).IsEqualTo(302);
        await Assert.That(response.Headers.Location!.OriginalString).IsEqualTo("/");
    }

    /// <summary>
    /// Пояснение на месте игры — только посетителю. Редактору PHP отдаёт обрывок страницы: перенаправить
    /// в форму он уже не может, меню выведено. Порт перенаправляет.
    /// </summary>
    [Test]
    [Arguments(TestData.Games.Deleted, "Данная запись об игре удалена")]
    [Arguments(TestData.Games.AwaitingModeration, "Игра находится на модерации")]
    public async Task OnlyVisitorSeesWhyGameIsNotShown(int gameId, string explanation)
    {
        site.SkipIfUnavailable();

        using var visitor = await site.CreateLoggedInClientAsync(TestData.PlainUserId);
        using var editor = await site.CreateLoggedInClientAsync(TestData.ModeratorUserId, followRedirects: false);
        using var editorResponse = await editor.GetAsync($"/game/{gameId}/");

        var editorBody = await editorResponse.Content.ReadAsStringAsync();

        await Assert.That(await visitor.GetStringAsync($"/game/{gameId}/")).Contains(explanation);
        await Assert.That((int)editorResponse.StatusCode is 200 or 302).IsTrue();
        await Assert.That(SiteResponse.ContainsDatabaseError(editorBody)).IsFalse();
        await Assert.That(editorBody).DoesNotContain(explanation);
    }

    [Test]
    [NotPorted(93)]
    public async Task ModeratorSeesGameAwaitingModeration()
    {
        site.SkipIfUnavailable();

        // Игра с deleted_flag = -1 анонимному посетителю не видна нигде,
        // но модератор должен её найти — иначе модерировать нечего.
        using var client = await site.CreateLoggedInClientAsync(TestData.ModeratorUserId);
        var body = await client.GetStringAsync($"/game/{TestData.Games.AwaitingModeration}/");

        await Assert.That(SiteResponse.ContainsDatabaseError(body)).IsFalse();
        await Assert.That(body).Contains("Игра на модерации");
    }
}
