using KogdaIgra.Dal.Entities;
using KogdaIgra.Domain.Authors;
using KogdaIgra.Domain.Calendar;
using KogdaIgra.Domain.Journal;
using KogdaIgra.Domain.Repositories;
using KogdaIgra.Domain.Reviews;

namespace KogdaIgra.Dal.Repositories;

/// <summary>Рецензии (<c>logic/review.php</c>).</summary>
internal sealed class ReviewRepository(IDbContextFactory<KogdaIgraDbContext> contextFactory, CalendarClock clock) : IReviewRepository
{
    public async Task<IReadOnlyList<ReviewView>> GetForGame(KogdaIgraIdentification gameId, bool includeHidden, CancellationToken ct)
    {
        await using var context = await contextFactory.CreateDbContextAsync(ct);
        return await context.LoadReviews(r => r.GameId == gameId && (includeHidden || r.ShowReviewFlag > 0), ct);
    }

    /// <remarks>Скрытые не попадают никогда, как в <c>get_reviews_for_user</c>.</remarks>
    public async Task<IReadOnlyList<ReviewView>> GetForAuthor(SiteUserIdentification authorId, CancellationToken ct)
    {
        await using var context = await contextFactory.CreateDbContextAsync(ct);
        return await context.LoadReviews(r => r.AuthorId == authorId && r.ShowReviewFlag > 0, ct);
    }

    public Task<ReviewIdentification> Add(
        KogdaIgraIdentification gameId,
        ContentAuthor author,
        ReviewLocation.ExternalLink location,
        Actor actor,
        CancellationToken ct)
        => contextFactory.InTransaction(async context =>
        {
            var (authorId, authorName) = LegacyMapping.FromAuthor(author);
            var row = new KiReview
            {
                GameId = gameId,
                AuthorId = authorId,
                AuthorName = authorName,
                TopicId = 0,
                ReviewUri = location.Uri,
                ShowReviewFlag = 1,
            };
            _ = context.Reviews.Add(row);
            _ = await context.SaveChangesAsync(ct);
            await Log(context, UpdateType.ReviewAdded, row.ReviewId, gameId, actor, ct);
            return row.ReviewId;
        }, ct);

    public Task SetVisibility(ReviewIdentification id, bool isVisible, Actor actor, CancellationToken ct)
        => contextFactory.InTransaction(async context =>
        {
            var row = await context.Reviews.SingleOrDefaultAsync(r => r.ReviewId == id, ct);
            if (row?.GameId is not { } gameId)
            {
                return false;
            }

            row.ShowReviewFlag = isVisible ? (short)1 : (short)0;
            _ = await context.SaveChangesAsync(ct);
            await Log(context, isVisible ? UpdateType.ReviewRestored : UpdateType.ReviewDeleted, id, gameId, actor, ct);
            return true;
        }, ct);

    private async Task Log(
        KogdaIgraDbContext context,
        UpdateType type,
        ReviewIdentification id,
        KogdaIgraIdentification gameId,
        Actor actor,
        CancellationToken ct)
    {
        await context.WriteUpdates([new UpdateLogRecord(type, new UpdateSubject.Review(id, gameId))], actor, clock.Now, ct);

        // Счётчик пересчитывается, а не сдвигается: так он сам исправляется после расхождений.
        await context.LockGame(gameId, ct);
        var count = await context.Reviews.CountAsync(r => r.GameId == gameId && r.ShowReviewFlag > 0, ct);
        _ = await context.Games.Where(g => g.Id == gameId)
            .ExecuteUpdateAsync(set => set.SetProperty(g => g.ReviewCount, count), ct);
    }
}
