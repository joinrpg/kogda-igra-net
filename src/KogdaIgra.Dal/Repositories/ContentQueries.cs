using System.Linq.Expressions;
using KogdaIgra.Dal.Entities;
using KogdaIgra.Domain.Calendar;
using KogdaIgra.Domain.Media;
using KogdaIgra.Domain.Reviews;

namespace KogdaIgra.Dal.Repositories;

/// <summary>Рецензии и фото вместе с именем автора: общая часть их репозиториев и карточки игры.</summary>
internal static class ContentQueries
{
    public static async Task<IReadOnlyList<ReviewView>> LoadReviews(
        this KogdaIgraDbContext context,
        Expression<Func<KiReview, bool>> filter,
        CancellationToken ct)
    {
        var reviews = await context.Reviews.AsNoTracking()
            .Where(r => r.GameId != null)
            .Where(filter)
            .OrderBy(r => r.ReviewId)
            .Select(r => new AuthoredReview { Review = r, Username = r.Author != null ? r.Author.Username : null })
            .ToListAsync(ct);
        return [.. reviews.Select(ToReviewView)];
    }

    public static async Task<IReadOnlyList<PhotoView>> LoadPhotos(
        this KogdaIgraDbContext context,
        Expression<Func<KiPhoto, bool>> filter,
        CancellationToken ct)
    {
        var photos = await context.Photos.AsNoTracking()
            .Where(p => p.GameId != null)
            .Where(filter)
            .OrderBy(p => p.PhotoId)
            .Select(p => new AuthoredPhoto { Photo = p, Username = p.Author != null ? p.Author.Username : null })
            .ToListAsync(ct);
        return [.. photos.Select(ToPhotoView)];
    }

    public static ReviewView ToReviewView(AuthoredReview source)
    {
        var review = source.Review;
        var author = LegacyMapping.ToAuthor(review.AuthorId, review.AuthorName, source.Username);
        return new ReviewView(
            new Review(
                review.ReviewId,
                review.GameId!,
                author.Author,
                ToLocation(review),
                review.ShowReviewFlag is > 0),
            author);
    }

    public static ReviewLocation ToLocation(KiReview review)
        => ReviewLocation.FromLegacy(review.TopicId is { } topic ? checked((int)topic) : null, review.ReviewUri);

    private static PhotoView ToPhotoView(AuthoredPhoto source)
    {
        var photo = source.Photo;
        var author = LegacyMapping.ToAuthor(photo.AuthorId, photo.PhotoAuthor, source.Username);
        return new PhotoView(
            new Photo(
                photo.PhotoId,
                photo.GameId!,
                author.Author,
                MediaLink.Parse(photo.PhotoUri),
                LegacyMapping.EmptyToNull(photo.PhotoComment),
                photo.PhotoGoodFlag is > 0),
            author);
    }
}
