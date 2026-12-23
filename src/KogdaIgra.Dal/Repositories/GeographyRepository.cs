using KogdaIgra.Domain.Games;
using KogdaIgra.Domain.Geography;
using KogdaIgra.Domain.Journal;
using KogdaIgra.Domain.Repositories;

namespace KogdaIgra.Dal.Repositories;

internal sealed class GeographyRepository(IDbContextFactory<KogdaIgraDbContext> contextFactory) : IGeographyRepository
{
    public async Task<IReadOnlyList<MacroRegionInfo>> GetMacroRegions(CancellationToken ct) => (await Load(ct)).MacroRegions;

    public async Task<IReadOnlyList<RegionInfo>> GetRegions(CancellationToken ct) => (await Load(ct)).Regions;

    public async Task<IReadOnlyList<Polygon>> GetPolygons(CancellationToken ct) => (await Load(ct)).Polygons;

    public async Task<IReadOnlyList<GameType>> GetGameTypes(CancellationToken ct) => (await Load(ct)).GameTypes;

    // Запись полигонов идёт вместе с журналом — следующим шагом Dal.
    public Task<PolygonIdentification> SavePolygon(Polygon polygon, IReadOnlyList<UpdateLogRecord> events, CancellationToken ct)
        => throw new NotImplementedException();

    public Task DeletePolygon(PolygonIdentification id, UpdateLogRecord @event, CancellationToken ct)
        => throw new NotImplementedException();

    private async Task<ReferenceBook> Load(CancellationToken ct)
    {
        await using var context = await contextFactory.CreateDbContextAsync(ct);
        return await ReferenceBook.Load(context, ct);
    }
}
