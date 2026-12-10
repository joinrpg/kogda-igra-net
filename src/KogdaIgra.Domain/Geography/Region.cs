namespace KogdaIgra.Domain.Geography;

/// <summary>
/// Регион календаря — крупная зона со своей страницей (<c>ki_regions</c>): «Северо-Запад» → <c>/spb/</c>.
/// </summary>
/// <param name="Code">Сегмент адреса (<c>region_code</c>). Пустой у псевдорегиона «Все игры».</param>
/// <param name="IsExperimental">
/// <c>region_experimental</c>: игры региона не попадают в общий календарь («все регионы»), только на свою страницу.
/// </param>
public sealed record Region(RegionIdentification Id, string Name, string Code, bool IsExperimental)
{
    /// <summary>
    /// Псевдорегион «Все игры» (<c>region_id = 1</c>, пустой код). Субрегионов у него нет;
    /// это строка-заглушка для меню, а не место на карте.
    /// </summary>
    public static RegionIdentification AllGamesPseudoRegionId { get; } = new(1);

    public bool IsPseudoRegion => Id == AllGamesPseudoRegionId;
}

/// <summary>
/// Субрегион — субъект РФ или страна (<c>ki_sub_regions</c>). Игра и полигон привязаны к субрегиону,
/// регион выводится из него.
/// </summary>
/// <param name="ShortName">Короткое имя для колонки календаря (<c>sub_region_disp_name</c>): «СПб», «Мск».</param>
public sealed record SubRegion(SubRegionIdentification Id, string Name, string ShortName, RegionIdentification RegionId);

/// <summary>
/// Какие регионы показывать в календаре (<c>get_region_condition</c>).
/// </summary>
public closed record RegionFilter
{
    /// <summary>Общий календарь (<c>region = 0</c>): все регионы, кроме экспериментальных.</summary>
    public sealed record AllRegions : RegionFilter;

    /// <summary>Один регион, включая экспериментальный.</summary>
    public sealed record SingleRegion(RegionIdentification RegionId) : RegionFilter;

    public static RegionFilter All { get; } = new AllRegions();

    public bool Matches(Region region) => this switch
    {
        AllRegions => !region.IsExperimental,
        SingleRegion single => single.RegionId == region.Id,
    };
}
