using KogdaIgra.Domain.Authors;
using KogdaIgra.Domain.Games;
using KogdaIgra.Domain.Journal;
using KogdaIgra.Domain.Media;
using KogdaIgra.Domain.Problems;
using KogdaIgra.Domain.Suggestions;
using KogdaIgra.Domain.Users;

namespace KogdaIgra.Domain.Tests;

public class LegacyParsingTests
{
    // normalize_link вырезает фрагменты по всей строке, а не только префикс.
    [Test]
    [Arguments("https://vk.com/club123", "club123")]
    [Arguments("vk.ru/dragon", "dragon")]
    [Arguments("dragon.livejournal.com", "dragon")]
    [Arguments("https://t.me/dragon", "dragon")]
    [Arguments("my/group", "mygroup")]
    [Arguments("   ", null)]
    public async Task SocialHandleIsNormalizedLikePhp(string input, string? expected)
        => await Assert.That(SocialHandle.Normalize(input)).IsEqualTo(expected);

    // add_uri — с расхождением (joinrpg/kogda-igra#159): PHP понимает только http://.
    [Test]
    [Arguments("http://inf.allrpg.info/events/123/")]
    [Arguments("https://inf.allrpg.info/events/123/")]
    [Arguments("inf.allrpg.info/events/123")]
    [Arguments(" 123 ")]
    public async Task AllrpgEventLinkIsRecognized(string input)
        => await Assert.That(GameSuggestionSource.Parse(input))
            .IsEqualTo(new GameSuggestionSource.AllrpgEvent(new AllrpgEventIdentification(123)));

    [Test]
    [Arguments("https://vk.com/event123")]
    [Arguments("https://inf.allrpg.info/users/123/")]
    [Arguments("0")]
    public async Task OtherInputIsKeptAsLink(string input)
        => await Assert.That(GameSuggestionSource.Parse(input)).IsEqualTo(new GameSuggestionSource.Link(input));

    [Test]
    [Arguments("https://vimeo.com/12345", typeof(MediaLink.VimeoVideo))]
    [Arguments("https://www.youtube.com/watch?v=abc", typeof(MediaLink.YouTubeVideo))]
    [Arguments("https://www.youtube.com/@channel", typeof(MediaLink.Photo))]
    [Arguments("https://photos.example.com/album", typeof(MediaLink.Photo))]
    [Arguments("", typeof(MediaLink.Photo))]
    public async Task MediaKindIsGuessedBySubstring(string uri, Type expected)
        => await Assert.That(MediaLink.Parse(uri).GetType()).IsEqualTo(expected);

    // media.php — с расхождением (joinrpg/kogda-igra#160): PHP понимает только watch?v= и берёт весь хвост.
    [Test]
    [Arguments("https://www.youtube.com/watch?v=abc")]
    [Arguments("https://www.youtube.com/watch?v=abc&t=42")]
    [Arguments("https://www.youtube.com/watch?list=x&v=abc")]
    [Arguments("https://youtu.be/abc?si=xyz")]
    [Arguments("https://www.youtube.com/embed/abc")]
    [Arguments("https://www.youtube.com/shorts/abc")]
    public async Task YouTubeIdIsRecognizedInAllForms(string uri)
        => await Assert.That(MediaLink.Parse(uri)).IsEqualTo(new MediaLink.YouTubeVideo("abc") { RawUri = uri });

    [Test]
    public async Task PhotoSelfCanEditOnlyOwnPhotos()
    {
        var me = new SiteUserIdentification(7);
        var viewer = new Viewer.SignedIn(me, [Privilege.PhotoSelf]);
        var mine = new Photo(new PhotoIdentification(1), new KogdaIgraIdentification(1), me, MediaLink.Parse(""), null, false);
        var named = mine with { Author = new AuthorName("Фотограф") };

        await Assert.That(viewer.CanEdit(mine)).IsTrue();
        await Assert.That(viewer.CanEdit(named)).IsFalse();
    }

    [Test]
    public async Task RepeatedGameEventFromSameUserIsMergedWithinWindow()
    {
        var now = new DateTimeOffset(2026, 7, 1, 12, 0, 0, TimeSpan.Zero);
        var actor = new Actor.User(new SiteUserIdentification(7));
        var subject = new UpdateSubject.Game(new KogdaIgraIdentification(1));
        var last = new UpdateLogEntry(
            new UpdateLogEntryIdentification(1), UpdateType.GameDescriptionChanged, actor, now.AddMinutes(-10), subject, null);
        var record = new UpdateLogRecord(UpdateType.GameDescriptionChanged, subject);

        await Assert.That(UpdateLogPolicy.ShouldMergeInto(last, record, actor, now)).IsTrue();
        await Assert.That(UpdateLogPolicy.ShouldMergeInto(last, record, actor, now.AddMinutes(10))).IsFalse();
        await Assert.That(UpdateLogPolicy.ShouldMergeInto(last, record with { Message = "OK -> Прошла" }, actor, now)).IsFalse();
    }

    [Test]
    public async Task CancelledGameWithoutEmailIsStillInNoEmailQueue()
    {
        var game = TestGames.Create() with
        {
            Description = TestGames.Description with { Email = null, PlayersCount = null },
            Editorial = TestGames.Editorial with { Status = GameStatus.Cancelled },
        };

        var problems = GameProblemDetector.Detect(game, Geography.PolygonKind.Real, TestGames.Today).ToList();

        await Assert.That(problems).IsEquivalentTo([GameProblem.NoEmail]);
    }

    [Test]
    public async Task UnpublishedGamesHaveNoProblems()
    {
        var game = TestGames.Create(GameModeration.Pending);

        await Assert.That(GameProblemDetector.Detect(game, Geography.PolygonKind.Meta, TestGames.Today)).IsEmpty();
    }
}
