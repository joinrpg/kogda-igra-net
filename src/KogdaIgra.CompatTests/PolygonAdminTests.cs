namespace KogdaIgra.CompatTests;

/// <summary>
/// Контракт справочника полигонов <c>/edit/polygons/</c>.
/// Закрыт третьим отдельным правом — <c>EDIT_POLYGONS</c>
/// (<c>edit/polygons/index.php</c>).
/// <para>Тесты меняют БД, поэтому состояние восстанавливается до и после каждого.</para>
/// </summary>
[ClassDataSource<SiteFixture>(Shared = SharedType.PerTestSession)]
public class PolygonAdminTests(SiteFixture site)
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

    private const string PolygonsUrl = "/edit/polygons/";

    private async Task<long> PolygonCountAsync(string where)
        => await Database.CountAsync(site.ConnectionString, "ki_polygons", where);

    [Test]
    public async Task SectionIsClosedToAnonymousVisitor()
    {
        site.SkipIfUnavailable();

        using var client = site.CreateClient(followRedirects: false);
        using var response = await client.GetAsync(PolygonsUrl);

        await Assert.That((int)response.StatusCode).IsEqualTo(302);
        await Assert.That(response.Headers.Location!.OriginalString).IsEqualTo("/");
    }

    [Test]
    public async Task CalendarModeratorCannotEditPolygons()
    {
        site.SkipIfUnavailable();

        // Третье независимое право: EDIT_GAMES сюда не пускает.
        using var client = await site.CreateLoggedInClientAsync(
            TestData.ModeratorUserId, followRedirects: false);
        using var response = await client.GetAsync(PolygonsUrl);

        await Assert.That((int)response.StatusCode).IsEqualTo(302);
    }

    [Test]
    public async Task PolygonEditorSeesList()
    {
        site.SkipIfUnavailable();

        using var client = await site.CreateLoggedInClientAsync(TestData.PolygonEditorUserId);
        var body = await client.GetStringAsync(PolygonsUrl);
        var document = SiteResponse.Parse(body);

        await Assert.That(SiteResponse.ContainsDatabaseError(body)).IsFalse();
        await Assert.That(document.Title).IsEqualTo("КогдаИгра: Панель управления :: Полигоны");

        // Названия полигонов лежат в атрибутах value полей ввода — список целиком
        // состоит из форм редактирования, поэтому в тексте страницы их нет.
        await Assert.That(body).Contains($"value=\"{TestData.EmptyPolygonName}\"");
    }

    [Test]
    public async Task ListHidesPlaceholderPolygons()
    {
        site.SkipIfUnavailable();

        using var client = await site.CreateLoggedInClientAsync(TestData.PolygonEditorUserId);
        var body = await client.GetStringAsync(PolygonsUrl);

        // Запрос списка отбирает только meta_polygon = 0: полигоны-заглушки,
        // которыми помечают «место не указано», редактировать незачем.
        await Assert.That(body).DoesNotContain(TestData.MetaPolygonName);
    }

    [Test]
    public async Task DeleteButtonIsShownOnlyForPolygonWithoutGames()
    {
        site.SkipIfUnavailable();

        using var client = await site.CreateLoggedInClientAsync(TestData.PolygonEditorUserId);
        var body = await client.GetStringAsync(PolygonsUrl);

        // Форма удаления рисуется, только когда на полигоне нет игр (COUNT(kg.id) = 0).
        await Assert.That(body).Contains($"id=\"delete{TestData.EmptyPolygonId}\"");
        await Assert.That(body).DoesNotContain($"id=\"delete{TestData.PolygonWithGames}\"");
    }

    [Test]
    public async Task PolygonEditorCanAddPolygon()
    {
        site.SkipIfUnavailable();

        const string name = "Новый полигон из теста";

        using var client = await site.CreateLoggedInClientAsync(TestData.PolygonEditorUserId);
        using var response = await client.PostAsync(PolygonsUrl, new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                ["action"] = "save",
                ["id"] = "0",
                ["polygon_name"] = name,
                ["sub_region_id"] = "3",
            }));

        var body = await response.Content.ReadAsStringAsync();
        await Assert.That(body).Contains("Полигон добавлен");

        await Assert.That(await PolygonCountAsync($"polygon_name = '{name}'")).IsEqualTo(1);
    }

    [Test]
    public async Task PolygonEditorCanRenamePolygon()
    {
        site.SkipIfUnavailable();

        const string name = "Переименованный полигон";

        using var client = await site.CreateLoggedInClientAsync(TestData.PolygonEditorUserId);
        using var response = await client.PostAsync(PolygonsUrl, new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                ["action"] = "save",
                ["id"] = TestData.EmptyPolygonId.ToString(),
                ["polygon_name"] = name,
                ["sub_region_id"] = "3",
            }));

        await Assert.That(await PolygonCountAsync(
            $"polygon_id = {TestData.EmptyPolygonId} AND polygon_name = '{name}'")).IsEqualTo(1);
    }

    [Test]
    public async Task PolygonEditorCanDeleteEmptyPolygon()
    {
        site.SkipIfUnavailable();

        using var client = await site.CreateLoggedInClientAsync(TestData.PolygonEditorUserId);
        using var response = await client.PostAsync(PolygonsUrl, new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                ["action"] = "delete",
                ["id"] = TestData.EmptyPolygonId.ToString(),
            }));

        var body = await response.Content.ReadAsStringAsync();
        await Assert.That(body).Contains("Полигон удален");

        // Удаление здесь настоящее, а не мягкое: строка исчезает из таблицы,
        // в отличие от игр, у которых меняется только deleted_flag.
        await Assert.That(await PolygonCountAsync(
            $"polygon_id = {TestData.EmptyPolygonId}")).IsEqualTo(0);
    }

    /// <summary>Добавление, правка и удаление видны в журнале; удалённый полигон там остаётся.</summary>
    [Test]
    public async Task ChangesAreLogged()
    {
        site.SkipIfUnavailable();

        using var client = await site.CreateLoggedInClientAsync(TestData.PolygonEditorUserId);
        _ = await SaveAsync(client, 0, "Полигон для журнала", 1);
        _ = await SaveAsync(client, TestData.EmptyPolygonId, "Новое имя", 1);
        _ = await DeleteAsync(client, TestData.EmptyPolygonId);

        var added = await Database.ScalarAsync<long>(
            site.ConnectionString,
            "SELECT polygon_id FROM ki_polygons WHERE polygon_name = 'Полигон для журнала' AND sub_region_id = 1 AND meta_polygon = 0 AND deleted_flag = 0");
        await Assert.That(await LogCountAsync(added, 10)).IsEqualTo(1);
        await Assert.That(await LogCountAsync(TestData.EmptyPolygonId, 11)).IsEqualTo(1);
        await Assert.That(await LogCountAsync(TestData.EmptyPolygonId, 9)).IsEqualTo(1);
    }

    [Test]
    [Arguments(null)]
    [Arguments(TestData.ModeratorUserId)]
    public async Task PolygonsAreNotChangedWithoutPrivilege(int? userId)
    {
        site.SkipIfUnavailable();

        using var client = userId is { } id
            ? await site.CreateLoggedInClientAsync(id, followRedirects: false)
            : site.CreateClient(followRedirects: false);
        _ = await SaveAsync(client, 0, "Самозванец", 3);
        _ = await SaveAsync(client, TestData.EmptyPolygonId, "Самозванец", 3);
        _ = await DeleteAsync(client, TestData.EmptyPolygonId);

        await Assert.That(await PolygonCountAsync("polygon_name = 'Самозванец'")).IsEqualTo(0);
        await Assert.That(await PolygonCountAsync(
            $"polygon_id = {TestData.EmptyPolygonId} AND polygon_name = '{TestData.EmptyPolygonName}'")).IsEqualTo(1);
    }

    /// <summary>Списки отсортированы по названиям макрорегиона и субрегиона, а не по номерам.</summary>
    [Test]
    public async Task ListAndRegionsAreSortedByRegion()
    {
        site.SkipIfUnavailable();

        using var client = await site.CreateLoggedInClientAsync(TestData.PolygonEditorUserId);
        var document = SiteResponse.Parse(await client.GetStringAsync(PolygonsUrl));

        var regions = await Database.ScalarAsync<string>(site.ConnectionString, """
            SELECT string_agg(s.sub_region_name, '|' ORDER BY r.region_name, s.sub_region_name)
            FROM ki_sub_regions s JOIN ki_regions r ON r.region_id = s.region_id
            """);

        // Сравниваются названия, а не номера: «Франций» в справочнике две, и их взаимный порядок не определён.
        await Assert.That(string.Join("|", document.QuerySelectorAll("form#add option").Select(o => o.TextContent)))
            .IsEqualTo(regions);

        var polygons = await Database.ScalarAsync<string>(site.ConnectionString, """
            SELECT string_agg('edit' || p.polygon_id, ',' ORDER BY r.region_name, s.sub_region_name, p.polygon_name)
            FROM ki_polygons p
            JOIN ki_sub_regions s ON s.sub_region_id = p.sub_region_id
            JOIN ki_regions r ON r.region_id = s.region_id
            WHERE p.meta_polygon = 0
            """);
        await Assert.That(string.Join(",", document.QuerySelectorAll("form[id^='edit']").Select(f => f.Id))).IsEqualTo(polygons);
        await Assert.That(document.QuerySelector($"form#edit{TestData.PolygonWithGames} option[selected]")!.GetAttribute("value"))
            .IsEqualTo("3");
        await Assert.That(document.QuerySelector("form#add option[selected]")!.GetAttribute("value")).IsEqualTo("1");
    }

    [Test]
    [PhpOnly("полигон с играми не удаляется", "docs/divergences.md, «Доменные правила»")]
    public async Task PolygonWithGamesCanBeDeletedByDirectPost()
    {
        site.SkipIfUnavailable();

        using var client = await site.CreateLoggedInClientAsync(TestData.PolygonEditorUserId);
        _ = await DeleteAsync(client, TestData.PolygonWithGames);

        await Assert.That(await PolygonCountAsync($"polygon_id = {TestData.PolygonWithGames}")).IsEqualTo(0);
    }

    private async Task<long> LogCountAsync(long polygonId, int type)
        => await Database.CountAsync(
            site.ConnectionString, "ki_updates",
            $"polygon_id = {polygonId} AND ki_update_type_id = {type} AND user_id = {TestData.PolygonEditorUserId}");

    private static async Task<HttpResponseMessage> SaveAsync(HttpClient client, int id, string name, int regionId)
        => await client.PostAsync(PolygonsUrl, new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["action"] = "save",
            ["id"] = id.ToString(),
            ["polygon_name"] = name,
            ["sub_region_id"] = regionId.ToString(),
        }));

    private static async Task<HttpResponseMessage> DeleteAsync(HttpClient client, int id)
        => await client.PostAsync(PolygonsUrl, new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["action"] = "delete",
            ["id"] = id.ToString(),
        }));
}
