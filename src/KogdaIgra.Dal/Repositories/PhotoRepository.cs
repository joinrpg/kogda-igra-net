using KogdaIgra.Domain.Calendar;
using KogdaIgra.Domain.Media;
using KogdaIgra.Domain.Repositories;

namespace KogdaIgra.Dal.Repositories;

/// <summary>Фото- и видеоотчёты: чтение (<c>logic/photo.php</c>).</summary>
internal sealed class PhotoRepository(IDbContextFactory<KogdaIgraDbContext> contextFactory) : IPhotoRepository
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

    // Запись — вместе с журналом, во второй фазе (#95).
    public Task<PhotoIdentification> Save(Photo photo, CancellationToken ct) => throw new NotImplementedException();

    public Task Delete(PhotoIdentification id, CancellationToken ct) => throw new NotImplementedException();
}
