namespace KogdaIgra.CompatTests;

/// <summary>
/// Контракт формы <c>/edit/photo/</c> (<c>appcode/logic/photo.php</c>): добавление и правка фото с записью в журнал
/// и пересчётом <c>ki_games.photo_count</c>. Удаление в PHP не работает, см. docs/divergences.md.
/// </summary>
[ClassDataSource<SiteFixture>(Shared = SharedType.PerTestSession)]
public class PhotoEditingTests(SiteFixture site)
{
    private const int PhotoWithUserAuthorId = 9603;

    [Before(HookType.Test)]
    [After(HookType.Test)]
    public async Task ResetDatabase()
    {
        if (site.StartupFailure is null)
        {
            await site.ResetDatabaseAsync();
        }
    }

    private static Task<HttpResponseMessage> SaveAsync(HttpClient client, int photoId, string author, string uri, string username = "")
        => client.PostAsync("/edit/photo/", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["action"] = "save",
            ["id"] = photoId.ToString(),
            ["game_id"] = TestData.Games.WithReviews.ToString(),
            ["photo_uri"] = uri,
            ["photo_author"] = author,
            ["author_lj"] = username,
            ["photo_comment"] = "Комментарий",
            ["photo_good_flag"] = "1",
        }));

    [Test]
    [Arguments("/edit/game/913/photo/")]
    [Arguments("/edit/photo/?game_id=913")]
    public async Task PhotoModeratorSeesFormForNewPhoto(string url)
    {
        site.SkipIfUnavailable();

        using var client = await site.CreateLoggedInClientAsync(TestData.PhotoModeratorUserId);
        var body = await client.GetStringAsync(url);
        var document = SiteResponse.Parse(body);

        await Assert.That(document.Title).IsEqualTo($"Фотоотчет к игре «{TestData.WithReviewsGameName}»");

        // Дальше PHP обрывается на поле автора: у нового фото его ещё нет (joinrpg/kogda-igra#81).
        if (CurrentTarget.Value == CompatTarget.Php)
        {
            return;
        }

        await Assert.That(document.QuerySelector("input[name='author_lj']")).IsNotNull();
        await Assert.That(document.QuerySelector("select[name='photo_good_flag']")).IsNotNull();
        await Assert.That(document.QuerySelector("input[name='game_id']")!.GetAttribute("value")).IsEqualTo("913");
    }

    [Test]
    public async Task FormIsFilledWithExistingPhoto()
    {
        site.SkipIfUnavailable();

        using var client = await site.CreateLoggedInClientAsync(TestData.PhotoModeratorUserId);
        var document = SiteResponse.Parse(await client.GetStringAsync($"/edit/photo/?id={PhotoWithUserAuthorId}"));

        await Assert.That(GetValue("photo_uri")).IsEqualTo("https://example.com/фото-от-юзера");
        await Assert.That(GetValue("author_lj")).IsEqualTo(TestData.ModeratorUserName);
        await Assert.That(GetValue("photo_author")).IsEqualTo("");
        await Assert.That(GetValue("game_id")).IsEqualTo("913");
        await Assert.That(document.QuerySelector("form#delete input[value='Удалить']")).IsNotNull();

        string? GetValue(string name) => document.QuerySelector($"form#edit input[name='{name}']")!.GetAttribute("value");
    }

    [Test]
    public async Task FormWithoutGameRedirectsToHomePage()
    {
        site.SkipIfUnavailable();

        using var client = await site.CreateLoggedInClientAsync(TestData.PhotoModeratorUserId, followRedirects: false);
        using var response = await client.GetAsync("/edit/photo/");

        await Assert.That((int)response.StatusCode).IsEqualTo(302);
        await Assert.That(response.Headers.Location!.OriginalString).IsEqualTo("/");
    }

    [Test]
    public async Task AddedPhotoIsStoredCountedAndLogged()
    {
        site.SkipIfUnavailable();

        const string uri = "https://example.com/новое-фото";
        using var client = await site.CreateLoggedInClientAsync(TestData.PhotoModeratorUserId, followRedirects: false);
        using var response = await SaveAsync(client, 0, "Новый фотограф", uri);

        var id = await Database.ScalarAsync<long>(
            site.ConnectionString,
            $"SELECT photo_id FROM ki_photo WHERE photo_uri = '{uri}' AND photo_author = 'Новый фотограф' AND author_id IS NULL "
                + "AND photo_comment = 'Комментарий' AND photo_good_flag = 1 AND game_id = 913");
        await Assert.That(response.Headers.Location!.OriginalString).IsEqualTo($"/edit/photo/?id={id}");
        await Assert.That(await PhotoCountAsync()).IsEqualTo(4);
        await Assert.That(await Database.CountAsync(
            site.ConnectionString, "ki_updates",
            $"photo_id = {id} AND game_id = 913 AND ki_update_type_id = 15 AND user_id = {TestData.PhotoModeratorUserId} "
                + $"AND msg = 'Новый фотограф/{uri}'")).IsEqualTo(1);
    }

    [Test]
    public async Task ChangedPhotoIsLinkedToExistingUser()
    {
        site.SkipIfUnavailable();

        const string uri = "https://example.com/исправлено";
        using var client = await site.CreateLoggedInClientAsync(TestData.PhotoModeratorUserId, followRedirects: false);
        using var response = await SaveAsync(client, PhotoWithUserAuthorId, "", uri, TestData.PlainUserName);

        await Assert.That(response.Headers.Location!.OriginalString).IsEqualTo($"/edit/photo/?id={PhotoWithUserAuthorId}");
        await Assert.That(await Database.CountAsync(
            site.ConnectionString, "ki_photo",
            $"photo_id = {PhotoWithUserAuthorId} AND author_id = {TestData.PlainUserId} AND photo_author IS NULL AND photo_uri = '{uri}'"))
            .IsEqualTo(1);
        await Assert.That(await Database.CountAsync(
            site.ConnectionString, "ki_updates",
            $"photo_id = {PhotoWithUserAuthorId} AND ki_update_type_id = 16 AND msg = '{TestData.PlainUserName}/{uri}'")).IsEqualTo(1);
    }

    /// <summary>Доверенный фотограф всегда сам автор своего фото, что бы ни пришло в форме.</summary>
    [Test]
    public async Task TrustedPhotographerAddsOnlyOwnPhotos()
    {
        site.SkipIfUnavailable();

        await GrantPhotoSelfAsync();
        using var client = await site.CreateLoggedInClientAsync(TestData.PlainUserId, followRedirects: false);
        using var response = await SaveAsync(client, 0, "Чужое имя", "https://example.com/моё");

        await Assert.That(await Database.CountAsync(
            site.ConnectionString, "ki_photo",
            $"photo_uri = 'https://example.com/моё' AND author_id = {TestData.PlainUserId} AND photo_author IS NULL")).IsEqualTo(1);
    }

    [Test]
    public async Task TrustedPhotographerCannotOpenSomeoneElsesPhoto()
    {
        site.SkipIfUnavailable();

        await GrantPhotoSelfAsync();
        using var client = await site.CreateLoggedInClientAsync(TestData.PlainUserId, followRedirects: false);
        using var response = await client.GetAsync($"/edit/photo/?id={PhotoWithUserAuthorId}");

        await Assert.That((int)response.StatusCode).IsEqualTo(302);
        await Assert.That(response.Headers.Location!.OriginalString).IsEqualTo("/");
    }

    [Test]
    [PhpOnly("права на фото проверяются и при сохранении", "docs/divergences.md, «Безопасность»")]
    public async Task TrustedPhotographerCanOverwriteSomeoneElsesPhoto()
    {
        site.SkipIfUnavailable();

        await GrantPhotoSelfAsync();
        using var client = await site.CreateLoggedInClientAsync(TestData.PlainUserId, followRedirects: false);
        using var response = await SaveAsync(client, PhotoWithUserAuthorId, "", "https://example.com/захват");

        await Assert.That(await Database.CountAsync(
            site.ConnectionString, "ki_photo", "photo_uri = 'https://example.com/захват'")).IsEqualTo(1);
    }

    /// <summary>Сохранить чужое фото порт не даёт, в отличие от PHP; удалить не выходит нигде.</summary>
    [Test]
    [Arguments("delete")]
    [Arguments("save")]
    public async Task TrustedPhotographerCannotChangeSomeoneElsesPhoto(string action)
    {
        site.SkipIfUnavailable();
        Skip.When(action == "save" && CurrentTarget.Value == CompatTarget.Php,
            "PHP это разрешает: TrustedPhotographerCanOverwriteSomeoneElsesPhoto");

        await GrantPhotoSelfAsync();
        using var client = await site.CreateLoggedInClientAsync(TestData.PlainUserId, followRedirects: false);
        using var response = await client.PostAsync("/edit/photo/", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["action"] = action,
            ["id"] = PhotoWithUserAuthorId.ToString(),
            ["photo_uri"] = "https://example.com/захват",
        }));

        await Assert.That((int)response.StatusCode).IsEqualTo(302);
        await Assert.That(await Database.CountAsync(
            site.ConnectionString, "ki_photo",
            $"photo_id = {PhotoWithUserAuthorId} AND photo_uri = 'https://example.com/фото-от-юзера' AND author_id = {TestData.ModeratorUserId}"))
            .IsEqualTo(1);
    }

    [Test]
    public async Task GuestCannotSavePhoto()
    {
        site.SkipIfUnavailable();

        using var client = site.CreateClient(followRedirects: false);
        using var response = await SaveAsync(client, 0, "Гость", "https://example.com/нет");

        await Assert.That(response.Headers.Location!.OriginalString).IsEqualTo("/");
        await Assert.That(await Database.CountAsync(site.ConnectionString, "ki_photo", "game_id = 913")).IsEqualTo(3);
    }

    [Test]
    public async Task VisitorWithoutPrivilegeCannotSavePhoto()
    {
        site.SkipIfUnavailable();

        using var client = await site.CreateLoggedInClientAsync(TestData.ModeratorUserId, followRedirects: false);
        using var response = await SaveAsync(client, 0, "Самозванец", "https://example.com/нет");

        await Assert.That((int)response.StatusCode).IsEqualTo(302);
        await Assert.That(response.Headers.Location!.OriginalString).IsEqualTo("/");
        await Assert.That(await PhotoCountAsync()).IsEqualTo(3);
        await Assert.That(await Database.CountAsync(site.ConnectionString, "ki_photo", "game_id = 913")).IsEqualTo(3);
    }

    /// <summary>Кнопки на странице игры: «Изменить» у каждого фото, «Исправить» — у авторов без учётки.</summary>
    [Test]
    [Arguments(TestData.PhotoModeratorUserId, 1, 3, 2)]
    [Arguments(TestData.ModeratorUserId, 0, 0, 0)]
    public async Task GamePageShowsPhotoLinksOnlyToPhotoModerator(int userId, int addLinks, int editLinks, int authorLinks)
    {
        site.SkipIfUnavailable();

        using var client = await site.CreateLoggedInClientAsync(userId);
        var document = SiteResponse.Parse(await client.GetStringAsync("/game/913/"));

        await Assert.That(document.QuerySelectorAll("a, form").Count(e =>
            $"{e.GetAttribute("href")}{e.GetAttribute("action")}" == "/edit/game/913/photo/")).IsEqualTo(addLinks);
        await Assert.That(document.QuerySelectorAll("a[href^='/edit/photo/?id=']").Length).IsEqualTo(editLinks);
        await Assert.That(document.QuerySelectorAll("a[href^='/edit/problems/update-author/?author=']").Length).IsEqualTo(authorLinks);
    }

    private async Task<long> PhotoCountAsync()
        => await Database.ScalarAsync<long>(site.ConnectionString, "SELECT photo_count FROM ki_games WHERE id = 913");

    /// <summary>Право <c>PHOTO_SELF</c> (7) — «Доверенный фотограф»; в засеве его нет ни у кого.</summary>
    private Task GrantPhotoSelfAsync()
        => Database.ExecuteAsync(site.ConnectionString, $"INSERT INTO user_privs (uid, pid) VALUES ({TestData.PlainUserId}, 7)");
}
