namespace KogdaIgra.Domain.Geography;

/// <summary>Полигон — место проведения игры (<c>ki_polygons</c>).</summary>
/// <param name="Region">
/// Субрегион полигона. <see langword="null"/> — у заглушки «Неизвестен» (<see cref="UnknownId"/>) всегда: место не
/// выбрано, региона у него нет; у прочих — если в БД субрегион не задан (<c>sub_region_id</c> 0 или <c>NULL</c>:
/// значение по умолчанию в схеме, <c>intval</c> в <c>do_polygon_update</c>). Регион игры от полигона не зависит —
/// он свой, <see cref="Games.GameDescription.Region"/>.
/// </param>
/// <param name="Kind"><c>meta_polygon</c>: настоящее место или заглушка.</param>
/// <remarks>
/// <c>deleted_flag</c> не переносится: PHP удаляет полигон <c>DELETE</c>-ом, и в проде у всех полигонов флаг 0.
/// </remarks>
public sealed record Polygon(
    PolygonIdentification Id,
    string Name,
    Region? Region,
    PolygonKind Kind)
{
    /// <summary>
    /// Мета-полигон 0 «Неизвестен» — значение по умолчанию у новых игр (в проде у 1 947 игр). Обрабатывается особо:
    /// хранилище не теряет его никогда, даже если строки в <c>ki_polygons</c> нет или субрегион у неё битый.
    /// </summary>
    public static PolygonIdentification UnknownId { get; } = new(0);

    /// <summary>Заглушка «Неизвестен», когда в БД её строки нет.</summary>
    public static Polygon Unknown { get; } = new(UnknownId, "Неизвестен", null, PolygonKind.Meta);

    public bool IsUnknown => Id == UnknownId;
}

public enum PolygonKind
{
    /// <summary>Конкретное место.</summary>
    Real = 0,

    /// <summary>
    /// Мета-полигон: заглушка. Игра на нём попадает в очередь «нет полигона»; в выпадающем списке формы
    /// мета-полигоны идут первыми; на странице «Полигоны» их не видно. В проде их два: 0 «Неизвестен»
    /// (значение по умолчанию у новых игр) и 29 «Выбран».
    /// </summary>
    Meta = 1,
}
