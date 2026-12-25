using KogdaIgra.Dal.Entities;
using KogdaIgra.Domain.Calendar;
using KogdaIgra.Domain.Journal;
using KogdaIgra.Domain.Suggestions;

namespace KogdaIgra.Dal.Repositories;

/// <summary>Журнал <c>ki_updates</c>: общая часть лент, истории игры и всех репозиториев, которые в него пишут.</summary>
internal static class JournalQueries
{
    private static readonly long[] KnownTypes = [.. Enum.GetValues<UpdateType>().Select(t => (long)t)];

    public static readonly long[] PolygonEvents = [.. Enum.GetValues<UpdateType>().Where(t => t.IsPolygonEvent).Select(t => (long)t)];

    public static readonly long[] PhotoEvents = [.. Enum.GetValues<UpdateType>().Where(t => t.IsPhotoEvent).Select(t => (long)t)];

    /// <summary>
    /// Записи с именами всего, на что они ссылаются, свежие первыми (<c>_get_updates</c>). Запись неизвестного типа
    /// пропускается, как при <c>INNER JOIN ki_update_types</c>.
    /// </summary>
    public static async Task<IReadOnlyList<UpdateFeedItem>> LoadFeed(
        this KogdaIgraDbContext context,
        IQueryable<KiUpdate> updates,
        CancellationToken ct)
    {
        var rows = await (
            from update in updates.AsNoTracking()
            where update.UpdateDate != null && KnownTypes.Contains(update.KiUpdateTypeId!.Value)
            from actor in context.Users.Where(u => u.UserId == update.UserId).DefaultIfEmpty()
            from photo in context.Photos.Where(p => p.PhotoId == update.PhotoId).DefaultIfEmpty()
            from game in context.Games
                .Where(g => g.Id == update.GameId || (update.GameId == null && g.Id == photo!.GameId))
                .DefaultIfEmpty()
            from polygon in context.Polygons.Where(p => p.PolygonId == update.PolygonId).DefaultIfEmpty()
            from review in context.Reviews.Where(r => r.ReviewId == update.ReviewId).DefaultIfEmpty()
            from affected in context.Users
                .Where(u => u.UserId == update.UpdatedUserId || (update.UpdatedUserId == null && u.UserId == review!.AuthorId))
                .DefaultIfEmpty()
            from suggestion in context.AddUris.Where(a => a.AddUriId == update.AddUriId).DefaultIfEmpty()
            orderby update.UpdateDate descending, update.KiUpdateId descending
            select new
            {
                Update = update,
                ActorName = actor!.Username,
                Game = game,
                PolygonName = polygon!.PolygonName,
                Review = review,
                AffectedUserName = affected!.Username,
                Suggestion = suggestion,
            }).ToListAsync(ct);

        return [.. rows.Select(row => new UpdateFeedItem(
            ToEntry(row.Update),
            LegacyMapping.EmptyToNull(row.ActorName),
            row.Game is { } game ? new UpdateFeedGame(game.Id, game.Name ?? "") : null,
            LegacyMapping.EmptyToNull(row.AffectedUserName),
            LegacyMapping.EmptyToNull(row.PolygonName),
            row.Review is { } review ? ContentQueries.ToLocation(review) : null,
            row.Suggestion is { } suggestion ? ToSource(suggestion) : null))];
    }

    /// <summary>
    /// Пишет события в журнал (<c>internal_log_*</c>): повтор за 15 минут обновляет время прежней записи
    /// (<see cref="UpdateLogPolicy.ShouldMergeInto"/>).
    /// </summary>
    /// <remarks>
    /// Сохраняет после каждого события: следующее сравнивается уже с ним. Поэтому вызывать в одной транзакции
    /// с самим изменением.
    /// </remarks>
    public static async Task WriteUpdates(
        this KogdaIgraDbContext context,
        IReadOnlyList<UpdateLogRecord> events,
        Actor actor,
        DateTimeOffset now,
        CancellationToken ct)
    {
        foreach (var record in events)
        {
            if (await FindLast(context, record.Subject, now, ct) is { } last
                && UpdateLogPolicy.ShouldMergeInto(ToEntry(last), record, actor, now))
            {
                last.UpdateDate = now.ToUniversalTime();
            }
            else
            {
                _ = context.Updates.Add(ToRow(record, actor, now));
            }

            _ = await context.SaveChangesAsync(ct);
        }
    }

