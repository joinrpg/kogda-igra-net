namespace KogdaIgra.CompatTests;

/// <summary>
/// Разделы фото, «Требуется информация», выгрузка в Excel и очередь заявок
/// с allrpg.info — то, что оставалось непокрытым последним.
/// </summary>
[ClassDataSource<SiteFixture>(Shared = SharedType.PerTestSession)]
public class PhotoAndHelpTests(SiteFixture site)
{
    [Test]
    public async Task PhotoSectionListsGamesWithPhotos()
    {
        site.SkipIfUnavailable();

        using var client = site.CreateClient();
        var body = await client.GetStringAsync("/photo/");
        var document = SiteResponse.Parse(body);

        await Assert.That(SiteResponse.ContainsDatabaseError(body)).IsFalse();

        // Заголовок снова без префикса — write_header() напрямую.
        await Assert.That(document.Title).IsEqualTo("Игры с фото/видео");

        // Отбор по счётчику photo_count > 0, как у отзывов по review_count.
        var text = document.Body!.TextContent;
        await Assert.That(text).Contains(TestData.WithReviewsGameName);
        await Assert.That(text).DoesNotContain(TestData.ActiveGameName);
    }

    [Test]
    [PhpOnly("картинка берётся прямо по ссылке на фото", "joinrpg/kogda-igra#75")]
    public async Task GamePageEmbedsPhotoWithBrokenPreviewLink()
    {
        site.SkipIfUnavailable();

        using var client = site.CreateClient();
        var body = await client.GetStringAsync($"/game/{TestData.Games.WithReviews}/");

        // Фото выводится, автор подписан, отметка модератора видна.
        await Assert.That(body).Contains(TestData.PhotoAuthorName);
        await Assert.That(body).Contains("Выбор модератора");

        // А ссылка на превью ведёт в никуда: обработчика /photo/preview/<id> нет,
        // адрес отдаёт 404 (joinrpg/kogda-igra#75). Зафиксировано как есть.
        await Assert.That(body).Contains("/photo/preview/9601");

        using var preview = await client.GetAsync("/photo/preview/9601");
        await Assert.That((int)preview.StatusCode).IsEqualTo(404);
    }

    [Test]
    public async Task YouTubeLinkIsRenderedAsVideoNotPhoto()
    {
        site.SkipIfUnavailable();

        using var client = site.CreateClient();
        var body = await client.GetStringAsync($"/game/{TestData.Games.WithReviews}/");

        // Тип определяется по подстроке в адресе (media.php): youtube.com даёт iframe.
        // Схема не закреплена: в PHP она http, и на https-странице браузер такой iframe не показывает.
        await Assert.That(body).Contains("://www.youtube.com/embed/TESTVIDEO");
    }

    [Test]
    public async Task GamePageGroupsMediaByAuthorWithModeratorChoiceFirst()
    {
        site.SkipIfUnavailable();

        using var client = site.CreateClient();
        var document = SiteResponse.Parse(await client.GetStringAsync($"/game/{TestData.Games.WithReviews}/"));

        var blocks = document.QuerySelectorAll(".photo_table")
            .Select(block => string.Join(' ', block.TextContent.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)));

        await Assert.That(string.Join("|", blocks)).IsEqualTo(string.Join(
            "|",
            $"Фото от {TestData.PhotoAuthorName} (Выбор модератора) Снято на закате",
            "Видео от Видеограф Тестовый",
            $"Фото от {TestData.ModeratorUserName}"));

