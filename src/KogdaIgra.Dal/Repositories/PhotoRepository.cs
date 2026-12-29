using KogdaIgra.Dal.Entities;
using KogdaIgra.Domain.Authors;
using KogdaIgra.Domain.Calendar;
using KogdaIgra.Domain.Journal;
using KogdaIgra.Domain.Media;
using KogdaIgra.Domain.Repositories;

namespace KogdaIgra.Dal.Repositories;

/// <summary>Фото- и видеоотчёты (<c>logic/photo.php</c>).</summary>
internal sealed class PhotoRepository(IDbContextFactory<KogdaIgraDbContext> contextFactory, CalendarClock clock) : IPhotoRepository
{
    public async Task<PhotoView?> Get(PhotoIdentification id, CancellationToken ct)
    {
        await using var context = await contextFactory.CreateDbContextAsync(ct);
        return (await context.LoadPhotos(p => p.PhotoId == id, ct)).SingleOrDefault();
    }

    public async Task<IReadOnlyList<PhotoView>> GetForGame(KogdaIgraIdentification gameId, CancellationToken ct)
    {
        await using var context = await contextFactory.CreateDbContextAsync(ct);
        return await context.LoadPhotos(p => p.GameId == gameId, ct);
    }

    public async Task<IReadOnlyList<PhotoView>> GetForAuthor(SiteUserIdentification authorId, CancellationToken ct)
    {
        await using var context = await contextFactory.CreateDbContextAsync(ct);
        return await context.LoadPhotos(p => p.AuthorId == authorId, ct);
    }

    public Task<PhotoIdentification> Add(NewPhoto photo, Actor actor, CancellationToken ct)
        => contextFactory.InTransaction(async context =>
        {
            var row = new KiPhoto { GameId = photo.GameId };
            Fill(row, photo.Author, photo.Link, photo.Comment, photo.IsModeratorChoice);
            _ = context.Photos.Add(row);
            _ = await context.SaveChangesAsync(ct);
            await Log(context, UpdateType.PhotoAdded, row, photo.GameId, actor, ct);
            return row.PhotoId;
        }, ct);

    public Task Update(Photo photo, Actor actor, CancellationToken ct)
        => contextFactory.InTransaction(async context =>
        {
            var row = await context.Photos.SingleAsync(p => p.PhotoId == photo.Id, ct);
            Fill(row, photo.Author, photo.Link, photo.Comment, photo.IsModeratorChoice);
            _ = await context.SaveChangesAsync(ct);
            await Log(context, UpdateType.PhotoChanged, row, photo.GameId, actor, ct);
            return true;
        }, ct);

    public Task Delete(PhotoIdentification id, Actor actor, CancellationToken ct)
        => contextFactory.InTransaction(async context =>
        {
            var row = await context.Photos.SingleOrDefaultAsync(p => p.PhotoId == id, ct);
            if (row?.GameId is not { } gameId)
            {
                return false;
            }

            _ = context.Photos.Remove(row);
            _ = await context.SaveChangesAsync(ct);
            await Log(context, UpdateType.PhotoDeleted, row, gameId, actor, ct);
            return true;
        }, ct);

    private static void Fill(KiPhoto row, ContentAuthor author, MediaLink link, string? comment, bool isModeratorChoice)
    {
        (row.AuthorId, row.PhotoAuthor) = LegacyMapping.FromAuthor(author);
        row.PhotoUri = link.RawUri;
        row.PhotoComment = comment ?? "";
        row.PhotoGoodFlag = isModeratorChoice ? (short)1 : (short)0;
    }

    private async Task Log(
        KogdaIgraDbContext context,
        UpdateType type,
        KiPhoto row,
        KogdaIgraIdentification gameId,
        Actor actor,
        CancellationToken ct)
    {
        var author = row.AuthorId is { } authorId
            ? await context.Users.Where(u => u.UserId == authorId).Select(u => u.Username).SingleOrDefaultAsync(ct)
            : row.PhotoAuthor;
        var message = string.IsNullOrEmpty(row.PhotoUri) ? author : $"{author}/{row.PhotoUri}";
        await context.WriteUpdates([new UpdateLogRecord(type, new UpdateSubject.Photo(row.PhotoId, gameId), message)], actor, clock.Now, ct);

        await context.LockGame(gameId, ct);
        var count = await context.Photos.CountAsync(p => p.GameId == gameId, ct);
        _ = await context.Games.Where(g => g.Id == gameId)
            .ExecuteUpdateAsync(set => set.SetProperty(g => g.PhotoCount, count), ct);
    }
}