    /// <summary>Последняя запись о той же игре или полигоне за окно схлопывания; для прочих объектов повторы не ищутся.</summary>
    private static async Task<KiUpdate?> FindLast(KogdaIgraDbContext context, UpdateSubject subject, DateTimeOffset now, CancellationToken ct)
    {
        var since = (now - UpdateLogPolicy.DeduplicationWindow).ToUniversalTime();
        var recent = context.Updates.Where(u => u.UpdateDate > since);
        var sameSubject = subject switch
        {
            UpdateSubject.Game(var gameId) => recent.Where(u => u.GameId == gameId),
            UpdateSubject.Polygon(var polygonId) => recent.Where(u => u.PolygonId == polygonId),
            UpdateSubject.Review or UpdateSubject.Photo or UpdateSubject.User or UpdateSubject.Suggestion
                or UpdateSubject.Site => null,
        };

        return sameSubject is null
            ? null
            : await sameSubject
                .Where(u => KnownTypes.Contains(u.KiUpdateTypeId!.Value))
                .OrderByDescending(u => u.UpdateDate)
                .ThenByDescending(u => u.KiUpdateId)
                .FirstOrDefaultAsync(ct);
    }

    private static KiUpdate ToRow(UpdateLogRecord record, Actor actor, DateTimeOffset now)
    {
        var row = new KiUpdate
        {
            KiUpdateTypeId = (long)record.Type,
            UserId = actor is Actor.User(var userId) ? userId : AnonymousId,
            UpdateDate = now.ToUniversalTime(),
            Msg = record.Message ?? "",
            IpAddress = actor is Actor.Anonymous(var ip) && UpdateLogPolicy.RecordsIpAddress(record.Subject) ? ip : null,
            GameId = record.Subject.RelatedGameId,
        };

        switch (record.Subject)
        {
            case UpdateSubject.Polygon(var polygonId):
                row.PolygonId = polygonId;
                break;
            case UpdateSubject.Review(var reviewId, _):
                row.ReviewId = reviewId;
                break;
            case UpdateSubject.Photo(var photoId, _):
                row.PhotoId = photoId;
                break;
            case UpdateSubject.User(var updatedUserId):
                row.UpdatedUserId = updatedUserId;
                break;
            case UpdateSubject.Suggestion(var suggestionId):
                row.AddUriId = suggestionId;
                break;
            case UpdateSubject.Game or UpdateSubject.Site:
                break;
        }

        return row;
    }

    private static UpdateLogEntry ToEntry(KiUpdate row)
        => new(
            row.KiUpdateId,
            (UpdateType)row.KiUpdateTypeId!.Value,
            row.UserId is { Value: > 0 } userId ? new Actor.User(userId) : new Actor.Anonymous(LegacyMapping.EmptyToNull(row.IpAddress)),
            row.UpdateDate!.Value,
            ToSubject(row),
            LegacyMapping.EmptyToNull(row.Msg));

    private static UpdateSubject ToSubject(KiUpdate row) => row switch
    {
        { ReviewId: { } reviewId, GameId: { } gameId } => new UpdateSubject.Review(reviewId, gameId),
        { PhotoId: { } photoId, GameId: { } gameId } => new UpdateSubject.Photo(photoId, gameId),
        { GameId: { } gameId } => new UpdateSubject.Game(gameId),
        { PolygonId: { } polygonId } => new UpdateSubject.Polygon(polygonId),
        { UpdatedUserId: { } userId } => new UpdateSubject.User(userId),
        { AddUriId: { } suggestionId } => new UpdateSubject.Suggestion(suggestionId),
        _ => new UpdateSubject.Site(),
    };

    /// <summary>Ссылка важнее номера события allrpg, как в <c>write_update_line_with_ip</c>.</summary>
    private static GameSuggestionSource? ToSource(KiAddUri row) => row switch
    {
        { Uri: { Length: > 0 } uri } => new GameSuggestionSource.Link(uri),
        { AllrpgInfoId: { Value: > 0 } eventId } => new GameSuggestionSource.AllrpgEvent(eventId),
        _ => null,
    };

    private static readonly SiteUserIdentification AnonymousId = new(0);
}
