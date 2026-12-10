namespace KogdaIgra.Domain.Games;

/// <summary>
/// Результат поиска записи об игре по id: сама игра (или её read-модель), редирект слитой записи или ничего.
/// </summary>
/// <remarks>
/// <para>
/// Слитая запись — не <see cref="Game"/>: <c>do_game_merge</c> переносит в основную игру все даты дубликата,
/// и от записи остаются только <c>redirect_id</c> и пустые поля. Поэтому редирект — отдельный вариант
/// поиска, а не состояние модерации игры.
/// </para>
/// <para>
/// <see cref="NotFound"/> — и для несуществующего id, и для записи без дат (в проде на 2026-12-10 — 48
/// удалённых игр): PHP выбирает игру только вместе с датой <c>order = 0</c> и таких записей не видит нигде.
/// </para>
/// <para>
/// Расхождение с PHP: там из-за того же условия на дату не находится и слитая запись, так что редирект
/// со страницы игры не срабатывает никогда
/// (<see href="https://github.com/joinrpg/kogda-igra/issues/163">joinrpg/kogda-igra#163</see>).
/// </para>
/// </remarks>
public closed record GameLookup<T>
{
    public sealed record Found(T Value) : GameLookup<T>;

    /// <summary>Запись слита с другой игрой (<c>redirect_id</c>).</summary>
    public sealed record Redirect(KogdaIgraIdentification Target) : GameLookup<T>;

    public sealed record NotFound : GameLookup<T>;
}
