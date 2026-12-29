namespace KogdaIgra.CompatTests;

/// <summary>
/// Привязка текстового автора рецензий и фото к учётке: <c>/edit/problems/update-author/</c>
/// (<c>update_author_to_user</c>).
/// </summary>
[ClassDataSource<SiteFixture>(Shared = SharedType.PerTestSession)]
public class AuthorLinkingTests(SiteFixture site)
{
    [Before(HookType.Test)]
    [After(HookType.Test)]
    public async Task ResetDatabase()
    {
        if (site.StartupFailure is null)
        {
            await site.ResetDatabaseAsync();
        }
    }

    [Test]
    public async Task UpdateAuthorWithoutParameterRedirectsToHomePage()
    {
        site.SkipIfUnavailable();

        using var client = await site.CreateLoggedInClientAsync(
            TestData.ModeratorUserId, followRedirects: false);
        using var response = await client.GetAsync("/edit/problems/update-author/");

        // Без параметра author страница не имеет смысла — return_to_main().
        await Assert.That((int)response.StatusCode).IsEqualTo(302);
        await Assert.That(response.Headers.Location!.OriginalString).IsEqualTo("/");
    }

    [Test]
    public async Task UpdateAuthorShowsFormForGivenAuthor()
    {
        site.SkipIfUnavailable();

        using var client = await site.CreateLoggedInClientAsync(TestData.ModeratorUserId);
        var body = await client.GetStringAsync("/edit/problems/update-author/?author=Некто");
        var document = SiteResponse.Parse(body);

        await Assert.That(document.Title).IsEqualTo("Исправление автора");
        await Assert.That(document.Body!.TextContent).Contains("Рецензии :: Исправление автора");

        // Имя автора подставляется в скрытое поле формы.
        await Assert.That(body).Contains("name=\"author\" value=\"Некто\"");
    }

    /// <summary>Форма отправляется так, как это сделал бы браузер: в PHP она GET, в порте — POST.</summary>
    [Test]
    public async Task ReviewsAndPhotosOfAuthorAreLinkedToUser()
    {
        site.SkipIfUnavailable();

        await Database.ExecuteAsync(
            site.ConnectionString, "UPDATE ki_review SET author_id = NULL; UPDATE ki_photo SET photo_author = 'Автор Видимого' WHERE photo_id = 9602");

        using var client = await site.CreateLoggedInClientAsync(TestData.ModeratorUserId);
        const string address = "/edit/problems/update-author/?author=Автор%20Видимого";
        var form = (AngleSharp.Html.Dom.IHtmlFormElement)SiteResponse.Parse(await client.GetStringAsync(address))
            .QuerySelector("form#update_author")!;
        var fields = new Dictionary<string, string> { ["author"] = "Автор Видимого", ["username"] = TestData.PlainUserName };
        var body = form.GetAttribute("method") == "get"
            ? await client.GetStringAsync($"{address}&username={TestData.PlainUserName}")
            : await (await client.PostAsync(form.GetAttribute("action"), new FormUrlEncodedContent(fields))).Content.ReadAsStringAsync();

        await Assert.That(body).Contains("Операция завершена.");
        await Assert.That(await Database.CountAsync(
            site.ConnectionString, "ki_review", $"review_id = 9501 AND author_id = {TestData.PlainUserId} AND author_name IS NULL")).IsEqualTo(1);
        await Assert.That(await Database.CountAsync(
            site.ConnectionString, "ki_photo", $"photo_id = 9602 AND author_id = {TestData.PlainUserId} AND photo_author IS NULL")).IsEqualTo(1);
        await Assert.That(await Database.CountAsync(
            site.ConnectionString, "ki_updates",
            $"ki_update_type_id = 18 AND updated_user_id = {TestData.PlainUserId} AND msg LIKE '%Автор Видимого%'")).IsEqualTo(1);
    }

    /// <summary>Ни GET, как в PHP, ни POST, как в порте, без права на правку игр ничего не меняют.</summary>
    [Test]
    [Arguments(null)]
    [Arguments(TestData.PlainUserId)]
    public async Task AuthorIsNotLinkedWithoutPrivilege(int? userId)
    {
        site.SkipIfUnavailable();

        using var client = userId is { } id
            ? await site.CreateLoggedInClientAsync(id, followRedirects: false)
            : site.CreateClient(followRedirects: false);
        const string query = $"?author=Фотограф%20Тестовый&username={TestData.PlainUserName}";
        using var get = await client.GetAsync($"/edit/problems/update-author/{query}");
        using var post = await client.PostAsync("/edit/problems/update-author/", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["author"] = "Фотограф Тестовый",
            ["username"] = TestData.PlainUserName,
        }));

        await Assert.That(get.Headers.Location!.OriginalString).IsEqualTo("/");
        await Assert.That(post.Headers.Location!.OriginalString).IsEqualTo("/");
        await Assert.That(await Database.CountAsync(
            site.ConnectionString, "ki_photo", "photo_id = 9601 AND photo_author = 'Фотограф Тестовый' AND author_id IS NULL")).IsEqualTo(1);
    }

    /// <summary>Имя с пробелом на конце тоже находится: это ключ поиска, а не ввод.</summary>
    [Test]
    public async Task AuthorWithTrailingSpaceIsLinked()
    {
        site.SkipIfUnavailable();

        await Database.ExecuteAsync(site.ConnectionString, "UPDATE ki_photo SET photo_author = 'Иванов ' WHERE photo_id = 9601");
        using var client = await site.CreateLoggedInClientAsync(TestData.ModeratorUserId);
        using var response = CurrentTarget.Value == CompatTarget.Php
            ? await client.GetAsync($"/edit/problems/update-author/?author=Иванов%20&username={TestData.PlainUserName}")
            : await client.PostAsync("/edit/problems/update-author/", new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["author"] = "Иванов ",
                ["username"] = TestData.PlainUserName,
            }));

        await Assert.That(await Database.CountAsync(
            site.ConnectionString, "ki_photo", $"photo_id = 9601 AND author_id = {TestData.PlainUserId}")).IsEqualTo(1);
    }
}
