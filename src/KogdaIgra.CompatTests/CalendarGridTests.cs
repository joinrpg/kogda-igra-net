using AngleSharp.Dom;

namespace KogdaIgra.CompatTests;

/// <summary>
/// Разметка таблицы игр (<c>appcode/calendar.php</c>, <c>main_calendar.php</c>): ячейки строки, заголовки месяцев,
/// скрытые игры. Ту же таблицу показывают поиск и очереди проблем.
/// </summary>
[ClassDataSource<SiteFixture>(Shared = SharedType.PerTestSession)]
public class CalendarGridTests(SiteFixture site)
{
    private async Task<IDocument> GetAsync(string url)
    {
        using var client = site.CreateClient();
        var body = await client.GetStringAsync(url);
        await Assert.That(SiteResponse.ContainsDatabaseError(body)).IsFalse();
        return SiteResponse.Parse(body);
    }

    private static IElement GetRow(IDocument document, int gameId)
        => document.GetElementById($"{gameId}")!.ParentElement!;

    private static string GetText(IElement row, string cellClass)
        => row.QuerySelector($"td.{cellClass}")!.TextContent.Trim();

    [Test]
    public async Task ColumnsAreInFixedOrder()
    {
        site.SkipIfUnavailable();

        var headers = (await GetAsync("/")).QuerySelectorAll("#calendar th").Select(th => th.TextContent.Trim());

        await Assert.That(string.Join("|", headers))
            .IsEqualTo("Статус|Название|Регион|Сроки|Тип игры|Полигон|Иг-ов|Мастерская группа");
    }

    [Test]
    public async Task RowShowsGameDetails()
    {
        site.SkipIfUnavailable();

        var row = GetRow(await GetAsync("/"), TestData.Games.Active);

        await Assert.That(row.QuerySelector("td.game_region")!.GetAttribute("title")).IsEqualTo("Москва");
        await Assert.That(GetText(row, "game_region")).IsEqualTo("Мск");
        await Assert.That(GetText(row, "game_date")).IsEqualTo("15–17\u00a0июля");
        await Assert.That(GetText(row, "game_type")).IsEqualTo("Полевая");
        await Assert.That(GetText(row, "game_polygon")).IsEqualTo("Тестовый полигон");
        await Assert.That(GetText(row, "game_players_count")).IsEqualTo("120");
        await Assert.That(GetText(row, "game_mg")).IsEqualTo("МГ Тестовая");
        await Assert.That(row.QuerySelector("td.game_name a")!.GetAttribute("href")).IsEqualTo("https://example.com/dragon");
        await Assert.That(row.QuerySelector("td.game_mg a")!.GetAttribute("href")).IsEqualTo("mailto:dragon@example.com");
    }

    [Test]
    public async Task DateCellTitleIsDaysOfWeek()
    {
        site.SkipIfUnavailable();

        string[] days = ["Воскресенье", "Понедельник", "Вторник", "Среда", "Четверг", "Пятница", "Суббота"];
        string DayOfWeek(int month, int day) => days[(int)new DateOnly(TestData.CurrentYear, month, day).DayOfWeek];
        var document = await GetAsync("/");

        var longGame = GetRow(document, TestData.Games.Active).QuerySelector("td.game_date")!;
        await Assert.That(longGame.GetAttribute("title")).IsEqualTo($"{DayOfWeek(7, 15)} — {DayOfWeek(7, 17)}");

        var oneDayGame = GetRow(document, TestData.Games.WithoutEmail).QuerySelector("td.game_date")!;
        await Assert.That(oneDayGame.GetAttribute("title")).IsEqualTo(DayOfWeek(6, 1));
        await Assert.That(oneDayGame.TextContent.Trim()).IsEqualTo("1\u00a0июня");
    }

    [Test]
    public async Task HiddenEmailIsNotShownToVisitor()
    {
        site.SkipIfUnavailable();

        var row = GetRow(await GetAsync("/"), TestData.Games.WithHiddenEmail);

        await Assert.That(row.QuerySelectorAll("td.game_mg a").Length).IsEqualTo(0);
        await Assert.That(row.InnerHtml).DoesNotContain("@");
    }

    [Test]
    public async Task StatusCellCountsReviewsAndPhotos()
    {
        site.SkipIfUnavailable();

        var cell = (await GetAsync("/")).GetElementById($"{TestData.Games.WithReviews}")!;

        await Assert.That(cell.TextContent).Contains("2\u00a0рецензии");

        // Слово «фотоотчета» в PHP написано с опечаткой, поэтому проверяется только его начало.
        await Assert.That(cell.TextContent).Contains("3\u00a0фото");
    }

