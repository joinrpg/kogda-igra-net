using KogdaIgra.Dal.Entities;
using KogdaIgra.Domain.Calendar;
using KogdaIgra.Domain.Games;
using KogdaIgra.Domain.Geography;
using KogdaIgra.Domain.Journal;
using KogdaIgra.Domain.Repositories;

namespace KogdaIgra.Dal.Repositories;

internal sealed class GeographyRepository(IDbContextFactory<KogdaIgraDbContext> contextFactory, CalendarClock clock) : IGeographyRepository
{
    public async Task<IReadOnlyList<MacroRegionInfo>> GetMacroRegions(CancellationToken ct) => (await Load(ct)).MacroRegions;

    public async Task<IReadOnlyList<RegionInfo>> GetRegions(CancellationToken ct) => (await Load(ct)).SelectableRegions;

    public async Task<IReadOnlyList<Polygon>> GetPolygons(CancellationToken ct) => (await Load(ct)).Polygons;

    public async Task<IReadOnlyList<GameType>> GetGameTypes(CancellationToken ct) => (await Load(ct)).GameTypes;

    public async Task<IReadOnlyList<PolygonListItem>> GetPolygonsForEditing(CancellationToken ct)
    {
        await using var context = await contextFactory.CreateDbContextAsync(ct);

        // LEFT JOIN, а не INNER, как в PHP: полигон без субрегиона надо видеть, чтобы его исправить.
        var rows = await (
                from polygon in RealPolygons(context).AsNoTracking()
                join subRegion in context.SubRegions on polygon.SubRegionId equals (long?)subRegion.SubRegionId into subRegions
                from subRegion in subRegions.DefaultIfEmpty()
                join region in context.Regions on subRegion.RegionId equals (long?)region.RegionId into regions
                from region in regions.DefaultIfEmpty()
                orderby region.RegionName, subRegion.SubRegionName, polygon.PolygonName, polygon.PolygonId
                select new { Polygon = polygon, HasGames = context.Games.Any(g => g.Polygon == polygon.PolygonId) })
            .ToListAsync(ct);

        return [.. rows.Select(r => new PolygonListItem(ReferenceBook.ToPolygon(r.Polygon), r.HasGames))];
    }

    public Task<PolygonIdentification> AddPolygon(string name, Region region, Actor actor, CancellationToken ct)
        => contextFactory.InTransaction(async context =>
        {
            var row = new KiPolygon { PolygonName = name, SubRegionId = (long)region, MetaPolygon = 0, DeletedFlag = 0 };
            _ = context.Polygons.Add(row);
            _ = await context.SaveChangesAsync(ct);
            await Log(context, UpdateType.PolygonAdded, row.PolygonId, actor, ct);
            return row.PolygonId;
        }, ct);

    public Task<bool> UpdatePolygon(PolygonIdentification id, string name, Region region, Actor actor, CancellationToken ct)
        => contextFactory.InTransaction(async context =>
        {
            if (await RealPolygons(context).SingleOrDefaultAsync(p => p.PolygonId == id, ct) is not { } row)
            {
                return false;
            }

            var wasDeleted = row.DeletedFlag is not (null or 0);
            row.PolygonName = name;
            row.SubRegionId = (long)region;
            row.DeletedFlag = 0;
            if (wasDeleted)
            {
                await Log(context, UpdateType.PolygonRestored, id, actor, ct);
            }

            await Log(context, UpdateType.PolygonRenamed, id, actor, ct);
            return true;
        }, ct);

    public Task<PolygonDeletion> DeletePolygon(PolygonIdentification id, Actor actor, CancellationToken ct)
        => contextFactory.InTransaction(async context =>
        {
            if (await RealPolygons(context).SingleOrDefaultAsync(p => p.PolygonId == id, ct) is not { } row)
            {
                return PolygonDeletion.NotFound;
            }

            if (await context.Games.AnyAsync(g => g.Polygon == id, ct))
            {
                return PolygonDeletion.HasGames;
            }

            _ = context.Polygons.Remove(row);
            await Log(context, UpdateType.PolygonDeleted, id, actor, ct);
            return PolygonDeletion.Deleted;
        }, ct);

    private static IQueryable<KiPolygon> RealPolygons(KogdaIgraDbContext context)
        => context.Polygons.Where(p => (p.MetaPolygon ?? 0) <= 0 && p.PolygonId != Polygon.UnknownId);

    /// <summary>Пишет журнал и вместе с ним сохраняет само изменение.</summary>
    private Task Log(KogdaIgraDbContext context, UpdateType type, PolygonIdentification id, Actor actor, CancellationToken ct)
        => context.WriteUpdates([new UpdateLogRecord(type, new UpdateSubject.Polygon(id))], actor, clock.Now, ct);

    private async Task<ReferenceBook> Load(CancellationToken ct)
    {
        await using var context = await contextFactory.CreateDbContextAsync(ct);
        return await ReferenceBook.Load(context, ct);
    }
}
