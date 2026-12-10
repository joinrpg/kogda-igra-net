namespace KogdaIgra.Domain.Games;

/// <summary>
/// Даты проведения игры: строка <c>ki_game_date</c> без привязки к порядку.
/// </summary>
/// <param name="Start">Первый день (<c>begin</c>).</param>
/// <param name="DurationDays">Длительность в днях, считая с единицы (<c>time</c>): однодневная игра — 1.</param>
/// <remarks>
/// В проде у 875 дат <c>time = 0</c> (PHP показывает конец на день раньше начала). Dal читает их как 1,
/// так же как <see cref="FromUserInput"/>; исправление данных —
/// <see href="https://github.com/joinrpg/kogda-igra/issues/161">joinrpg/kogda-igra#161</see>.
/// </remarks>
public sealed record GameDate(DateOnly Start, int DurationDays)
{
    public int DurationDays { get; } = DurationDays >= 1
        ? DurationDays
        : throw new ArgumentOutOfRangeException(nameof(DurationDays), DurationDays, "Игра длится хотя бы один день");

    /// <summary>
    /// Конструктор для ввода с формы: <c>do_movedate</c> поднимает длительность меньше единицы до единицы.
    /// </summary>
    public static GameDate FromUserInput(DateOnly start, int durationDays) => new(start, Math.Max(1, durationDays));

    /// <summary>Последний день игры включительно.</summary>
    public DateOnly End => Start.AddDays(DurationDays - 1);

    public int Year => Start.Year;

    public bool IsSingleDay => DurationDays == 1;

    /// <summary>
    /// «Игра прошла»: закончился её последний день. Единое правило для календаря («Прошла?»), очереди
    /// <c>passed</c> и страницы игры.
    /// </summary>
    /// <remarks>
    /// Расхождение с PHP: там календарь (<c>GameDate::is_passed</c>) считает игру прошедшей уже с полуночи
    /// последнего дня, а очередь — со следующего дня
    /// (<see href="https://github.com/joinrpg/kogda-igra/issues/158">joinrpg/kogda-igra#158</see>).
    /// </remarks>
    public bool IsOver(DateOnly today) => End < today;

    /// <summary>Игра ещё не началась (<c>begin &gt; NOW()</c>).</summary>
    public bool IsInFuture(DateOnly today) => Start > today;

    /// <summary>
    /// Пересечение дат (<c>get_intersections</c>: список на странице игры и в письме мастерам).
    /// </summary>
    /// <remarks>
    /// Расхождение с PHP: там SQL сравнивает с <c>begin + time</c>, то есть с днём <b>после</b> окончания, и
    /// игра, начинающаяся назавтра после другой, тоже «пересекается»
    /// (<see href="https://github.com/joinrpg/kogda-igra/issues/158">joinrpg/kogda-igra#158</see>).
    /// </remarks>
    public bool Overlaps(GameDate other) => Start <= other.End && other.Start <= End;
}
