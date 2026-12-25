using System.Diagnostics;
using KogdaIgra.Dal.Entities;
using KogdaIgra.Domain.Calendar;
using KogdaIgra.Domain.Games;
using KogdaIgra.Domain.Geography;
using KogdaIgra.Domain.Journal;
using KogdaIgra.Domain.Problems;
using KogdaIgra.Domain.Repositories;
using static KogdaIgra.Dal.Repositories.GameConditions;

namespace KogdaIgra.Dal.Repositories;

/// <summary>
/// Игры: чтение. Запросы списков — перенос <c>_get_games</c> и его вызовов (<c>gamelist.php</c>, <c>problems.php</c>,
/// <c>search.php</c>, <c>gameinfo.php</c>); правила дат и статусов — доменные, а не SQL оригинала, где они
/// расходятся (#158, ADR 0004).
/// </summary>
internal sealed class GameRepository(IDbContextFactory<KogdaIgraDbContext> contextFactory, CalendarClock clock) : IGameRepository
{
    /// <summary>Сколько игр показывают «Лучшие игры» (<c>get_best</c>).</summary>
    private const int BestOfYearLimit = 10;

    /// <summary>Сколько игр в блоке «новые за неделю» (<c>get_new_games_for_week</c>).</summary>
    private const int NewThisWeekLimit = 5;

    private static readonly TimeSpan NewThisWeekPeriod = TimeSpan.FromDays(7);

    public async Task<GameLookup<Game>> GetGame(KogdaIgraIdentification id, CancellationToken ct)
    {
        await using var context = await contextFactory.CreateDbContextAsync(ct);
        return await LoadGame(context, id, ct);
    }

    public async Task<GameLookup<GameCard>> GetCard(KogdaIgraIdentification id, bool includeHistory, CancellationToken ct)
    {
        if (includeHistory)
        {
            // История — лента журнала по игре; появится вместе с IUpdateLogRepository.
            throw new NotImplementedException("История изменений игры пока не реализована");
        }

        await using var context = await contextFactory.CreateDbContextAsync(ct);
        switch (await LoadGame(context, id, ct))
        {
            case GameLookup<Game>.Redirect redirect:
                return new GameLookup<GameCard>.Redirect(redirect.Target);
            case GameLookup<Game>.NotFound:
                return new GameLookup<GameCard>.NotFound();
            case GameLookup<Game>.Found(var game):
                var book = await ReferenceBook.Load(context, ct);
                if (book.Resolve(game.Description) is not { } references)
                {
                    // Как в PHP: страница игры выбирает её через INNER JOIN со справочниками.
                    return new GameLookup<GameCard>.NotFound();
                }

                var reviews = await context.LoadReviews(r => r.GameId == id, ct);
                var photos = await context.LoadPhotos(p => p.GameId == id, ct);
                var intersections = await List(context, book, new GameListQuery.IntersectingWith(id), ct);

                return new GameLookup<GameCard>.Found(new GameCard(
                    game,
                    references,
                    reviews.FirstOrDefault(),
                    reviews,
                    photos,
                    intersections,
                    []));
            default:
                throw new UnreachableException();
        }
    }

    public async Task<IReadOnlyList<GameRow>> List(GameListQuery query, CancellationToken ct)
    {
        await using var context = await contextFactory.CreateDbContextAsync(ct);
        var book = await ReferenceBook.Load(context, ct);
        return await List(context, book, query, ct);
    }

    public async Task<GameRow?> FindByAllrpgEvent(AllrpgEventIdentification eventId, CancellationToken ct)
    {
        await using var context = await contextFactory.CreateDbContextAsync(ct);
        var book = await ReferenceBook.Load(context, ct);
        var rows = CurrentDates(context)
            .Where(x => x.Game.AllrpgInfoId == eventId && x.Game.DeletedFlag != -1)
            .OrderByDescending(x => x.Date!.Begin);
        return (await Materialize(context, book, rows, limit: 1, ct)).FirstOrDefault();
    }

