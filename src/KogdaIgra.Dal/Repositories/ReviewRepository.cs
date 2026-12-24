using KogdaIgra.Domain.Calendar;
using KogdaIgra.Domain.Repositories;
using KogdaIgra.Domain.Reviews;

namespace KogdaIgra.Dal.Repositories;

/// <summary>Рецензии: чтение (<c>logic/review.php</c>).</summary>
internal sealed class ReviewRepository(IDbContextFactory<KogdaIgraDbContext> contextFactory) : IReviewRepository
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

    // Запись — вместе с журналом, во второй фазе (#95).
    public Task<ReviewIdentification> Add(Review review, CancellationToken ct) => throw new NotImplementedException();

    public Task SetVisibility(ReviewIdentification id, bool isVisible, CancellationToken ct) => throw new NotImplementedException();
}
