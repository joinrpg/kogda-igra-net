using KogdaIgra.Dal.Repositories;
using KogdaIgra.Domain.Authors;
using KogdaIgra.Domain.Journal;
using KogdaIgra.Domain.Media;
using KogdaIgra.Domain.Reviews;
using Microsoft.EntityFrameworkCore;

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

    /// <summary>Удаление проверяется только здесь: в PHP оно не работает (kogda-igra#153).</summary>
    [Test]
    public async Task DeletedPhotoIsRemovedCountedAndLogged()
    {
        db.SkipIfUnavailable();

        var gameId = await AddGame(951);
        var photo = new NewPhoto(gameId, new AuthorName("Автор"), MediaLink.Parse("https://example.com/1"), null, false);
        var first = await db.Photos.Add(photo, Editor, CancellationToken.None);
        _ = await db.Photos.Add(photo with { Author = AnotherAuthorId }, Editor, CancellationToken.None);
        await db.Photos.Delete(first, Editor, CancellationToken.None);

        await Assert.That((await db.Photos.GetForGame(gameId, CancellationToken.None)).Single().Author.DisplayName)
            .IsEqualTo(TestData.PlainUserName);
        await using var context = db.CreateContext();
        await Assert.That(await context.Games.Where(g => g.Id == gameId).Select(g => g.PhotoCount).SingleAsync()).IsEqualTo(1);
        var log = await context.LoadFeed(context.Updates.Where(u => u.PhotoId == first), CancellationToken.None);
        await Assert.That(string.Join('|', log.Select(l => $"{l.Entry.Type}:{l.Entry.Message}")))
            .IsEqualTo("PhotoDeleted:Автор/https://example.com/1|PhotoAdded:Автор/https://example.com/1");
    }

    [Test]
    public async Task ReviewIsHiddenAndRestoredWithCounterAndLog()
    {
        db.SkipIfUnavailable();

        var gameId = await AddGame(952);
        var id = await db.Reviews.Add(gameId, AnotherAuthorId, new ReviewLocation.ExternalLink("https://example.com/r"), Editor, CancellationToken.None);
        await Assert.That(await GetCount()).IsEqualTo(1);
        await db.Reviews.SetVisibility(id, isVisible: false, Editor, CancellationToken.None);
        await Assert.That(await GetCount()).IsEqualTo(0);
        await db.Reviews.SetVisibility(id, isVisible: true, Editor, CancellationToken.None);
        await Assert.That(await GetCount()).IsEqualTo(1);

        await using var context = db.CreateContext();
        var log = await context.LoadFeed(context.Updates.Where(u => u.ReviewId == id), CancellationToken.None);
        await Assert.That(string.Join('|', log.Select(l => l.Entry.Type))).IsEqualTo("ReviewRestored|ReviewDeleted|ReviewAdded");

        async Task<long?> GetCount()
        {
            await using var counterContext = db.CreateContext();
            return await counterContext.Games.Where(g => g.Id == gameId).Select(g => g.ReviewCount).SingleAsync();
        }
    }

    private static readonly Actor Editor = new Actor.User(AuthorId);

    /// <summary>Не <see cref="AuthorId"/>: сколько у того рецензий и фото, проверяют соседние тесты.</summary>
    private static readonly SiteUserIdentification AnotherAuthorId = new(TestData.PlainUserId);

    /// <summary>Игра без дат: в чужие списки она не попадает.</summary>
    private async Task<KogdaIgraIdentification> AddGame(int id)
    {
        await using var context = db.CreateContext();
        _ = await context.Database.ExecuteSqlAsync(
            $"INSERT INTO ki_games (id, name, type, polygon, sub_region_id, deleted_flag) VALUES ({id}, 'Для рецензий и фото', 1, 900, 3, 0)");
        return new KogdaIgraIdentification(id);
    }
}