    [Test]
    public async Task UnknownStatusHasItsOwnStyle()
    {
        site.SkipIfUnavailable();

        var cell = (await GetAsync("/")).GetElementById($"{TestData.Games.WithUnclearStatus}")!;

        await Assert.That(cell.TextContent.Trim()).IsEqualTo("???");
        await Assert.That(cell.ClassName).IsEqualTo("status-unknown");
    }

    [Test]
    public async Task PastGameWithOkStatusIsMarkedAsProbablyPassed()
    {
        site.SkipIfUnavailable();

        var document = await GetAsync($"/{TestData.CurrentYear - 1}/");
        var cell = document.QuerySelectorAll("#calendar tr")
            .Single(tr => tr.TextContent.Contains(TestData.PastGameName))
            .QuerySelector("td")!;

        await Assert.That(cell.TextContent.Trim()).IsEqualTo("Прошла?");
        await Assert.That(cell.ClassName).IsEqualTo("status-unknown");
    }

    [Test]
    public async Task CancelledConventionShowsAllLinks()
    {
        site.SkipIfUnavailable();

        var row = GetRow(await GetAsync($"/{TestData.CurrentYear - 1}/"), TestData.Games.CancelledConvention);

        await Assert.That(row.ClassName).IsEqualTo("cancel_game");
        await Assert.That(row.QuerySelector("td")!.ClassName).IsEqualTo("status-canceled");

        // Сайт записан без схемы; порядок ссылок и адреса — из write_game_icons.
        var links = row.QuerySelectorAll("td.game_name a").Select(a => a.GetAttribute("href"));
        await Assert.That(string.Join(" ", links)).IsEqualTo(string.Join(
            " ",
            "http://www.example.com/con",
            "https://vk.ru/testcon",
            "http://testconlj.livejournal.com/profile",
            "https://www.facebook.com/groups/testconfb/",
            "https://t.me/testcontg",
            $"/game/{TestData.Games.CancelledConvention}/"));
        await Assert.That(row.QuerySelector("td.game_mg a")!.GetAttribute("href")).IsEqualTo("https://t.me/testconmaster");

        // Спецсимволы HTML в названии экранируются.
        await Assert.That(GetText(row, "game_name")).IsEqualTo(TestData.CancelledConventionName);
        await Assert.That(GetText(row, "game_players_count")).IsEqualTo("");
    }

    [Test]
    public async Task GameSpanningNewYearShowsBothYears()
    {
        site.SkipIfUnavailable();

        var year = TestData.CurrentYear - 1;
        var row = GetRow(await GetAsync($"/{year}/"), TestData.Games.CancelledConvention);

        await Assert.That(GetText(row, "game_date"))
            .IsEqualTo($"30\u00a0декабря\u00a0{year}–2\u00a0января\u00a0{year + 1}");
    }

    [Test]
    public async Task GameHiddenByEditorIsNotShownToVisitor()
    {
        site.SkipIfUnavailable();

        var document = await GetAsync($"/{TestData.CurrentYear - 1}/");

        await Assert.That(document.Body!.TextContent).Contains(TestData.PastGameName);
        await Assert.That(document.Body!.TextContent).DoesNotContain(TestData.HiddenGameName);
    }

    [Test]
    public async Task MonthsAreSeparatedByHeadersWithAnchors()
    {
        site.SkipIfUnavailable();

        var document = await GetAsync("/msk/");
        var headers = document.QuerySelectorAll("#calendar tr.month_header").ToArray();

        // Первый заголовок — оглавление: свой месяц текстом, остальные ссылками. Точный набор месяцев
        // не закреплён: дата одной из игр сида отсчитывается от сегодняшнего дня.
        await Assert.That(headers.Length).IsGreaterThan(1);
        await Assert.That(headers[0].QuerySelectorAll("b").Length).IsEqualTo(1);
        var links = headers[0].QuerySelectorAll("a").Select(a => $"{a.GetAttribute("href")} {a.TextContent}").ToArray();
        await Assert.That(links).Contains("#jul Июль");

        // У каждого следующего — якорь из оглавления и ссылка наверх.
        var anchors = headers.Skip(1)
            .Select(h => h.QuerySelector("b")!)
            .Select(b => $"#{b.Id} {b.TextContent.Trim()}");
        await Assert.That(string.Join("|", anchors)).IsEqualTo(string.Join("|", links));
        await Assert.That(headers.Skip(1).All(h => h.QuerySelector("a")!.GetAttribute("href") == "#top")).IsTrue();
        await Assert.That(headers.Skip(1).All(h => h.TextContent.Trim().EndsWith(" ^", StringComparison.Ordinal))).IsTrue();

        // С <base href="/"> якоря вели бы на главную, а не на эту же страницу.
        await Assert.That(document.QuerySelector("base")).IsNull();
    }
}
