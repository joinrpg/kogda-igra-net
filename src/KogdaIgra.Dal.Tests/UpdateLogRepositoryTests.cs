using KogdaIgra.Dal.Repositories;
using KogdaIgra.Domain.Calendar;
using KogdaIgra.Domain.Games;
using KogdaIgra.Domain.Journal;
using KogdaIgra.Domain.Reviews;
using Microsoft.EntityFrameworkCore;

namespace KogdaIgra.Dal.Tests;

/// <summary>Журнал: чтение — <c>logic/updates.php</c>, запись — <c>logic/internal_log.php</c>.</summary>
[ClassDataSource<SeededDatabase>(Shared = SharedType.PerTestSession)]
public class UpdateLogRepositoryTests(SeededDatabase db)
{
    private static readonly Actor Anonymous = new Actor.Anonymous("198.51.100.7");
    private static readonly Actor Editor = new Actor.User(new SiteUserIdentification(TestData.ModeratorUserId));

    [Test]
    public async Task HistoryIsReadWithGameCard()
    {
        db.SkipIfUnavailable();

        var lookup = await db.Games.GetCard(
            new KogdaIgraIdentification(TestData.Games.WithReviews), includeHistory: true, CancellationToken.None);

        // Свежие первыми, без ограничения в три месяца: последним — добавление игры.
        var history = ((GameLookup<GameCard>.Found)lookup).Value.History;
        await Assert.That(history[^1].Entry.Type).IsEqualTo(UpdateType.GameAdded);
        await Assert.That(history.Select(h => h.Entry.Type)).Contains(UpdateType.PhotoAdded);
        await Assert.That(history.Single(h => h.Entry.Type == UpdateType.ReviewAdded).Review)
            .IsEqualTo(new ReviewLocation.ExternalLink("https://example.com/отзыв"));
    }

    [Test]
    public async Task RepeatedEventOnlyMovesTimeOfPreviousOne()
    {
        db.SkipIfUnavailable();

        var subject = new UpdateSubject.Game(new KogdaIgraIdentification(990_001));
        var start = db.Clock.Now;
        var record = new UpdateLogRecord(UpdateType.GameDescriptionChanged, subject);

        await Write(start, Editor, record);
        await Write(start.AddMinutes(10), Editor, record);
        await Assert.That(await Read(subject.GameId)).IsEquivalentTo([(UpdateType.GameDescriptionChanged, 10)]);

        // Другой автор и прошедшие 15 минут — новые записи.
        await Write(start.AddMinutes(11), Anonymous, record);
        await Write(start.AddMinutes(30), Anonymous, record);
        await Assert.That((await Read(subject.GameId)).Count).IsEqualTo(3);

        async Task<IReadOnlyList<(UpdateType, int)>> Read(KogdaIgraIdentification id)
        {
            await using var context = db.CreateContext();
            var feed = await context.LoadFeed(context.Updates.Where(u => u.GameId == id), CancellationToken.None);
            return [.. feed.Select(f => (f.Entry.Type, (int)Math.Round((f.Entry.Timestamp - start).TotalMinutes)))];
        }
    }

    [Test]
    public async Task EventsOfOneSaveAreComparedWithEachOther()
    {
        db.SkipIfUnavailable();

        // Смена статуса с пояснением и правка описания: вторая не схлопывается с правкой, которая была до смены статуса.
        var id = new KogdaIgraIdentification(990_002);
        var changed = new UpdateLogRecord(UpdateType.GameDescriptionChanged, new UpdateSubject.Game(id));
        var status = new UpdateLogRecord(UpdateType.GameStatusChanged, new UpdateSubject.Game(id), "OK -> Отменена");

        await Write(db.Clock.Now, Editor, changed);
        await Write(db.Clock.Now, Editor, status, changed);

        await using var context = db.CreateContext();
        var feed = await context.LoadFeed(context.Updates.Where(u => u.GameId == id), CancellationToken.None);
        await Assert.That(feed.Count).IsEqualTo(3);
        await Assert.That(feed.Single(f => f.Entry.Type == UpdateType.GameStatusChanged).Entry.Message).IsEqualTo("OK -> Отменена");
    }

    /// <summary>IP пишется только у анонима и только для игр и предложенных ссылок.</summary>
    [Test]
    public async Task IpAddressIsWrittenOnlyForAnonymousGameEvents()
    {
        db.SkipIfUnavailable();

        var game = new KogdaIgraIdentification(990_003);
        var polygon = new PolygonIdentification(990_003);
        await Write(db.Clock.Now, Anonymous, new UpdateLogRecord(UpdateType.GameSuggested, new UpdateSubject.Game(game)));
        await Write(db.Clock.Now, Editor, new UpdateLogRecord(UpdateType.GameApproved, new UpdateSubject.Game(game)));
        await Write(db.Clock.Now, Anonymous, new UpdateLogRecord(UpdateType.PolygonAdded, new UpdateSubject.Polygon(polygon)));

        await using var context = db.CreateContext();
        var rows = await context.Updates.Where(u => u.GameId == game || u.PolygonId == polygon)
            .OrderBy(u => u.KiUpdateId)
            .Select(u => u.IpAddress)
            .ToListAsync();
        await Assert.That(rows).IsEquivalentTo(["198.51.100.7", null, null]);
    }

    private async Task Write(DateTimeOffset now, Actor actor, params UpdateLogRecord[] records)
    {
        await using var context = db.CreateContext();
        await context.WriteUpdates(records, actor, now, CancellationToken.None);
    }
}
