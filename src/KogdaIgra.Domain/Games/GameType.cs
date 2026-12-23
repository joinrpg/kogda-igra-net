namespace KogdaIgra.Domain.Games;

/// <summary>Тип игры (<c>ki_game_types</c>): полевая, городская, конвент…</summary>
/// <remarks>
/// Справочник, а не перечисление: правится данными (последним добавили «Фестиваль»), код завязан
/// только на конвент. Сравни со статусом — <see cref="GameStatus"/>.
/// </remarks>
/// <param name="Name">
/// <c>game_type_name</c>, простой текст. Сейчас в данных встречается HTML (<c>На&amp;nbsp;турбазе</c>):
/// его разовой чисткой данных (прод и сид compat-тестов) заменят на неразрывный пробел U+00A0 (вопрос 30),
/// раскодировать в UI не нужно.
/// </param>
/// <param name="ShowInAllRegions"><c>show_all_regions</c>. Выбирается из БД, но PHP-кодом не используется.</param>
/// <param name="IsRealGame"><c>game_type_real_game</c>: считается «настоящей игрой» в статистике.</param>
public sealed record GameType(GameTypeIdentification Id, string Name, bool ShowInAllRegions, bool IsRealGame)
{
    /// <summary>«Конвент» — фильтр «только конвенты» в календаре (<c>kg.type = 5</c>).</summary>
    public static GameTypeIdentification ConventionId { get; } = new(5);

    public bool IsConvention => Id == ConventionId;
}
