using KogdaIgra.Domain.Media;

namespace KogdaIgra.Dal.Tests;

/// <summary>Рецензии и фото: <c>logic/review.php</c> и <c>logic/photo.php</c>.</summary>
[ClassDataSource<SeededDatabase>(Shared = SharedType.PerTestSession)]
public class ContentRepositoryTests(SeededDatabase db)
{
    private static readonly KogdaIgraIdentification GameId = new(TestData.Games.WithReviews);

    private static readonly SiteUserIdentification AuthorId = new(TestData.ModeratorUserId);

    [Test]
    [Arguments(false, 2)]
    [Arguments(true, 3)]
    public async Task HiddenReviewsAreReturnedOnlyOnRequest(bool includeHidden, int expectedCount)
    {
        db.SkipIfUnavailable();

        var reviews = await db.Reviews.GetForGame(GameId, includeHidden, CancellationToken.None);

        await Assert.That(reviews.Count).IsEqualTo(expectedCount);
        await Assert.That(reviews.Any(r => r.Author.DisplayName == TestData.HiddenReviewAuthor)).IsEqualTo(includeHidden);
    }

    [Test]
    public async Task PhotosOfGameKeepOrderOfAdding()
    {
        db.SkipIfUnavailable();

        var photos = await db.Photos.GetForGame(GameId, CancellationToken.None);

        await Assert.That(string.Join(",", photos.Select(p => p.Photo.Id.Value))).IsEqualTo("9601,9602,9603");
    }

    [Test]
    public async Task PhotoIsFoundByAuthorAndById()
    {
        db.SkipIfUnavailable();

        var byAuthor = (await db.Photos.GetForAuthor(AuthorId, CancellationToken.None)).Single();
        var byId = await db.Photos.Get(new PhotoIdentification(9603), CancellationToken.None);

        await Assert.That(byAuthor).IsEqualTo(byId);
        await Assert.That(byAuthor.Photo.Link).IsTypeOf<MediaLink.Photo>();
        await Assert.That(byAuthor.Author.DisplayName).IsEqualTo(TestData.ModeratorUserName);
    }

    [Test]
    public async Task UnknownPhotoIsNull()
    {
        db.SkipIfUnavailable();

        await Assert.That(await db.Photos.Get(new PhotoIdentification(999999), CancellationToken.None)).IsNull();
    }

    [Test]
    public async Task AuthorWithoutReviewsHasEmptyList()
    {
        db.SkipIfUnavailable();

        await Assert.That(await db.Reviews.GetForAuthor(AuthorId, CancellationToken.None)).IsEmpty();
    }
}
