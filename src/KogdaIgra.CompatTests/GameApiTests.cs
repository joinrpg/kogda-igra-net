using System.Text.Json;

namespace KogdaIgra.CompatTests;

/// <summary>
/// Контракт JSON API <c>/api/game/*</c>. Его дёргают внешние потребители
/// (в первую очередь allrpg.info и joinrpg), поэтому набор полей и их имена —
/// самая жёсткая часть контракта: порт обязан отдавать ровно то же.
/// Список полей задан белым списком в <c>appcode/api.php</c>
/// (<c>strip_game_object_before_json</c>).
/// </summary>
[ClassDataSource<SiteFixture>(Shared = SharedType.PerTestSession)]
public class GameApiTests(SiteFixture site)
{
    private async Task<JsonElement> GetJsonAsync(string url)
    {
        using var client = site.CreateClient();
        using var response = await client.GetAsync(url);
        var body = await response.Content.ReadAsStringAsync();

        await Assert.That(SiteResponse.ContainsDatabaseError(body)).IsFalse();

        return JsonDocument.Parse(body).RootElement.Clone();
    }

    [Test]
    public async Task GetByIdReturnsWhitelistedFields()
    {
        site.SkipIfUnavailable();

        var game = await GetJsonAsync($"/api/game/get-by-id.php?id={TestData.Games.Active}");

        await Assert.That(game.GetProperty("id").GetInt32()).IsEqualTo(TestData.Games.Active);
        await Assert.That(game.GetProperty("name").GetString()).IsEqualTo(TestData.ActiveGameName);
        await Assert.That(game.GetProperty("game_type_name").GetString()).IsEqualTo("Полевая");
        await Assert.That(game.GetProperty("status_name").GetString()).IsEqualTo("OK");
        await Assert.That(game.GetProperty("polygon_name").GetString()).IsEqualTo("Тестовый полигон");
    }

    [Test]
    public async Task GetByIdHidesNonWhitelistedFields()
    {
        site.SkipIfUnavailable();

        var game = await GetJsonAsync($"/api/game/get-by-id.php?id={TestData.Games.Active}");

        // Белый список в api.php не содержит внутренних счётчиков и флагов —
        // наружу они попадать не должны.
        foreach (var hidden in new[] { "vk_likes", "review_count", "photo_count", "show_flags", "hide_email" })
        {
            await Assert.That(game.TryGetProperty(hidden, out _)).IsFalse();
        }
    }

    [Test]
    public async Task GetByIdOmitsEmailWhenHidden()
    {
        site.SkipIfUnavailable();

        var hidden = await GetJsonAsync($"/api/game/get-by-id.php?id={TestData.Games.WithHiddenEmail}");
        var visible = await GetJsonAsync($"/api/game/get-by-id.php?id={TestData.Games.Active}");

        // hide_email = 1 — поле email вырезается целиком (unset), а не пустеет.
        await Assert.That(hidden.TryGetProperty("email", out _)).IsFalse();
        await Assert.That(visible.GetProperty("email").GetString()).IsEqualTo("dragon@example.com");
    }

    [Test]
    public async Task GetByIdReturnsEmptyObjectForGameAwaitingModeration()
    {
        site.SkipIfUnavailable();

        // get-by-id.php отдаёт "{}" при deleted_flag = -1.
        var game = await GetJsonAsync($"/api/game/get-by-id.php?id={TestData.Games.AwaitingModeration}");

        await Assert.That(game.EnumerateObject().Any()).IsFalse();
    }

    [Test]
    public async Task DeletedGameIsStillReturnedByApi()
    {
        site.SkipIfUnavailable();

        // Зафиксировано как есть: API отсекает только deleted_flag = -1, а удалённую
        // игру (deleted_flag = 1) отдаёт вместе с самим флагом — потребители
        // ориентируются на него. На сайте такая игра при этом не показывается.
        var game = await GetJsonAsync($"/api/game/get-by-id.php?id={TestData.Games.Deleted}");

        await Assert.That(game.GetProperty("id").GetInt32()).IsEqualTo(TestData.Games.Deleted);
        await Assert.That(game.GetProperty("deleted_flag").GetInt32()).IsEqualTo(1);
    }

