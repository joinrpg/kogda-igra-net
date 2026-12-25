using KogdaIgra.Domain.Calendar;
using KogdaIgra.Domain.Repositories;

namespace KogdaIgra.Dal.Repositories;

/// <summary>Ленты изменений (<c>logic/updates.php</c>).</summary>
internal sealed class UpdateLogRepository(IDbContextFactory<KogdaIgraDbContext> contextFactory, CalendarClock clock) : IUpdateLogRepository
{
    /// <summary>Глубина лент, кроме ленты по IP: <c>INTERVAL '3 MONTHS'</c>.</summary>
    private const int FeedMonths = 3;

    public async Task<IReadOnlyList<UpdateFeedItem>> GetFeed(UpdateFeedQuery query, CancellationToken ct)
    {
        await using var context = await contextFactory.CreateDbContextAsync(ct);

        var since = clock.Now.AddMonths(-FeedMonths).ToUniversalTime();
        var recent = context.Updates.Where(u => u.UpdateDate > since);
        var updates = query switch
        {
            UpdateFeedQuery.All => recent,
            UpdateFeedQuery.Polygons => recent.Where(u => JournalQueries.PolygonEvents.Contains(u.KiUpdateTypeId!.Value)),
            UpdateFeedQuery.Photos(null) => recent.Where(u => JournalQueries.PhotoEvents.Contains(u.KiUpdateTypeId!.Value)),
            UpdateFeedQuery.Photos({ } excluded) => recent
                .Where(u => JournalQueries.PhotoEvents.Contains(u.KiUpdateTypeId!.Value))
                .Where(u => u.UserId != excluded),
            UpdateFeedQuery.ByUser(var userId) => recent.Where(u => u.UserId == userId),
            UpdateFeedQuery.AllExceptUser(var userId) => recent.Where(u => u.UserId != userId),
            UpdateFeedQuery.ByIpAddress(var ip) => context.Updates.Where(u => u.IpAddress == ip),
        };

        return await context.LoadFeed(updates, ct);
    }

    // Панель управления — #92.
    public Task<IReadOnlyList<EditorStatistics>> GetEditorStatistics(TimeSpan period, CancellationToken ct)
        => throw new NotImplementedException();
}
