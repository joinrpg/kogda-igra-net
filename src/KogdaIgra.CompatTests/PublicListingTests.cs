namespace KogdaIgra.CompatTests;

/// <summary>
/// Небольшие публичные списки: <c>/noemail/</c> и <c>/data/mg/</c>.
/// Обе страницы открыты всем и в меню не значатся — на них выходят по прямым ссылкам.
/// </summary>
[ClassDataSource<SiteFixture>(Shared = SharedType.PerTestSession)]
public class PublicListingTests(SiteFixture site)
{
    private async Task<string> GetAsync(string url)
    {
        using var client = site.CreateClient();
        var body = await client.GetStringAsync(url);
        await Assert.That(SiteResponse.ContainsDatabaseError(body)).IsFalse();
        return body;
    }

    [Test]
    public async Task GamesWithoutEmailPageIsPublic()
    {
        site.SkipIfUnavailable();

        var document = SiteResponse.Parse(await GetAsync("/noemail/"));

        // Тот же список, что в очереди модерации /edit/problems/noemail/, но без
        // проверки прав — и с тем же заголовком.
        await Assert.That(document.Title).IsEqualTo("КогдаИгра: Проблемные игры :: Нет e-mail");
        await Assert.That(document.Body!.TextContent).Contains(TestData.WithoutEmailGameName);
    }

    [Test]
    [NotPorted(92)]
    public async Task GamesWithoutEmailPageMatchesModerationQueue()
    {
        site.SkipIfUnavailable();

        var publicText = SiteResponse.Parse(await GetAsync("/noemail/")).Body!.TextContent;

        using var moderator = await site.CreateLoggedInClientAsync(TestData.ModeratorUserId);
        var queueText = SiteResponse.Parse(
            await moderator.GetStringAsync("/edit/problems/noemail/")).Body!.TextContent;

        // Обе страницы зовут get_noemail_games() без аргументов, так что состав совпадает.
        foreach (var name in new[] { TestData.WithoutEmailGameName, TestData.FutureWithoutEmailGameName })
        {
            await Assert.That(publicText).Contains(name);
            await Assert.That(queueText).Contains(name);
        }
    }

    [Test]
    public async Task MasterGroupListIsPublicAndLinksToSearch()
    {
        site.SkipIfUnavailable();

        var body = await GetAsync("/data/mg/");
        var document = SiteResponse.Parse(body);

        await Assert.That(document.Title).IsEqualTo("КогдаИгра: Список МГ");

        // Каждая мастерская группа — ссылка на поиск по её названию.
        var link = document.QuerySelectorAll("li a").Single(a => a.TextContent == "МГ Тестовая");
        var href = link.GetAttribute("href")!;
        await Assert.That(href).StartsWith("/find/");

        // На PHP ссылка с пробелом не находит ничего, см. MasterGroupLinkWithSpaceFindsNothing.
        if (CurrentTarget.Value == CompatTarget.DotNet)
        {
            var found = SiteResponse.Parse(await GetAsync(href)).Body!.TextContent;
            await Assert.That(found).Contains(TestData.ActiveGameName);
        }
    }

    [Test]
    [PhpOnly("ссылка находит игры группы", "docs/divergences.md, «Поломки PHP: порт работает, а не падает»")]
    public async Task MasterGroupLinkWithSpaceFindsNothing()
    {
        site.SkipIfUnavailable();

        // urlencode() превращает пробел в «+», а в пути адреса плюс — обычный символ, и поиск ищет «МГ+Тестовая».
        var body = await GetAsync("/data/mg/");
        var href = $"/find/{Uri.EscapeDataString("МГ Тестовая").Replace("%20", "+")}";
        await Assert.That(body).Contains(href);

        var found = SiteResponse.Parse(await GetAsync(href)).Body!.TextContent;
        await Assert.That(found).DoesNotContain(TestData.ActiveGameName);
    }

    [Test]
    public async Task MasterGroupListSkipsDeletedGames()
    {
        site.SkipIfUnavailable();

        var text = SiteResponse.Parse(await GetAsync("/data/mg/")).Body!.TextContent;

        // Запрос отбирает DISTINCT mg по неудалённым играм. У удалённой игры
        // мастерская группа пуста, так что проверяем по живым: петербургская есть.
        await Assert.That(text).Contains("МГ Невская");
    }
}
