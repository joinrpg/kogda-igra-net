namespace KogdaIgra.Domain.Geography;

// Номера регионов — перечисления из PrimitiveTypes, общие с joinrpg.ru и KogdaIgraClient:
// Region — субрегион (ki_sub_regions.sub_region_id), MacroRegion — регион (ki_regions.region_id).
// Записи ниже добавляют к номеру то, что живёт в БД КогдаИгры: названия, адрес страницы, флаги.

/// <summary>
/// Макрорегион календаря — крупная зона со своей страницей (<c>ki_regions</c>): «Северо-Запад» → <c>/spb/</c>.
/// </summary>
/// <param name="Code">Сегмент адреса (<c>region_code</c>).</param>
/// <param name="IsExperimental">
/// <c>region_experimental</c>: игры региона не попадают в общий календарь («все регионы»), только на свою страницу.
/// </param>
/// <remarks>
/// Псевдорегион «Все игры» (<c>region_id = 1</c>) — строка-заглушка для меню, а не место на карте; в домен
/// не читается, его роль играет <see cref="RegionFilter.All"/>.
/// </remarks>
public sealed record MacroRegionInfo(MacroRegion Id, string Name, string Code, bool IsExperimental);

/// <summary>
/// Субрегион — субъект РФ или страна (<c>ki_sub_regions</c>). Игра и полигон привязаны к нему, макрорегион
/// выводится по справочнику пакета (<see cref="RegionMapping.ToMacroRegion"/>).
/// </summary>
/// <param name="ShortName">Короткое имя для колонки календаря (<c>sub_region_disp_name</c>): «СПб», «Мск».</param>
public sealed record RegionInfo(Region Id, string Name, string ShortName)
{
    public MacroRegion MacroRegion => Id.ToMacroRegion();
}

/// <summary>
/// Какие регионы показывать в календаре (<c>get_region_condition</c>).
/// </summary>
public closed record RegionFilter
{
    /// <summary>Общий календарь (<c>region = 0</c>): все регионы, кроме экспериментальных.</summary>
    public sealed record AllRegions : RegionFilter;

    /// <summary>Один макрорегион, включая экспериментальный.</summary>
    public sealed record SingleRegion(MacroRegion MacroRegion) : RegionFilter;

    public static RegionFilter All { get; } = new AllRegions();

    public bool Matches(MacroRegionInfo region) => this switch
    {
        AllRegions => !region.IsExperimental,
        SingleRegion single => single.MacroRegion == region.Id,
    };
}