    public async Task<IReadOnlyList<string>> GetSearchSuggestions(string text, CancellationToken ct)
    {
        await using var context = await contextFactory.CreateDbContextAsync(ct);

        var pattern = $"%{EscapePattern(text)}%";
        var games = context.Games.Where(g => g.DeletedFlag == 0 && g.Status != null && (g.ShowFlags ?? 0) == 0);
        return await games.Where(g => EF.Functions.ILike(g.Name!, pattern, PatternEscape)).Select(g => g.Name!)
            .Union(games.Where(g => EF.Functions.ILike(g.Mg!, pattern, PatternEscape)).Select(g => g.Mg!))
            .Union(context.Polygons.Where(p => EF.Functions.ILike(p.PolygonName!, pattern, PatternEscape)).Select(p => p.PolygonName!))
            .OrderBy(name => name)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<int>> GetYears(MacroRegion? region, CancellationToken ct)
    {
        await using var context = await contextFactory.CreateDbContextAsync(ct);

        // Тот же отбор, что у internal_do_update_year_index: все даты (и прежние) опубликованных игр. Справочники,
        // кроме субрегиона, он не присоединяет — поэтому не AllDates с его HasReferences.
        var pairs = await context.GameDates.AsNoTracking()
            .Where(d => d.Begin != null && d.Game!.DeletedFlag == 0)
            .Select(d => new { d.Begin!.Value.Year, d.Game!.SubRegionId })
            .Distinct()
            .ToListAsync(ct);

        return [.. pairs
            .Where(p => region is not { } macro
                || (TryGetRegion(p.SubRegionId) is { } subRegion && subRegion.ToMacroRegion() == macro))
            .Select(p => p.Year)
            .Distinct()
            .Order()];
    }

    public async Task<IReadOnlyList<YearStatistics>> GetYearStatistics(CancellationToken ct)
    {
        await using var context = await contextFactory.CreateDbContextAsync(ct);
        var realGameTypes = (await ReferenceBook.Load(context, ct)).GameTypes.Where(t => t.IsRealGame).Select(t => t.Id).ToHashSet();

        // Как в get_full_statistics, считаются все даты игры, в том числе прежние.
        var groups = await context.GameDates.AsNoTracking()
            .Where(d => d.Begin != null && d.Game!.DeletedFlag == 0)
            .GroupBy(d => new { d.Begin!.Value.Year, d.Game!.Status, d.Game.Type })
            .Select(g => new { g.Key.Year, g.Key.Status, g.Key.Type, Count = g.Count() })
            .ToListAsync(ct);

        return [.. groups
            .Select(g => (
                g.Year,
                g.Count,
                IsGood: g.Status is { } status && GoodStatuses.Contains(status),
                IsReal: g.Type is { } type && realGameTypes.Contains(type)))
            .GroupBy(g => g.Year)
            .OrderBy(year => year.Key)
            .Select(year => new YearStatistics(
                year.Key,
                year.Sum(g => g.Count),
                year.Where(g => g.IsGood).Sum(g => g.Count),
                year.Where(g => g.IsReal).Sum(g => g.Count),
                year.Where(g => g.IsReal && g.IsGood).Sum(g => g.Count)))];
    }

    public async Task<IReadOnlyList<string>> GetMasterGroups(CancellationToken ct)
    {
        await using var context = await contextFactory.CreateDbContextAsync(ct);
        return await context.Games
            .Where(g => g.DeletedFlag == 0 && (g.ShowFlags ?? 0) == 0 && g.Mg != null && g.Mg.Trim() != "")
            .Select(g => g.Mg!.Trim())
            .Distinct()
            .OrderBy(name => name)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<(KogdaIgraIdentification Id, GameLookup<GameModeration> State, DateTimeOffset UpdatedAt)>> GetChangedSince(
        DateTimeOffset since,
        CancellationToken ct)
    {
        await using var context = await contextFactory.CreateDbContextAsync(ct);

        // timestamptz Npgsql пишет только в UTC.
        var sinceUtc = since.ToUniversalTime();
        var lastUpdates = context.Updates
            .Where(u => u.UpdateDate > sinceUtc && u.GameId != null)
            .GroupBy(u => u.GameId)
            .Select(g => new { GameId = g.Key, UpdatedAt = g.Max(u => u.UpdateDate) });

        var changed = await (
                from update in lastUpdates
                join game in context.Games on update.GameId equals game.Id
                orderby update.UpdatedAt descending
                select new { game.Id, game.RedirectId, game.DeletedFlag, update.UpdatedAt })
            .ToListAsync(ct);

        return [.. changed.Select(c => (
            c.Id,
            c.RedirectId is { } target
                ? new GameLookup<GameModeration>.Redirect(target)
                : (GameLookup<GameModeration>)new GameLookup<GameModeration>.Found(LegacyMapping.ToModeration(c.DeletedFlag)),
            c.UpdatedAt!.Value))];
    }

    // Запись — следующим шагом Dal, вместе с журналом и ki_years_cache.
    public Task<KogdaIgraIdentification> Add(NewGame game, IReadOnlyList<UpdateLogRecord> events, CancellationToken ct)
        => throw new NotImplementedException();

    public Task Save(Game game, IReadOnlyList<UpdateLogRecord> events, CancellationToken ct) => throw new NotImplementedException();

    public Task SaveMerge(Game survivor, KogdaIgraIdentification duplicate, CancellationToken ct) => throw new NotImplementedException();

    public Task UpdateVkLikes(KogdaIgraIdentification id, int likes, CancellationToken ct) => throw new NotImplementedException();

    private static async Task<GameLookup<Game>> LoadGame(KogdaIgraDbContext context, KogdaIgraIdentification id, CancellationToken ct)
    {
        var record = await context.Games.AsNoTracking()
            .Where(g => g.Id == id)
            .Select(g => new
            {
                Game = g,
                Dates = g.Dates.Where(d => d.Begin != null && d.Order >= 0).OrderBy(d => d.Order).ToList(),
                LastUpdated = g.Updates.Max(u => u.UpdateDate),
            })
            .SingleOrDefaultAsync(ct);

        if (record is null)
        {
            return new GameLookup<Game>.NotFound();
        }

        if (record.Game.RedirectId is { } target)
        {
            return new GameLookup<Game>.Redirect(target);
        }

        // Как в PHP: игра без текущей даты (order = 0) не находится нигде.
        if (record.Dates is not [{ Order: 0 }, ..])
        {
            return new GameLookup<Game>.NotFound();
        }

        var game = record.Game;

        // Как в PHP: get_game_by_id присоединяет ki_sub_regions и ki_status INNER JOIN-ом.
        if (game.Status is null || TryGetRegion(game.SubRegionId) is not { } region)
        {
            return new GameLookup<Game>.NotFound();
        }

        return new GameLookup<Game>.Found(new Game(
            game.Id,
            LegacyMapping.ToDescription(game, region),
            LegacyMapping.ToEditorial(game),
            GameSchedule.FromOrdered(record.Dates.Select(d => LegacyMapping.ToDateRange(d)!.Value)),
            LegacyMapping.ToModeration(game.DeletedFlag),
            new GameStats(
                LegacyMapping.ToCount(game.ReviewCount),
                LegacyMapping.ToCount(game.PhotoCount),
                LegacyMapping.ToCount(game.VkLikes),
                record.LastUpdated)));
    }

    private async Task<IReadOnlyList<GameRow>> List(
        KogdaIgraDbContext context,
        ReferenceBook book,
        GameListQuery query,
        CancellationToken ct)
    {
        var today = clock.Today;
        var (rows, limit) = query switch
        {
            GameListQuery.MainCalendar(var calendar) => (MainCalendar(context, book, calendar), (int?)null),
            GameListQuery.BestOfYear(var year, var region) => (
                CurrentDates(context)
                    .Where(IsPublished)
                    .Where(x => x.Date!.Begin!.Value.Year == year && x.Game.VkLikes > 0)
                    .Where(InSubRegions(book, region))
                    .OrderByDescending(x => x.Game.VkLikes),
                BestOfYearLimit),
            GameListQuery.Problems(var queue) => (
                ByDateDescending(ProblemQueue(
                    context,
                    queue,
                    today,
                    queue.Problem == GameProblem.NoEmail ? await NoEmailGameIds(context, ct) : [])),
                null),
            GameListQuery.PendingModeration => (ByDateDescending(AllDatesOrNone(context).Where(x => x.Game.DeletedFlag == -1)), null),
            GameListQuery.Deleted => (ByDateDescending(AllDatesOrNone(context).Where(x => x.Game.DeletedFlag == 1)), null),
            GameListQuery.Search(var text, var includeHiddenEmail) => (
                ByDateDescending(Search(context, text, includeHiddenEmail)),
                null),
            GameListQuery.IntersectingWith(var gameId) => (IntersectingWith(context, gameId), null),
            GameListQuery.WithReviews => (
                ByDateDescending(CurrentDates(context).Where(IsPublished).Where(IsNotCancelled).Where(x => x.Game.ReviewCount > 0)),
                null),
            GameListQuery.WithPhotos => (
                ByDateDescending(CurrentDates(context).Where(IsPublished).Where(IsNotCancelled).Where(x => x.Game.PhotoCount > 0)),
                null),
            GameListQuery.Future => (
                CurrentDates(context)
                    .Where(IsPublished)
                    .Where(IsNotCancelled)
                    .Where(StartsAfter(today))
                    .OrderBy(x => x.Game.Name),
                null),
            GameListQuery.NewThisWeek => (NewThisWeek(context, today), NewThisWeekLimit),
            GameListQuery.DuplicateNames(var name) => (
                ByDateDescending(CurrentDates(context)
                    .Where(IsPublished)
                    .Where(x => EF.Functions.ILike(x.Game.Name!, EscapePattern(name), PatternEscape))),
                null),
        };

        return await Materialize(context, book, rows, limit, ct);
    }

    /// <summary>
    /// Все даты опубликованных игр, начинающиеся в этом году (прежние тоже — «Перенесена!»), по порядку дат.
    /// </summary>
    private static IQueryable<GameDateRow> MainCalendar(KogdaIgraDbContext context, ReferenceBook book, CalendarQuery query)
    {
        var rows = AllDates(context)
            .Where(IsPublished)
            .Where(x => x.Date!.Begin!.Value.Year == query.Year)
            .Where(InSubRegions(book, query.Region));

        if (query.OnlyConventions)
        {
            var convention = GameType.ConventionId;
            rows = rows.Where(x => x.Game.Type == convention);
        }

        return rows.OrderBy(x => x.Date!.Begin).ThenBy(x => x.Date!.Time);
    }

    /// <summary>Очереди <c>/edit/problems/*</c> — те же условия, что <see cref="GameProblemDetector.Detect"/>.</summary>
    private static IQueryable<GameDateRow> ProblemQueue(
        KogdaIgraDbContext context,
        ProblemQueue queue,
        DateOnly today,
        IReadOnlyList<KogdaIgraIdentification> noEmailIds)
    {
        var rows = CurrentDates(context).Where(IsPublished);
        var unknownPolygon = Polygon.UnknownId;
        if (queue.FutureOnly)
        {
            rows = rows.Where(StartsAfter(today));
        }

        return queue.Problem switch
        {
            // HasEnded(today): последний день (begin + time - 1, time = 0 считается за 1) раньше сегодняшнего.
            GameProblem.PassedButNotMarked => rows.Where(x =>
                x.Game.Status != null
                && FutureOnlyStatuses.Contains(x.Game.Status.Value)
                && x.Date!.Begin!.Value.AddDays(Math.Max((int)(x.Date.Time ?? 1), 1) - 1) < today),
            GameProblem.NoInformation => rows.Where(x => x.Game.Status != null && ProblemStatuses.Contains(x.Game.Status.Value)),

            // Невалидная почта — тоже «нет почты» (реестр расхождений, вопрос 9): её распознаёт только Email.TryParse,
            // поэтому id таких игр собираются заранее (NoEmailGameIds).
            GameProblem.NoEmail => rows.Where(x => noEmailIds.Contains(x.Game.Id)),
            GameProblem.NoPlayersCount => rows.Where(IsNotCancelled).Where(x => x.Game.PlayersCount == null),
            GameProblem.NoAllrpgLink => rows.Where(IsNotCancelled).Where(x => x.Game.AllrpgInfoId == null),
            // «Неизвестен» — заглушка всегда, даже если в БД у его строки meta_polygon сброшен или строки нет.
            GameProblem.UnknownPolygon => rows.Where(IsNotCancelled)
                .Where(x => x.Game.Polygon == null
                    || x.Game.Polygon == unknownPolygon
                    || context.Polygons.Any(p => p.PolygonId == x.Game.Polygon && p.MetaPolygon > 0)),
            GameProblem.HasEditorComment => rows.Where(IsNotCancelled).Where(x => x.Game.Comment != null && x.Game.Comment != ""),
            _ => throw new ArgumentOutOfRangeException(nameof(queue), queue.Problem, null),
        };
    }

    /// <summary>Опубликованные игры, у которых почты нет или она невалидна (<see cref="LegacyMapping.ToEmail"/>).</summary>
    private static async Task<IReadOnlyList<KogdaIgraIdentification>> NoEmailGameIds(KogdaIgraDbContext context, CancellationToken ct)
    {
        var emails = await context.Games.AsNoTracking()
            .Where(g => g.DeletedFlag == 0)
            .Select(g => new { g.Id, g.Email })
            .ToListAsync(ct);
        return [.. emails.Where(g => LegacyMapping.ToEmail(g.Email) is null).Select(g => g.Id)];
    }

    /// <summary><c>get_search</c>: подстрока без учёта регистра.</summary>
    /// <remarks>
    /// По скрытой почте ищем только редакторам, в отличие от PHP: иначе её можно подобрать по буквам — игра то
    /// находится, то нет.
    /// </remarks>
    private static IQueryable<GameDateRow> Search(KogdaIgraDbContext context, string text, bool includeHiddenEmail)
    {
        var pattern = $"%{EscapePattern(text)}%";
        return CurrentDates(context)
            .Where(IsPublished)
            .Where(x => EF.Functions.ILike(x.Game.Name!, pattern, PatternEscape)
                || EF.Functions.ILike(x.Game.Mg!, pattern, PatternEscape)
                || ((includeHiddenEmail || (x.Game.HideEmail ?? 0) == 0) && EF.Functions.ILike(x.Game.Email!, pattern, PatternEscape))
                || context.Polygons.Any(p => p.PolygonId == x.Game.Polygon && EF.Functions.ILike(p.PolygonName!, pattern, PatternEscape))
                || EF.Functions.ILike(x.Game.Uri!, pattern, PatternEscape)
                || EF.Functions.ILike(x.Game.LjComm!, pattern, PatternEscape)
                || EF.Functions.ILike(x.Game.FbComm!, pattern, PatternEscape));
    }

    private const string PatternEscape = @"\";

    /// <summary>Текст пользователя в шаблоне <c>ILIKE</c>: <c>%</c>, <c>_</c> и <c>\</c> — обычные символы.</summary>
    private static string EscapePattern(string text)
        => text.Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_");

    /// <summary>
    /// <c>get_intersections</c>: другие опубликованные неотменённые игры, чья текущая дата имеет общие дни
    /// с текущей датой этой (<see cref="DateRange.Overlaps"/>, а не сравнение с днём после окончания, как в PHP — #158).
    /// </summary>
    private static IQueryable<GameDateRow> IntersectingWith(KogdaIgraDbContext context, KogdaIgraIdentification gameId)
        => CurrentDates(context)
            .Where(IsPublished)
            .Where(IsNotCancelled)
            .Where(x => x.Game.Id != gameId)
            .Where(x => context.GameDates.Any(other =>
                other.GameId == gameId
                && other.Order == 0
                && x.Date!.Begin <= other.Begin!.Value.AddDays(Math.Max((int)(other.Time ?? 1), 1) - 1)
                && other.Begin <= x.Date.Begin!.Value.AddDays(Math.Max((int)(x.Date.Time ?? 1), 1) - 1)))
            .OrderByDescending(x => x.Game.PlayersCount)
            .ThenBy(x => x.Date!.Begin)
            .ThenBy(x => x.Date!.Time);

    /// <summary>
    /// Будущие публичные игры, добавленные (<see cref="UpdateType.GameAdded"/>) за неделю, свежие первыми — по замыслу
    /// <c>get_new_games_for_week</c>. В PHP функция мертва: её никто не вызывает, а её SQL написан под MySQL
    /// (<c>INTERVAL 7 DAY</c>, неоднозначный <c>update_date</c>) и на Postgres падает.
    /// </summary>
    private IQueryable<GameDateRow> NewThisWeek(KogdaIgraDbContext context, DateOnly today)
    {
        var since = (clock.Now - NewThisWeekPeriod).ToUniversalTime();
        const long gameAdded = (long)UpdateType.GameAdded;
        return CurrentDates(context)
            .Where(IsPublished)
            .Where(StartsAfter(today))
            .Where(x => x.Game.ShowFlags == (long)GameVisibility.Public)
            .Where(x => x.Game.Updates.Any(u => u.KiUpdateTypeId == gameAdded && u.UpdateDate > since))
            .OrderByDescending(x => x.Game.Updates.Where(u => u.KiUpdateTypeId == gameAdded).Max(u => u.UpdateDate));
    }

    private static System.Linq.Expressions.Expression<Func<GameDateRow, bool>> InSubRegions(ReferenceBook book, RegionFilter filter)
    {
        var subRegions = book.SubRegionIdsMatching(filter);
        return x => x.Game.SubRegionId != null && subRegions.Contains(x.Game.SubRegionId.Value);
    }

    private static IQueryable<GameDateRow> ByDateDescending(IQueryable<GameDateRow> rows)
        => rows.OrderByDescending(x => x.Date!.Begin).ThenBy(x => x.Date!.Time);

    /// <summary>Только текущая дата каждой игры (<c>kgd."order" = 0</c>).</summary>
    private static IQueryable<GameDateRow> CurrentDates(KogdaIgraDbContext context)
        => AllDates(context).Where(x => x.Date!.Order == 0);

    /// <summary>
    /// Каждая дата каждой игры; игры без дат не попадают. Игры без статуса — тоже: в PHP их отсекает
    /// <c>INNER JOIN ki_status</c>. <c>hidden_flag</c> не учитывается — в проде всегда 0.
    /// </summary>
    private static IQueryable<GameDateRow> AllDates(KogdaIgraDbContext context)
        => context.Games.AsNoTracking()
            .Where(HasReferences(context))
            .SelectMany(g => g.Dates.Where(d => d.Begin != null), (g, d) => new GameDateRow { Game = g, Date = d });

    /// <summary>
    /// Справочники, которые <c>_get_games</c> присоединяет <c>INNER JOIN</c>-ом: без них игры нет ни в одном списке.
    /// Проверка в SQL, а не только в памяти (<see cref="ToRow"/>), чтобы <c>LIMIT</c> считал те же строки, что PHP.
    /// </summary>
    /// <remarks>Полигон «Неизвестен» (и пустой <c>polygon</c>, который читается как он) есть всегда — см. <see cref="ReferenceBook"/>.</remarks>
    private static System.Linq.Expressions.Expression<Func<KiGame, bool>> HasReferences(KogdaIgraDbContext context)
    {
        var unknown = Polygon.UnknownId;
        return g => g.Status != null
            && context.GameTypes.Any(t => t.GameTypeId == g.Type)
            && (g.Polygon == null || g.Polygon == unknown || context.Polygons.Any(p => p.PolygonId == g.Polygon))
            && context.SubRegions.Any(r => r.SubRegionId == g.SubRegionId);
    }

    /// <summary>Каждая дата каждой игры; игра без дат — одной строкой без даты (<c>LEFT JOIN</c>).</summary>
    private static IQueryable<GameDateRow> AllDatesOrNone(KogdaIgraDbContext context)
        => from g in context.Games.AsNoTracking().Where(HasReferences(context))
           from d in g.Dates.Where(d => d.Begin != null).DefaultIfEmpty()
           select new GameDateRow { Game = g, Date = d };

    private static async Task<IReadOnlyList<GameRow>> Materialize(
        KogdaIgraDbContext context,
        ReferenceBook book,
        IQueryable<GameDateRow> rows,
        int? limit,
        CancellationToken ct)
    {
        var withReview = rows.Select(x => new GameRowSource
        {
            Game = x.Game,
            Date = x.Date,
            FirstReview = context.Reviews
                .Where(r => r.GameId == x.Game.Id)
                .OrderBy(r => r.ReviewId)
                .Select(r => new AuthoredReview { Review = r, Username = r.Author != null ? r.Author.Username : null })
                .FirstOrDefault(),
        });

        if (limit is { } take)
        {
            withReview = withReview.Take(take);
        }

        var sources = await withReview.ToListAsync(ct);
        return [.. sources.Select(source => ToRow(book, source)).OfType<GameRow>()];
    }

    /// <summary>
    /// Строка грида. <see langword="null"/>, если у игры не нашлось справочной записи (тип, полигон, субрегион):
    /// PHP присоединяет их <c>INNER JOIN</c>-ом, и такая игра пропадает из списка.
    /// </summary>
    private static GameRow? ToRow(ReferenceBook book, GameRowSource source)
    {
        var game = source.Game;
        if (TryGetRegion(game.SubRegionId) is not { } region)
        {
            return null;
        }

        var description = LegacyMapping.ToDescription(game, region);
        if (book.Resolve(description) is not { } references)
        {
            return null;
        }

        return new GameRow(
            game.Id,
            description.Name,
            description.SiteHref,
            LegacyMapping.ToStatus(game.Status),
            LegacyMapping.ToVisibility(game.ShowFlags),
            source.Date is { } date ? LegacyMapping.ToDateRange(date) : null,
            IsCurrentDate: source.Date is null or { Order: 0 },
            description.MasterGroup,
            description.Email,
            game.HideEmail is not (null or 0),
            description.PlayersCount,
            description.Social,
            references,
            source.FirstReview is { } review ? ContentQueries.ToReviewView(review) : null,
            LegacyMapping.ToCount(game.ReviewCount),
            LegacyMapping.ToCount(game.PhotoCount),
            LegacyMapping.ToCount(game.VkLikes));
    }

    private static Region? TryGetRegion(long? subRegionId)
        => subRegionId is { } id && id is >= int.MinValue and <= int.MaxValue ? RegionMapping.ToRegion((int)id) : null;
}