        // Автор-пользователь — ссылка на профиль, автор текстом — просто текст.
        await Assert.That(document.QuerySelectorAll(".photo_table a[href^='/user/']").Single().GetAttribute("href"))
            .IsEqualTo($"/user/{TestData.ModeratorUserName}");
    }

    [Test]
    public async Task PhotoAddressWithIdShowsTheSameList()
    {
        site.SkipIfUnavailable();

        // Правило /photo/<id>/ в .htaccess есть, но сам photo/index.php параметр не читает.
        using var client = site.CreateClient();
        var document = SiteResponse.Parse(await client.GetStringAsync("/photo/9601/"));

        await Assert.That(document.Title).IsEqualTo("Игры с фото/видео");
    }

    [Test]
    [NotPorted(93)]
    public async Task PhotoEditingRequiresItsOwnPrivilege()
    {
        site.SkipIfUnavailable();

        // Четвёртое независимое право: редактор календаря сюда не попадает.
        using var moderator = await site.CreateLoggedInClientAsync(
            TestData.ModeratorUserId, followRedirects: false);
        using var denied = await moderator.GetAsync("/edit/photo/?id=9603");

        await Assert.That((int)denied.StatusCode).IsEqualTo(302);
    }

    [Test]
    [NotPorted(93)]
    public async Task PhotoModeratorCanOpenPhotoWithRegisteredAuthor()
    {
        site.SkipIfUnavailable();

        // У этого фото author_id заполнен, то есть автора указали через имя в ЖЖ.
        using var client = await site.CreateLoggedInClientAsync(TestData.PhotoModeratorUserId);
        var body = await client.GetStringAsync("/edit/photo/?id=9603");

        await Assert.That(SiteResponse.ContainsDatabaseError(body)).IsFalse();
        await Assert.That(body).Contains(TestData.ModeratorUserName);
    }

    [Test]
    [PhpOnly("форма открывается и для фото без автора-пользователя", "joinrpg/kogda-igra#81")]
    public async Task PhotoWithoutRegisteredAuthorBreaksEditPage()
    {
        site.SkipIfUnavailable();

        // А у этого author_id пустой — так сохраняется любое фото, автора которого
        // указали обычным текстом, без имени в ЖЖ (logic/photo.php). То есть случай
        // не экзотический, а обычный.
        //
        // action_edit зовёт get_user_by_id(NULL), в SQL уходит пустая строка вместо
        // числа, и дальше count() по false роняет страницу:
        //   PHP Fatal error: Uncaught TypeError: count(): Argument #1 ($value)
        //   must be of type Countable|array, false given in user_funcs.php:18
        //   #0 edit/photo/index.php(59): get_user_by_id(NULL)
        using var client = await site.CreateLoggedInClientAsync(TestData.PhotoModeratorUserId);
        using var response = await client.GetAsync("/edit/photo/?id=9601");
        var body = await response.Content.ReadAsStringAsync();

        await Assert.That((int)response.StatusCode).IsEqualTo(200);
        await Assert.That(SiteResponse.ContainsDatabaseError(body)).IsTrue();
        await Assert.That(body).DoesNotContain("</body>");
    }

    [Test]
    [PhpOnly("страница отдаётся целиком", "joinrpg/kogda-igra#82")]
    public async Task HelpNeededPageIsTruncatedByFatalError()
    {
        site.SkipIfUnavailable();

        using var client = site.CreateClient();
        using var response = await client.GetAsync("/help-needed/");
        var body = await response.Content.ReadAsStringAsync();

        // Страница сломана: help-needed/index.php подключает только funcs.php и
        // calendar.php, а get_noemail_games() живёт в logic/problems.php, который
        // не приезжает ни оттуда, ни оттуда:
        //   PHP Fatal error: Call to undefined function get_noemail_games()
        //   #0 help-needed/index.php(27): EmailNeededCalendar->__construct()
        //
        // Вывод обрывается на первом же календаре: вводный текст есть, таблицы нет,
        // второй секции «Нет данных» нет, </body> нет. И всё это с HTTP 200.
        await Assert.That((int)response.StatusCode).IsEqualTo(200);
        await Assert.That(body).Contains("Нам очень не хватает e-mail мастеров");
        await Assert.That(body).DoesNotContain("Нет данных");
        await Assert.That(body).DoesNotContain("</body>");
        await Assert.That(body).DoesNotContain(TestData.FutureWithoutEmailGameName);
    }

    [Test]
    [NotPorted(92)]
    public async Task HelpNeededFormRequiresGameId()
    {
        site.SkipIfUnavailable();

        using var client = site.CreateClient(followRedirects: false);
        using var response = await client.GetAsync("/help-needed/email/");

        await Assert.That((int)response.StatusCode).IsEqualTo(302);
        await Assert.That(response.Headers.Location!.OriginalString).IsEqualTo("/");
    }

    [Test]
    [NotPorted(92)]
    public async Task HelpNeededFormIsShownForGame()
    {
        site.SkipIfUnavailable();

        // Идентификатор передаётся путём. Форма со строкой запроса тут не работает:
        // правило ^help-needed/email/([0-9]*)/?$ совпадает и с пустым значением,
        // а свою строку запроса подставляет без флага QSA — переданный ?id= затирается
        // пустым, и страница уводит на главную. Тот же шаблон, что у /edit/users/.
        using var client = site.CreateClient();
        var body = await client.GetStringAsync("/help-needed/email/912");

        await Assert.That(SiteResponse.ContainsDatabaseError(body)).IsFalse();
        await Assert.That(SiteResponse.Parse(body).Title).IsEqualTo("Нет e-mail мастеров");
        await Assert.That(body).Contains("<form");
    }

    [Test]
    [PhpOnly("id из строки запроса принимается", "docs/divergences.md, «Маршрутизация»")]
    public async Task HelpNeededFormIgnoresQueryStringId()
    {
        site.SkipIfUnavailable();

        // Зафиксировано как есть: со строкой запроса идентификатор теряется
        // в правиле .htaccess, и страница уводит на главную, хотя игра существует.
        using var client = site.CreateClient(followRedirects: false);
        using var response = await client.GetAsync("/help-needed/email/?id=912");

        await Assert.That((int)response.StatusCode).IsEqualTo(302);
        await Assert.That(response.Headers.Location!.OriginalString).IsEqualTo("/");
    }

    [Test]
    public async Task ExcelExportFiltersByRegionAndHidesHiddenData()
    {
        site.SkipIfUnavailable();

        using var client = site.CreateClient();
        var all = await client.GetStringAsync($"/data/export/excel/?year={TestData.CurrentYear}");
        var byCode = await client.GetStringAsync($"/data/export/excel/?year={TestData.CurrentYear}&region_name=spb");
        var byId = await client.GetStringAsync($"/data/export/excel/?year={TestData.CurrentYear}&region=2");

        // Почта — текстом, но скрытая не выгружается.
        await Assert.That(all).Contains("dragon@example.com");
        await Assert.That(all).DoesNotContain("secret@example.com");

        // Игра 915 скрыта редактором, она стоит в прошлом году рядом с обычной «МГ Прошлая».
        var lastYear = await client.GetStringAsync($"/data/export/excel/?year={TestData.CurrentYear - 1}");
        await Assert.That(lastYear).Contains("МГ Прошлая");
        await Assert.That(lastYear).DoesNotContain("МГ Тайная");

        foreach (var spb in new[] { byCode, byId })
        {
            await Assert.That(spb).Contains(TestData.SaintPetersburgGameName);
            await Assert.That(spb).DoesNotContain(TestData.ActiveGameName);
        }
    }

    /// <summary>Редактор выгружает и скрытые игры (на сером фоне), и скрытую почту; прочие вошедшие — нет.</summary>
    [Test]
    [Arguments(TestData.ModeratorUserId, true)]
    [Arguments(TestData.PlainUserId, false)]
    public async Task OnlyEditorExportsHiddenDataToExcel(int userId, bool isEditor)
    {
        site.SkipIfUnavailable();

        using var client = await site.CreateLoggedInClientAsync(userId);
        var currentYear = await client.GetStringAsync($"/data/export/excel/?year={TestData.CurrentYear}");
        var previousYear = SiteResponse.Parse(
            await client.GetStringAsync($"/data/export/excel/?year={TestData.CurrentYear - 1}"));

        await Assert.That(currentYear).Contains("dragon@example.com");
        await Assert.That(currentYear.Contains("secret@example.com")).IsEqualTo(isEditor);
        await Assert.That(previousYear.Body!.TextContent).Contains("МГ Прошлая");

        var hiddenRow = previousYear.QuerySelectorAll("#calendar tr")
            .SingleOrDefault(row => row.TextContent.Contains(TestData.HiddenGameName));
        await Assert.That(hiddenRow is not null).IsEqualTo(isEditor);
        await Assert.That(hiddenRow?.GetAttribute("style")).IsEqualTo(isEditor ? "background-color: #C0C0C0" : null);
    }

    [Test]
    public async Task ExcelExportReturnsSpreadsheetAttachment()
    {
        site.SkipIfUnavailable();

        using var client = site.CreateClient();
        using var response = await client.GetAsync($"/data/export/excel/?year={TestData.CurrentYear}");

        await Assert.That((int)response.StatusCode).IsEqualTo(200);

        // Формат «как у Excel» — на деле это HTML-таблица с заголовками Excel,
        // а не настоящий .xls. Имя файла собирается из названия региона и года.
        await Assert.That(response.Content.Headers.ContentType!.MediaType)
            .IsEqualTo("application/vnd.ms-excel");
        await Assert.That(response.Content.Headers.ContentDisposition!.DispositionType)
            .IsEqualTo("attachment");
        await Assert.That(response.Content.Headers.ContentDisposition.FileName)
            .Contains(TestData.CurrentYear.ToString());

        var body = await response.Content.ReadAsStringAsync();
        await Assert.That(body).Contains(TestData.ActiveGameName);
    }

    [Test]
    public async Task ExcelExportRejectsInvalidYear()
    {
        site.SkipIfUnavailable();

        using var client = site.CreateClient(followRedirects: false);
        using var response = await client.GetAsync("/data/export/excel/?year=1000");

        await Assert.That((int)response.StatusCode).IsEqualTo(302);
        await Assert.That(response.Headers.Location!.OriginalString).IsEqualTo("/");
    }

    [Test]
    [PhpOnly("раздела заявок allrpg.info нет", "joinrpg/kogda-igra#162")]
    public async Task AllrpgSubmissionQueueRequiresModerator()
    {
        site.SkipIfUnavailable();

        using var anonymous = site.CreateClient(followRedirects: false);
        using var denied = await anonymous.GetAsync("/edit/zayavka/allrpg/");

        await Assert.That((int)denied.StatusCode).IsEqualTo(302);
        await Assert.That(denied.Headers.Location!.OriginalString).IsEqualTo("/");

        using var moderator = await site.CreateLoggedInClientAsync(TestData.ModeratorUserId);
        var body = await moderator.GetStringAsync("/edit/zayavka/allrpg/");

        await Assert.That(SiteResponse.ContainsDatabaseError(body)).IsFalse();
        await Assert.That(SiteResponse.LooksLikeHtmlPage(body)).IsTrue();
    }
}