    [Test]
    public async Task UnknownGameReturnsEmptyObject()
    {
        site.SkipIfUnavailable();

        var game = await GetJsonAsync("/api/game/get-by-id.php?id=987654");

        await Assert.That(game.EnumerateObject().Any()).IsFalse();
    }

    [Test]
    public async Task FieldsKeepNamesTypesAndOrder()
    {
        site.SkipIfUnavailable();

        var game = await GetJsonAsync($"/api/game/{TestData.Games.Active}");

        // Время правки зависит от момента засева, остальное — ответ целиком.
        var fields = game.EnumerateObject().Where(p => p.Name != "update_date")
            .Select(p => $"{p.Name}={(p.Value.ValueKind == JsonValueKind.String ? $"\"{p.Value.GetString()}\"" : p.Value.GetRawText())}");

        await Assert.That(string.Join("\n", fields)).IsEqualTo(string.Join(
            "\n",
            $"id={TestData.Games.Active}",
            $"name=\"{TestData.ActiveGameName}\"",
            "uri=\"https://example.com/dragon\"",
            "type=1",
            "polygon=900",
            "mg=\"МГ Тестовая\"",
            "email=\"dragon@example.com\"",
            "status=0",
            $"comment=\"{TestData.CommentOnlyPhrase}\"",
            "sub_region_id=3",
            "deleted_flag=0",
            "players_count=120",
            $"allrpg_info_id={TestData.KnownAllrpgId}",
            "vk_club=null",
            "lj_comm=null",
            "fb_comm=null",
            "telegram_channel=null",
            "telegram_contact=null",
            "polygon_name=\"Тестовый полигон\"",
            "game_type_name=\"Полевая\"",
            "sub_region_disp_name=\"Мск\"",
            "sub_region_name=\"Москва\"",
            "status_name=\"OK\"",
            $"begin=\"{TestData.CurrentYear}-07-15\"",
            "time=3"));
        await Assert.That(game.EnumerateObject().Last().Name).IsEqualTo("update_date");
    }

    [Test]
    public async Task HiddenGameOnlyReportsDeniedAccess()
    {
        site.SkipIfUnavailable();

        // 915 скрыта редактором (show_flags = 1).
        var game = await GetJsonAsync("/api/game/915");

        await Assert.That(game.GetRawText()).IsEqualTo("{\"id\":915,\"access-denied\":1}");
    }

    [Test]
    [Arguments("/api/game/get-by-id.php")]
    [Arguments("/api/game/get-by-id.php?id=abc")]
    [Arguments("/api/game/0")]
    [Arguments("/api/game/99999999999")]
    public async Task BrokenIdReturnsEmptyObject(string url)
    {
        site.SkipIfUnavailable();

        await Assert.That((await GetJsonAsync(url)).GetRawText()).IsEqualTo("{}");
    }

    [Test]
    [PhpOnly("слитая запись отдаёт redirect_id", "docs/divergences.md, «JSON API»")]
    public async Task MergedGameIsNotFound()
    {
        site.SkipIfUnavailable();

        try
        {
            await Database.InsertMergedGameAsync(site.ConnectionString, 990, TestData.Games.Active);

            // Дат у слитой записи нет, а выборка присоединяет их через INNER JOIN — до redirect_id дело не доходит.
            await Assert.That((await GetJsonAsync("/api/game/990")).GetRawText()).IsEqualTo("{}");
        }
        finally
        {
            await site.ResetDatabaseAsync();
        }
    }

    [Test]
    public async Task ContentTypeIsJson()
    {
        site.SkipIfUnavailable();

        using var client = site.CreateClient();
        using var response = await client.GetAsync($"/api/game/{TestData.Games.Active}");

        await Assert.That(response.Content.Headers.ContentType!.ToString()).IsEqualTo("application/json; charset=utf-8");
    }
}
