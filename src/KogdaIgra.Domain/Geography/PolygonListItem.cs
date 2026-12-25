namespace KogdaIgra.Domain.Geography;

/// <summary>Строка страницы «Полигоны».</summary>
/// <param name="HasGames">Есть ли на полигоне игры, в том числе удалённые: такой полигон удалять нельзя.</param>
public sealed record PolygonListItem(Polygon Polygon, bool HasGames);

/// <summary>Чем закончилось удаление полигона.</summary>
public enum PolygonDeletion
{
    Deleted,
    HasGames,
    NotFound,
}
