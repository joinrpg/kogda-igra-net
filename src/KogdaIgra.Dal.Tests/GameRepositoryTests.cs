using KogdaIgra.Domain.Calendar;
using KogdaIgra.Domain.Games;
using KogdaIgra.Domain.Geography;
using KogdaIgra.Domain.Media;
using KogdaIgra.Domain.Problems;
using KogdaIgra.Domain.Reviews;

namespace KogdaIgra.Dal.Tests;

/// <summary>
/// Чтение игр против засева compat-тестов. Ожидания — то, что по тем же данным показывает PHP-версия
/// (они закреплены compat-тестами страниц), кроме мест, где домен сознательно расходится с PHP.
/// </summary>
[ClassDataSource<SeededDatabase>(Shared = SharedType.PerTestSession)]
public class GameRepositoryTests(SeededDatabase db)
{
    private static readonly int Year = TestData.CurrentYear;

    private static KogdaIgraIdentification Id(int id) => new(id);

    private async Task<IReadOnlyList<GameRow>> List(GameListQuery query)
        => await db.Games.List(query, CancellationToken.None);

    private async Task<Game> GetFound(int id)
    {
        var lookup = await db.Games.GetGame(Id(id), CancellationToken.None);
        await Assert.That(lookup).IsTypeOf<GameLookup<Game>.Found>();
        return ((GameLookup<Game>.Found)lookup).Value;
    }

    [Test]
    public async Task GameIsReadWithWholeSchedule()
    {
        db.SkipIfUnavailable();

        var game = await GetFound(TestData.Games.Active);

        await Assert.That(game.Description.Name.Value).IsEqualTo(TestData.ActiveGameName);
        await Assert.That(game.Description.Email?.Value).IsEqualTo("dragon@example.com");
        await Assert.That(game.Description.PlayersCount).IsEqualTo(120);
        await Assert.That((int)game.Description.Region).IsEqualTo(3);
        await Assert.That(game.Editorial.AllrpgEventId).IsEqualTo(new AllrpgEventIdentification(TestData.KnownAllrpgId));
        await Assert.That(game.Editorial.EditorComment).IsEqualTo(TestData.CommentOnlyPhrase);
        await Assert.That(game.Moderation).IsEqualTo(GameModeration.Active);

        // order 0 — 15 июля на 3 дня, order 1 — прежняя дата 1 мая на 2 дня.
        await Assert.That(game.Schedule.Current).IsEqualTo(DateRange.FromDuration(new DateOnly(Year, 7, 15), 3));
        await Assert.That(game.Schedule.Previous).IsEquivalentTo([DateRange.FromDuration(new DateOnly(Year, 5, 1), 2)]);
        await Assert.That(game.Stats.LastUpdated).IsNotNull();
    }

    [Test]
    public async Task EmptyEmailIsNoEmail()
    {
        db.SkipIfUnavailable();

        var game = await GetFound(TestData.Games.WithoutEmail);

        await Assert.That(game.Description.Email).IsNull();
        await Assert.That(game.Description.Site).IsNull();
    }

    [Test]
    [Arguments(TestData.Games.Deleted, typeof(GameModeration.Deleted))]
    [Arguments(TestData.Games.AwaitingModeration, typeof(GameModeration.PendingModeration))]
    public async Task DeletedFlagBecomesModerationState(int id, Type expected)
    {
        db.SkipIfUnavailable();

        var game = await GetFound(id);

        await Assert.That(game.Moderation.GetType()).IsEqualTo(expected);
    }

    [Test]
    public async Task MergedRecordIsRedirect()
    {
        db.SkipIfUnavailable();

        var lookup = await db.Games.GetGame(Id(SeededDatabase.MergedGameId), CancellationToken.None);

        await Assert.That(lookup).IsEqualTo(new GameLookup<Game>.Redirect(Id(TestData.Games.Active)));
    }

    [Test]
    public async Task UnknownIdIsNotFound()
    {
        db.SkipIfUnavailable();

        var lookup = await db.Games.GetGame(Id(999_999), CancellationToken.None);

        await Assert.That(lookup).IsTypeOf<GameLookup<Game>.NotFound>();
    }

