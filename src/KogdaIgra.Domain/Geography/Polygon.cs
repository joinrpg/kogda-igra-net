namespace KogdaIgra.Domain.Geography;

/// <summary>Полигон — место проведения игры (<c>ki_polygons</c>).</summary>
/// <param name="Kind"><c>meta_polygon</c>: настоящее место или заглушка.</param>
/// <remarks>
/// <c>deleted_flag</c> не переносится: PHP удаляет полигон <c>DELETE</c>-ом, и в проде у всех полигонов флаг 0.
/// </remarks>
public sealed record Polygon(
    PolygonIdentification Id,
    string Name,
    SubRegionIdentification SubRegionId,
    PolygonKind Kind);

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
