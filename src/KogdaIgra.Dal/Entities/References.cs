namespace KogdaIgra.Dal.Entities;

// Справочники. Таблицы ki_status, ki_update_types и privs не отображаются: в домене это перечисления
// с правилами в коде (GameStatus, UpdateType, Privilege), их id совпадают со значениями.

/// <summary>Строка <c>ki_game_types</c>.</summary>
[Table("ki_game_types")]
internal class KiGameType
{
    [Column("game_type_id")]
    public GameTypeIdentification GameTypeId { get; set; } = null!;

    [Column("game_type_name")]
    public string? GameTypeName { get; set; }

    [Column("show_all_regions")]
    public short? ShowAllRegions { get; set; }

    /// <summary>CSS-класс; в домен не переносится — забота Portal.</summary>
    [Column("game_type_style")]
    public string? GameTypeStyle { get; set; }

    [Column("game_type_real_game")]
    public short? GameTypeRealGame { get; set; }
}

/// <summary>Строка <c>ki_polygons</c>.</summary>
[Table("ki_polygons")]
internal class KiPolygon
{
    [Column("polygon_id")]
    public PolygonIdentification PolygonId { get; set; } = null!;

    [Column("polygon_name")]
    public string? PolygonName { get; set; }

    [Column("sub_region_id")]
    public long? SubRegionId { get; set; }

    [Column("meta_polygon")]
    public long? MetaPolygon { get; set; }

    /// <summary>Не переносится в домен: PHP удаляет полигон <c>DELETE</c>-ом, в проде флаг всегда 0.</summary>
    [Column("deleted_flag")]
    public short? DeletedFlag { get; set; }
}

/// <summary>Строка <c>ki_regions</c> — макрорегион. <c>region_id = 1</c> — псевдорегион «Все игры».</summary>
[Table("ki_regions")]
internal class KiRegion
{
    [Column("region_id")]
    public int RegionId { get; set; }

    [Column("region_name")]
    public string? RegionName { get; set; }

    [Column("region_code")]
    public string? RegionCode { get; set; }

    [Column("region_experimental")]
    public short? RegionExperimental { get; set; }
}

/// <summary>Строка <c>ki_sub_regions</c> — субрегион.</summary>
[Table("ki_sub_regions")]
internal class KiSubRegion
{
    [Column("sub_region_id")]
    public long SubRegionId { get; set; }

    [Column("sub_region_name")]
    public string? SubRegionName { get; set; }

    [Column("sub_region_disp_name")]
    public string? SubRegionDispName { get; set; }

    /// <summary>Не читается: принадлежность макрорегиону берётся из <see cref="RegionMapping"/>.</summary>
    [Column("region_id")]
    public long? RegionId { get; set; }
}
