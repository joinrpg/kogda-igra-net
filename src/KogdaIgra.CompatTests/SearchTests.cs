namespace KogdaIgra.CompatTests;

/// <summary>
/// Контракт поиска. Запрос ищется подстрокой (<c>ILIKE '%term%'</c>) сразу по нескольким
/// полям игры — <c>name</c>, <c>mg</c>, <c>email</c>, <c>uri</c>, <c>lj_comm</c>,
/// <c>fb_comm</c> и названию полигона (<c>appcode/logic/search.php</c>).
/// Ни года, ни региона поиск не учитывает.
/// </summary>
[ClassDataSource<SiteFixture>(Shared = SharedType.PerTestSession)]
public class SearchTests(SiteFixture site)
{
    /// <summary>Адрес поиска, как его строит <c>search.php</c>: без косой черты на конце.</summary>
    private static string FindUrl(string term) => $"/find/{Uri.EscapeDataString(term)}";

    private async Task<string> SearchTextAsync(string term)
    {
        using var client = site.CreateClient();
        var body = await client.GetStringAsync(FindUrl(term));
        await Assert.That(SiteResponse.ContainsDatabaseError(body)).IsFalse();
        return SiteResponse.Parse(body).Body!.TextContent;
    }

    [Test]
    public async Task TitleIsSearchWithoutYear()
    {
        site.SkipIfUnavailable();

        using var client = site.CreateClient();
        var document = SiteResponse.Parse(await client.GetStringAsync(FindUrl("дракон")));

        // На странице поиска calendar_mode выключен, поэтому ни региона, ни года в заголовке.
        await Assert.That(document.Title).IsEqualTo("КогдаИгра: Поиск");
    }

    [Test]
    public async Task FindsGameByName()
    {
        site.SkipIfUnavailable();

        await Assert.That(await SearchTextAsync("дракон")).Contains(TestData.ActiveGameName);
    }

    [Test]
    public async Task FindsGameByMasterGroup()
    {
        site.SkipIfUnavailable();

        // «МГ Невская» — поле mg игры 905, в названии этой строки нет.
        await Assert.That(await SearchTextAsync("Невская")).Contains(TestData.SaintPetersburgGameName);
    }

    [Test]
    public async Task FindsGameByPolygonName()
    {
        site.SkipIfUnavailable();

        await Assert.That(await SearchTextAsync("Петербургом")).Contains(TestData.SaintPetersburgGameName);
    }

    [Test]
    public async Task DoesNotSearchInComment()
    {
        site.SkipIfUnavailable();

        // Зафиксировано как есть: comment в список полей поиска не входит,
        // хотя интуитивно кажется, что должен.
        await Assert.That(await SearchTextAsync(TestData.CommentOnlyPhrase))
            .DoesNotContain(TestData.ActiveGameName);
    }

    [Test]
    public async Task IgnoresDeletedAndUnmoderatedGames()
    {
        site.SkipIfUnavailable();

        // Слово «тестовая» есть в названиях всех трёх игр, но выдаются только живые.
        var text = await SearchTextAsync("тестовая");

        await Assert.That(text).DoesNotContain("Удалённая тестовая игра");
        await Assert.That(text).DoesNotContain("Игра на модерации");
    }

    [Test]
    public async Task ShowsOnlyPrimaryDateRow()
    {
        site.SkipIfUnavailable();

        using var client = site.CreateClient();
        var document = SiteResponse.Parse(await client.GetStringAsync(FindUrl("дракон")));

        // В отличие от главной, поиск добавляет kgd."order" = 0, поэтому перенесённая
        // дата отдельной строкой не показывается — строка ровно одна.
        var rows = document.QuerySelectorAll("#calendar tr")
            .Where(tr => tr.TextContent.Contains(TestData.ActiveGameName))
            .ToArray();

        await Assert.That(rows.Length).IsEqualTo(1);
    }

    [Test]
    public async Task IgnoresRegionAndYear()
    {
        site.SkipIfUnavailable();

        // Поиск не фильтрует ни по региону, ни по году: игры из обоих регионов рядом.
        var text = await SearchTextAsync("тестовая");

        await Assert.That(text).Contains(TestData.ActiveGameName);
        await Assert.That(text).Contains(TestData.SaintPetersburgGameName);
    }

    [Test]
    public async Task NothingFoundRendersEmptyCalendarWithoutMessage()
    {
        site.SkipIfUnavailable();

        using var client = site.CreateClient();
        var body = await client.GetStringAsync(FindUrl("заведомо-ничего-не-найдётся"));
        var document = SiteResponse.Parse(body);

        // Отдельного сообщения «ничего не найдено» нет — остаётся пустая таблица
        // с одной строкой заголовков.
        var calendar = document.GetElementById("calendar");
        await Assert.That(calendar).IsNotNull();
        await Assert.That(calendar!.QuerySelectorAll("tr").Length).IsEqualTo(1);
    }

    [Test]
    [Arguments("/find/дракон", "дракон")]
    [Arguments("/find/дракон/", "дракон")]
    [Arguments("/search/?search=дракон", "дракон")]
    [Arguments("/search/?search=%00дракон%00", "дракон")]
    // Плюс в адресе — это плюс, а не пробел; кавычки и скобки не ломают разметку.
    [Arguments("/find/a+b%20%22%3Cb%3E%26", "a+b \"<b>&")]
    public async Task SearchFieldKeepsTerm(string url, string expected)
    {
        site.SkipIfUnavailable();

        using var client = site.CreateClient();
        var document = SiteResponse.Parse(await client.GetStringAsync(url));

        await Assert.That(document.QuerySelector("#search_form input[type=search]")!.GetAttribute("value")).IsEqualTo(expected);
    }

    [Test]
    public async Task EmptyTermListsAllGamesButShortAddressIsNotFound()
    {
        site.SkipIfUnavailable();

        using var client = site.CreateClient();
        var body = await client.GetStringAsync("/search/");
        await Assert.That(body).Contains(TestData.ActiveGameName);
        await Assert.That(body).Contains(TestData.SaintPetersburgGameName);
        await Assert.That(body).DoesNotContain(TestData.HiddenGameName);

        using var empty = await client.GetAsync("/find/");
        await Assert.That((int)empty.StatusCode).IsEqualTo(404);
    }

    [Test]
    public async Task SearchFormRedirectsToFind()
    {
        site.SkipIfUnavailable();

        // Форма в шапке отправляет POST.
        using var client = site.CreateClient(followRedirects: false);
        using var form = new FormUrlEncodedContent([new("search", " а/б & в+г ")]);
        using var response = await client.PostAsync("/search.php", form);

        await Assert.That((int)response.StatusCode).IsEqualTo(302);
        await Assert.That(response.Headers.Location!.OriginalString)
            .IsEqualTo($"/find/{Uri.EscapeDataString("а/б & в+г")}");
    }

    [Test]
    public async Task LegacySearchUrlRedirectsToFind()
    {
        site.SkipIfUnavailable();

        using var client = site.CreateClient(followRedirects: false);
        using var response = await client.GetAsync("/search.php?search=дракон");

        // Именно 302: header("Location: ...") без явного статуса.
        await Assert.That((int)response.StatusCode).IsEqualTo(302);
        await Assert.That(response.Headers.Location!.OriginalString)
            .IsEqualTo($"/find/{Uri.EscapeDataString("дракон")}");
    }
}