    [Test]
    public async Task MainCalendarShowsEveryDateOfPublishedGames()
    {
        db.SkipIfUnavailable();

        var rows = await List(new GameListQuery.MainCalendar(new CalendarQuery(Year, RegionFilter.All)));

        // get_main_calendar: даты этого года, включая прежнюю дату перенесённой игры («Перенесена!»).
        var active = rows.Where(r => r.Id == Id(TestData.Games.Active)).ToList();
        await Assert.That(active.Count).IsEqualTo(2);
        await Assert.That(active.Single(r => !r.IsCurrentDate).GetDisplayedStatus(db.Clock.Today))
            .IsTypeOf<DisplayedStatus.Rescheduled>();

        await Assert.That(rows.Select(r => r.Id)).DoesNotContain(Id(TestData.Games.Deleted));
        await Assert.That(rows.Select(r => r.Id)).DoesNotContain(Id(TestData.Games.AwaitingModeration));

        // Порядок — по дате начала.
        await Assert.That(rows.Select(r => r.Date!.Value.Begin)).IsInOrder();
    }

    [Test]
    public async Task MainCalendarFiltersByMacroRegion()
    {
        db.SkipIfUnavailable();

        var rows = await List(new GameListQuery.MainCalendar(new CalendarQuery(Year, new RegionFilter.SingleRegion((MacroRegion)2))));

        await Assert.That(rows.Select(r => r.Id)).IsEquivalentTo([Id(TestData.Games.InSaintPetersburg)]);
        await Assert.That(rows[0].References.Polygon.Name).IsEqualTo("Полигон под Петербургом");
        await Assert.That(rows[0].References.Region.ShortName).IsNotEmpty();
    }

    [Test]
    public async Task BestOfYearIsOrderedByLikes()
    {
        db.SkipIfUnavailable();

        var rows = await List(new GameListQuery.BestOfYear(Year, RegionFilter.All));

        await Assert.That(rows.Select(r => r.Id.Value)).IsEquivalentTo(
            [TestData.MostLikedGameId, TestData.MostLikedInMoscowId, TestData.Games.WithoutEmail]);
        await Assert.That(rows[0].Id.Value).IsEqualTo(TestData.MostLikedGameId);
        await Assert.That(rows.Select(r => r.VkLikes)).IsInDescendingOrder();
    }

    [Test]
    public async Task DeletedListIncludesMergedRecordWithoutDate()
    {
        db.SkipIfUnavailable();

        var rows = await List(new GameListQuery.Deleted());

        await Assert.That(rows.Select(r => r.Id)).Contains(Id(TestData.Games.Deleted));
        var merged = rows.Single(r => r.Id == Id(SeededDatabase.MergedGameId));
        await Assert.That(merged.Date).IsNull();
        await Assert.That(merged.IsCurrentDate).IsTrue();
    }

    [Test]
    public async Task PendingModerationList()
    {
        db.SkipIfUnavailable();

        var rows = await List(new GameListQuery.PendingModeration());

        await Assert.That(rows.Select(r => r.Id)).IsEquivalentTo([Id(TestData.Games.AwaitingModeration)]);
    }

    [Test]
    public async Task NoEmailQueue()
    {
        db.SkipIfUnavailable();

        var all = await List(new GameListQuery.Problems(new ProblemQueue(GameProblem.NoEmail, FutureOnly: false)));
        var future = await List(new GameListQuery.Problems(new ProblemQueue(GameProblem.NoEmail, FutureOnly: true)));

        var names = all.Select(r => r.Name.Value).ToList();
        await Assert.That(names).Contains(TestData.WithoutEmailGameName);
        await Assert.That(names).Contains(TestData.PastWithoutEmailGameName);
        await Assert.That(names).DoesNotContain(TestData.ActiveGameName);

        await Assert.That(future.Select(r => r.Name.Value)).Contains(TestData.FutureWithoutEmailGameName);
        await Assert.That(future.Select(r => r.Name.Value)).DoesNotContain(TestData.PastWithoutEmailGameName);
    }

    [Test]
    public async Task UnclearStatusGameIsInTwoQueues()
    {
        db.SkipIfUnavailable();

        var noInfo = await List(new GameListQuery.Problems(new ProblemQueue(GameProblem.NoInformation, false)));
        var noPolygon = await List(new GameListQuery.Problems(new ProblemQueue(GameProblem.UnknownPolygon, false)));

        await Assert.That(noInfo.Select(r => r.Id)).IsEquivalentTo([Id(TestData.Games.WithUnclearStatus)]);
        // Очередь «нет полигона» — мета-полигон из БД (907) и «Неизвестен», которого в засеве нет вовсе (925).
        await Assert.That(noPolygon.Select(r => r.Id)).IsEquivalentTo(
            [Id(TestData.Games.WithUnclearStatus), Id(SeededDatabase.OnUnknownPolygonGameId)]);
    }

