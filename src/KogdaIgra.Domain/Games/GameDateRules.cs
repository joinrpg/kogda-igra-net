namespace KogdaIgra.Domain.Games;

/// <summary>
/// Даты проведения игры — <see cref="DateRange"/> из PrimitiveTypes: строка <c>ki_game_date</c> хранит
/// начало (<c>begin</c>) и длительность в днях (<c>time</c>), однодневная игра — 1. Здесь только правила
/// КогдаИгры поверх общего типа.
/// </summary>
/// <remarks>
/// <para>
/// «Игра прошла» — <see cref="DateRange.HasEnded"/>, со следующего дня после окончания. Единое правило для
/// календаря («Прошла?»), очереди <c>passed</c> и страницы игры. Расхождение с PHP: там календарь
/// (<c>GameDate::is_passed</c>) считает игру прошедшей уже с полуночи последнего дня, а очередь — со
/// следующего дня (<see href="https://github.com/joinrpg/kogda-igra/issues/158">joinrpg/kogda-igra#158</see>).
/// </para>
/// <para>
/// Пересечение дат (<c>get_intersections</c>) — <see cref="DateRange.Overlaps"/>, только общие дни.
/// Расхождение с PHP: там SQL сравнивает с <c>begin + time</c>, днём <b>после</b> окончания, и игра,
/// начинающаяся назавтра после другой, тоже «пересекается» (тот же #158).
/// </para>
/// </remarks>
public static class GameDateRules
{
    extension(DateRange)
    {
        /// <summary>
        /// Даты с формы: <c>do_movedate</c> поднимает длительность меньше единицы до единицы.
        /// </summary>
        /// <remarks>
        /// Тем же правилом Dal читает <c>time = 0</c> — в проде их 875
        /// (<see href="https://github.com/joinrpg/kogda-igra/issues/161">joinrpg/kogda-igra#161</see>).
        /// </remarks>
        public static DateRange FromUserInput(DateOnly start, int durationDays)
            => DateRange.FromDuration(start, Math.Max(1, durationDays));
    }
}
