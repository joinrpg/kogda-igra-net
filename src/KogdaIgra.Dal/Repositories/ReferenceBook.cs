using System.Collections.Frozen;
using KogdaIgra.Domain.Calendar;
using KogdaIgra.Domain.Games;
using KogdaIgra.Domain.Geography;

namespace KogdaIgra.Dal.Repositories;

/// <summary>
/// Справочники, загруженные целиком: типы игр, полигоны, регионы. Таблицы маленькие, поэтому read-модели
/// игр собираются в памяти, а не через четыре <c>JOIN</c> в каждом запросе (как в <c>_get_games</c>).
/// </summary>
internal sealed class ReferenceBook
{
    /// <summary>Псевдорегион «Все игры» в <c>ki_regions</c> — строка меню, а не место.</summary>
    private const int AllGamesPseudoRegionId = 1;

    private ReferenceBook(
        IReadOnlyList<MacroRegionInfo> macroRegions,
        IReadOnlyList<RegionInfo> regions,
        IReadOnlyList<Polygon> polygons,
        IReadOnlyList<GameType> gameTypes)
    {
        MacroRegions = macroRegions;
        Regions = regions;
        Polygons = polygons;
        GameTypes = gameTypes;
        macroRegionsById = macroRegions.ToFrozenDictionary(r => r.Id);
        regionsById = regions.ToFrozenDictionary(r => r.Id);
        polygonsById = polygons.ToFrozenDictionary(p => p.Id);
        gameTypesById = gameTypes.ToFrozenDictionary(t => t.Id);
    }

    private readonly FrozenDictionary<MacroRegion, MacroRegionInfo> macroRegionsById;
    private readonly FrozenDictionary<Region, RegionInfo> regionsById;
    private readonly FrozenDictionary<PolygonIdentification, Polygon> polygonsById;
    private readonly FrozenDictionary<GameTypeIdentification, GameType> gameTypesById;

    public IReadOnlyList<MacroRegionInfo> MacroRegions { get; }

    public IReadOnlyList<RegionInfo> Regions { get; }

    /// <summary>
    /// Субрегионы для выпадающих списков: без тех, чьего макрорегиона нет в <c>ki_regions</c> (Казахстан, вопрос 7).
    /// </summary>
    public IReadOnlyList<RegionInfo> SelectableRegions => [.. Regions.Where(r => macroRegionsById.ContainsKey(r.MacroRegion))];

    public IReadOnlyList<Polygon> Polygons { get; }

    public IReadOnlyList<GameType> GameTypes { get; }

    public static async Task<ReferenceBook> Load(KogdaIgraDbContext context, CancellationToken ct)
    {
        var macroRegions = await context.Regions.AsNoTracking()
            .Where(r => r.RegionId != AllGamesPseudoRegionId)
            .OrderBy(r => r.RegionId)
            .ToListAsync(ct);

        var subRegions = await (
                from subRegion in context.SubRegions.AsNoTracking()
                join region in context.Regions on subRegion.RegionId equals (long?)region.RegionId into regions
                from region in regions.DefaultIfEmpty()
                orderby region.RegionName, subRegion.SubRegionName, subRegion.SubRegionId
                select subRegion)
            .ToListAsync(ct);
        var polygons = await context.Polygons.AsNoTracking().OrderBy(p => p.PolygonName).ToListAsync(ct);
        var gameTypes = await context.GameTypes.AsNoTracking().OrderBy(t => t.GameTypeId).ToListAsync(ct);

        return new ReferenceBook(
            [.. macroRegions.Select(ToMacroRegion)],
            [.. subRegions.Select(r => new RegionInfo(
                LegacyMapping.ToRegion(r.SubRegionId, "ki_sub_regions"),
                r.SubRegionName ?? "",
                r.SubRegionDispName ?? ""))],
            ToPolygons(polygons),
            [.. gameTypes.Select(t => new GameType(
                t.GameTypeId,
                t.GameTypeName ?? "",
                t.ShowAllRegions is > 0,
                t.GameTypeRealGame is > 0))]);
    }

    /// <summary>
    /// Полигоны. Ни один не пропускается: полигон без субрегиона из справочника (<c>sub_region_id</c> 0 или <c>NULL</c>)
    /// читается с <see cref="Polygon.Region"/> = <see langword="null"/>, иначе игры на нём выпали бы из списков.
    /// </summary>
    /// <remarks>
    /// «Неизвестен» (<see cref="Polygon.UnknownId"/>) — особо: всегда заглушка без региона, а если его строки в БД
    /// нет — подставляется <see cref="Polygon.Unknown"/>, чтобы игры по умолчанию не пропали.
    /// </remarks>
    private static List<Polygon> ToPolygons(IEnumerable<Entities.KiPolygon> rows)
    {
        var polygons = rows
            .Select(ToPolygon)
            .ToList();

        if (!polygons.Any(p => p.IsUnknown))
        {
            polygons.Insert(0, Polygon.Unknown);
        }

        return polygons;
    }

    public static Polygon ToPolygon(Entities.KiPolygon row)
        => row.PolygonId == Polygon.UnknownId
            ? new Polygon(row.PolygonId, row.PolygonName ?? Polygon.Unknown.Name, null, PolygonKind.Meta)
            : new Polygon(
                row.PolygonId,
                row.PolygonName ?? "",
                ToPolygonRegion(row),
                row.MetaPolygon is > 0 ? PolygonKind.Meta : PolygonKind.Real);

    /// <summary>
    /// Субрегион полигона: 0 и <c>NULL</c> — «не задан» (значение по умолчанию в схеме, <c>intval</c> в
    /// <c>do_polygon_update</c>); любой другой id обязан быть в справочнике пакета.
    /// </summary>
    private static Region? ToPolygonRegion(Entities.KiPolygon polygon)
        => polygon.SubRegionId is null or 0
            ? null
            : LegacyMapping.ToRegion(polygon.SubRegionId, $"Полигон {polygon.PolygonId.Value}");

    private static MacroRegionInfo ToMacroRegion(Entities.KiRegion region)
    {
        var id = (MacroRegion)region.RegionId;
        if (!Enum.IsDefined(id))
        {
            throw new InvalidDataException($"ki_regions: макрорегиона {region.RegionId} нет в справочнике MacroRegion");
        }

        return new MacroRegionInfo(id, region.RegionName ?? "", region.RegionCode ?? "", region.RegionExperimental is > 0);
    }

    /// <summary>
    /// Справочные записи игры. <see langword="null"/>, если какой-то нет: PHP присоединяет справочники
    /// <c>INNER JOIN</c>-ом, и такая игра не показывается ни в одном списке.
    /// </summary>
    public GameReferences? Resolve(GameDescription description)
        => gameTypesById.TryGetValue(description.TypeId, out var type)
            && polygonsById.TryGetValue(description.PolygonId, out var polygon)
            && regionsById.TryGetValue(description.Region, out var region)
            && macroRegionsById.TryGetValue(region.MacroRegion, out var macroRegion)
                ? new GameReferences(type, polygon, region, macroRegion)
                : null;

    /// <summary>
    /// Субрегионы, игры которых попадают под фильтр (<c>get_region_condition</c>): общий календарь —
    /// все, кроме экспериментальных макрорегионов; один макрорегион — его субрегионы.
    /// </summary>
    public IReadOnlyList<long> SubRegionIdsMatching(RegionFilter filter)
        => [.. Regions.Where(r => macroRegionsById.TryGetValue(r.MacroRegion, out var macro) && filter.Matches(macro))
            .Select(r => (long)r.Id)];
}