    [Test]
    public async Task GameOnUnknownPolygonIsNotLost()
    {
        db.SkipIfUnavailable();

        var calendar = await List(new GameListQuery.MainCalendar(new CalendarQuery(Year, RegionFilter.All)));
        var row = calendar.Single(r => r.Id.Value == SeededDatabase.OnUnknownPolygonGameId);
        await Assert.That(row.References.Polygon).IsEqualTo(Polygon.Unknown);

        var game = await GetFound(SeededDatabase.OnUnknownPolygonGameId);
        await Assert.That(game.Description.PolygonId).IsEqualTo(Polygon.UnknownId);

        var card = await db.Games.GetCard(Id(SeededDatabase.OnUnknownPolygonGameId), false, CancellationToken.None);
        await Assert.That(card).IsTypeOf<GameLookup<GameCard>.Found>();
    }

    [Test]
    public async Task GameOnPolygonWithoutRegionIsNotLost()
    {
        db.SkipIfUnavailable();

        var calendar = await List(new GameListQuery.MainCalendar(new CalendarQuery(Year, RegionFilter.All)));

        // Регион игры свой (Москва), полигон без региона на него не влияет.
        var row = calendar.Single(r => r.Id.Value == SeededDatabase.OnPolygonWithoutRegionGameId);
        await Assert.That(row.References.Polygon.Region).IsNull();
        await Assert.That(row.References.Region.Id).IsEqualTo(Region.Moskva);
    }

    [Test]
    public async Task PassedQueueHasGameFromLastYear()
    {
        db.SkipIfUnavailable();

        var rows = await List(new GameListQuery.Problems(new ProblemQueue(GameProblem.PassedButNotMarked, false)));

        var names = rows.Select(r => r.Name.Value).ToList();
        await Assert.That(names).Contains(TestData.PastGameName);
        await Assert.That(names).DoesNotContain(TestData.FutureGameName);
    }

    [Test]
    public async Task CommentQueue()
    {
        db.SkipIfUnavailable();

        var rows = await List(new GameListQuery.Problems(new ProblemQueue(GameProblem.HasEditorComment, false)));

        await Assert.That(rows.Select(r => r.Id)).IsEquivalentTo([Id(TestData.Games.Active)]);
    }

    [Test]
    public async Task SearchLooksIntoNameButNotComment()
    {
        db.SkipIfUnavailable();

        var byName = await List(new GameListQuery.Search("ДРАКОН"));
        var byComment = await List(new GameListQuery.Search(TestData.CommentOnlyPhrase));
        var byPolygon = await List(new GameListQuery.Search("под Петербургом"));

        await Assert.That(byName.Select(r => r.Id)).IsEquivalentTo([Id(TestData.Games.Active)]);
        await Assert.That(byComment).IsEmpty();
        await Assert.That(byPolygon.Select(r => r.Id)).IsEquivalentTo([Id(TestData.Games.InSaintPetersburg)]);
    }

    [Test]
    public async Task SearchFindsVisibleEmailButNotHiddenOne()
    {
        db.SkipIfUnavailable();

        var visible = await List(new GameListQuery.Search("dragon@"));
        var hidden = await List(new GameListQuery.Search("secret@"));
        var hiddenForEditor = await List(new GameListQuery.Search("secret@", IncludeHiddenEmail: true));

        // Почта «secret@example.com» есть у двух игр: у 904 она скрыта, у 915 — нет (там скрыта сама игра).
        await Assert.That(visible.Select(r => r.Id.Value)).IsEquivalentTo([TestData.Games.Active]);
        await Assert.That(hidden.Select(r => r.Id.Value)).IsEquivalentTo([915]);
        await Assert.That(hiddenForEditor.Select(r => r.Id.Value)).IsEquivalentTo([TestData.Games.WithHiddenEmail, 915]);
    }

    [Test]
    public async Task SuggestionsAreUniqueNamesOfGamesGroupsAndPolygons()
    {
        db.SkipIfUnavailable();

        // Полигон, две одноимённые игры, мастерская группа.
        var polygons = await db.Games.GetSearchSuggestions("под ПЕТЕРБУРГОМ", CancellationToken.None);
        var games = await db.Games.GetSearchSuggestions(TestData.DuplicateGameName, CancellationToken.None);
        var groups = await db.Games.GetSearchSuggestions("мг невская", CancellationToken.None);

        await Assert.That(polygons.Single()).IsEqualTo("Полигон под Петербургом");
        await Assert.That(games.Single()).IsEqualTo(TestData.DuplicateGameName);
        await Assert.That(groups.Single()).IsEqualTo("МГ Невская");
    }

    [Test]
    public async Task SuggestionsSkipHiddenGames()
    {
        db.SkipIfUnavailable();

        // В PHP get_suggestions подсказывает и скрытую редактором игру.
        await Assert.That(await db.Games.GetSearchSuggestions(TestData.HiddenGameName, CancellationToken.None)).IsEmpty();
    }

    [Test]
    [Arguments("%")]
    [Arguments("_")]
    [Arguments(@"\")]
    [Arguments(@"0%_\")]
    public async Task PatternCharactersInSearchAreLiteral(string text)
    {
        db.SkipIfUnavailable();

        // В PHP «%» и «_» находят все игры. Здесь — только ту, где эти символы есть.
        var games = await List(new GameListQuery.Search(text));
        var suggestions = await db.Games.GetSearchSuggestions(text, CancellationToken.None);

        await Assert.That(games.Select(r => r.Id.Value)).IsEquivalentTo([SeededDatabase.AdjacentGameId]);
        await Assert.That(suggestions.Single()).IsEqualTo(SeededDatabase.MasterGroupWithPatternCharacters);
        await Assert.That(await List(new GameListQuery.DuplicateNames(text))).IsEmpty();
    }

    [Test]
    public async Task DuplicateNames()
    {
        db.SkipIfUnavailable();

        var rows = await List(new GameListQuery.DuplicateNames(TestData.DuplicateGameName));

        await Assert.That(rows.Select(r => r.Id.Value)).IsEquivalentTo([910, 911]);
    }

    [Test]
    public async Task GamesWithReviewsAndPhotos()
    {
        db.SkipIfUnavailable();

        var reviewed = await List(new GameListQuery.WithReviews());
        var photographed = await List(new GameListQuery.WithPhotos());

        await Assert.That(reviewed.Select(r => r.Id)).IsEquivalentTo([Id(TestData.Games.WithReviews)]);
        await Assert.That(photographed.Select(r => r.Id)).IsEquivalentTo([Id(TestData.Games.WithReviews)]);

        // Ссылка в календаре — на самую раннюю рецензию, без учёта видимости.
        await Assert.That(reviewed[0].FirstReview!.Author.DisplayName).IsEqualTo(TestData.VisibleReviewAuthor);
    }

    [Test]
    public async Task IntersectionsShareDays()
    {
        db.SkipIfUnavailable();

        // 910 — 5 апреля, 911 — 6 апреля, по одному дню: общих дней нет. В PHP они «пересекаются»
        // (сравнение с днём после окончания, #158); домен считает только общие дни.
        var rows = await List(new GameListQuery.IntersectingWith(Id(910)));

        await Assert.That(rows.Select(r => r.Id.Value)).DoesNotContain(911);
        await Assert.That(rows.Select(r => r.Id.Value)).DoesNotContain(910);
    }

    [Test]
    public async Task IntersectionIncludesLastDayButNotNextDay()
    {
        db.SkipIfUnavailable();

        // Активная игра — 15–17 июля. Конвент 17 июля делит с ней последний день, игра 18 июля — уже нет.
        var rows = await List(new GameListQuery.IntersectingWith(Id(TestData.Games.Active)));

        await Assert.That(rows.Select(r => r.Id.Value)).IsEquivalentTo([SeededDatabase.OverlappingConventionId]);

        var card = ((GameLookup<GameCard>.Found)await db.Games.GetCard(Id(TestData.Games.Active), false, CancellationToken.None)).Value;
        await Assert.That(card.Intersections.Select(r => r.Id.Value)).IsEquivalentTo([SeededDatabase.OverlappingConventionId]);
    }

    [Test]
    public async Task CardCollectsReviewsAndMedia()
    {
        db.SkipIfUnavailable();

        var lookup = await db.Games.GetCard(Id(TestData.Games.WithReviews), includeHistory: false, CancellationToken.None);

        var card = ((GameLookup<GameCard>.Found)lookup).Value;
        await Assert.That(card.Reviews.Count).IsEqualTo(3);
        await Assert.That(card.VisibleReviews.Select(r => r.Author.DisplayName))
            .IsEquivalentTo([TestData.VisibleReviewAuthor, "Автор С Форума"]);
        await Assert.That(card.Reviews.Single(r => r.Review.Location is ReviewLocation.ForumRpgRuTopic).Review.Location)
            .IsEqualTo(new ReviewLocation.ForumRpgRuTopic(TestData.ForumTopicId));

        await Assert.That(card.Media.Count).IsEqualTo(3);
        await Assert.That(card.ModeratorChoice[TestData.PhotoAuthorName].Single().Photo.Comment).IsEqualTo("Снято на закате");
        await Assert.That(card.Media.Single(p => p.Photo.Id == new PhotoIdentification(9602)).Photo.Link)
            .IsTypeOf<MediaLink.YouTubeVideo>();

        // Фото с автором-пользователем: имя — из users.
        var byUser = card.Media.Single(p => p.Photo.Id == new PhotoIdentification(9603));
        await Assert.That(byUser.Author.DisplayName).IsEqualTo(TestData.ModeratorUserName);
        await Assert.That(byUser.Photo.Author.Value).IsEqualTo(new SiteUserIdentification(TestData.ModeratorUserId));
    }

    [Test]
    public async Task CardOfMergedRecordRedirects()
    {
        db.SkipIfUnavailable();

        var lookup = await db.Games.GetCard(Id(SeededDatabase.MergedGameId), includeHistory: false, CancellationToken.None);

        await Assert.That(lookup).IsEqualTo(new GameLookup<GameCard>.Redirect(Id(TestData.Games.Active)));
    }

    [Test]
    public async Task FindByAllrpgEvent()
    {
        db.SkipIfUnavailable();

        var row = await db.Games.FindByAllrpgEvent(new AllrpgEventIdentification(TestData.KnownAllrpgId), CancellationToken.None);

        await Assert.That(row?.Id).IsEqualTo(Id(TestData.Games.Active));
        await Assert.That(row!.IsCurrentDate).IsTrue();
    }

    [Test]
    public async Task YearsComeFromPublishedGames()
    {
        db.SkipIfUnavailable();

        var all = await db.Games.GetYears(null, CancellationToken.None);
        var spb = await db.Games.GetYears((MacroRegion)2, CancellationToken.None);

        await Assert.That(all).Contains(Year);
        await Assert.That(all).Contains(Year - 1);
        await Assert.That(all).Contains(Year + 1);
        await Assert.That(all).IsInOrder();
        await Assert.That(spb).IsEquivalentTo([Year]);
    }

    [Test]
    public async Task YearStatisticsCountsSameAsPhp()
    {
        db.SkipIfUnavailable();

        var years = await db.Games.GetYearStatistics(CancellationToken.None);

        await Assert.That(years.Select(y => y.Year)).IsInOrder();

        // В прошлом году есть отменённый конвент 916: событие, но не игра. Само число игр зависит от месяца
        // запуска: дата игры 914 отсчитывается от сегодняшнего дня.
        var lastYear = years.Single(y => y.Year == Year - 1);
        await Assert.That(lastYear.TotalCount - lastYear.NotCancelledCount).IsEqualTo(1);
        await Assert.That(lastYear.TotalCount - lastYear.RealGamesCount).IsEqualTo(1);
        await Assert.That(lastYear.RealGamesNotCancelledCount).IsEqualTo(lastYear.RealGamesCount);

        // В следующем году на странице две игры, третью добавляет SeededDatabase.
        await Assert.That(years.Single(y => y.Year == Year + 1)).IsEqualTo(new YearStatistics(Year + 1, 3, 3, 3, 3));
    }

    [Test]
    public async Task MasterGroupsAreDistinctAndPublic()
    {
        db.SkipIfUnavailable();

        var groups = await db.Games.GetMasterGroups(CancellationToken.None);

        await Assert.That(groups).Contains("МГ Невская");
        await Assert.That(groups).HasDistinctItems();
        await Assert.That(groups).DoesNotContain("");

        // Группа есть только у игры 915, скрытой редактором.
        await Assert.That(groups).DoesNotContain("МГ Тайная");
    }

    [Test]
    public async Task ChangedSinceSeesFreshUpdatesOnly()
    {
        db.SkipIfUnavailable();

        // Время не в UTC: Npgsql пишет timestamptz только с нулевым смещением, репозиторий обязан перевести сам.
        var since = TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow.AddDays(-7), CalendarClock.CalendarTimeZone);
        var changed = await db.Games.GetChangedSince(since, CancellationToken.None);

        // Свежие записи журнала в засеве — правки 901 (день назад), 905 (два дня назад) и добавление 923 (три дня назад).
        await Assert.That(changed.Select(c => c.Id.Value)).IsEquivalentTo(
            [TestData.Games.Active, TestData.Games.InSaintPetersburg, SeededDatabase.NewThisWeekGameId]);
        await Assert.That(changed[0].Id.Value).IsEqualTo(TestData.Games.Active);
        await Assert.That(changed[0].State).IsEqualTo(new GameLookup<GameModeration>.Found(GameModeration.Active));
    }

    [Test]
    public async Task NewThisWeekShowsRecentlyAddedFutureGames()
    {
        db.SkipIfUnavailable();

        var rows = await List(new GameListQuery.NewThisWeek());

        // Остальные игры засева добавлены четыре месяца назад.
        await Assert.That(rows.Select(r => r.Id.Value)).IsEquivalentTo([SeededDatabase.NewThisWeekGameId]);
    }

    [Test]
    public async Task OnlyConventionsFilter()
    {
        db.SkipIfUnavailable();

        var rows = await List(new GameListQuery.MainCalendar(new CalendarQuery(Year, RegionFilter.All, OnlyConventions: true)));

        await Assert.That(rows.Select(r => r.Id.Value)).IsEquivalentTo([SeededDatabase.OverlappingConventionId]);
        await Assert.That(rows[0].References.Type.IsConvention).IsTrue();
    }

    [Test]
    public async Task InvalidEmailIsInNoEmailQueue()
    {
        db.SkipIfUnavailable();

        var rows = await List(new GameListQuery.Problems(new ProblemQueue(GameProblem.NoEmail, FutureOnly: false)));

        // Реестр расхождений: невалидная почта — это «нет почты», хотя PHP (LENGTH(email) = 0) так не считает.
        await Assert.That(rows.Select(r => r.Id.Value)).Contains(SeededDatabase.InvalidEmailGameId);
        await Assert.That(rows.Single(r => r.Id.Value == SeededDatabase.InvalidEmailGameId).Email).IsNull();
    }

    [Test]
    public async Task FutureGamesAreSortedByName()
    {
        db.SkipIfUnavailable();

        var rows = await List(new GameListQuery.Future());

        var names = rows.Select(r => r.Name.Value).ToList();
        await Assert.That(names).Contains(TestData.FutureGameName);
        await Assert.That(names).Contains(TestData.FutureWithoutEmailGameName);
        await Assert.That(names).DoesNotContain(TestData.PastGameName);
        await Assert.That(names).DoesNotContain(TestData.PastWithoutEmailGameName);
        // Порядок — по названию в сортировке БД: «Грядущая…» раньше «Игра…».
        await Assert.That(names.IndexOf(TestData.FutureWithoutEmailGameName)).IsLessThan(names.IndexOf(TestData.FutureGameName));
    }

    [Test]
    public async Task QueuesOfMissingPlayersCountAndAllrpgLink()
    {
        db.SkipIfUnavailable();

        var noPlayers = await List(new GameListQuery.Problems(new ProblemQueue(GameProblem.NoPlayersCount, false)));
        var noAllrpg = await List(new GameListQuery.Problems(new ProblemQueue(GameProblem.NoAllrpgLink, false)));

        // У 904 нет числа игроков, у 904 и 905 — связи с allrpg; 902 и 903 не опубликованы.
        await Assert.That(noPlayers.Select(r => r.Id)).IsEquivalentTo([Id(TestData.Games.WithHiddenEmail)]);
        await Assert.That(noAllrpg.Select(r => r.Id)).IsEquivalentTo(
            [Id(TestData.Games.WithHiddenEmail), Id(TestData.Games.InSaintPetersburg)]);
    }

    [Test]
    public async Task BestOfYearInMacroRegion()
    {
        db.SkipIfUnavailable();

        var rows = await List(new GameListQuery.BestOfYear(Year, new RegionFilter.SingleRegion((MacroRegion)3)));

        await Assert.That(rows.Select(r => r.Id.Value)).IsEquivalentTo([TestData.MostLikedInMoscowId, TestData.Games.WithoutEmail]);
        await Assert.That(rows[0].Id.Value).IsEqualTo(TestData.MostLikedInMoscowId);
    }

    [Test]
    public async Task CardOfUnknownGameIsNotFound()
    {
        db.SkipIfUnavailable();

        var lookup = await db.Games.GetCard(Id(999_999), includeHistory: false, CancellationToken.None);

        await Assert.That(lookup).IsTypeOf<GameLookup<GameCard>.NotFound>();
    }
}
