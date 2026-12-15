using System.Collections.Immutable;

namespace KogdaIgra.Domain.Games;

/// <summary>
/// Все даты игры: текущая и история переносов. В БД — строки <c>ki_game_date</c> с полем <c>order</c>:
/// <c>0</c> — текущая дата, <c>1..n</c> — прежние, от самой свежей к самой старой.
/// </summary>
/// <remarks>
/// <para>
/// Операции не мутируют, а возвращают новое расписание: PHP делает то же самое серией
/// <c>UPDATE ... SET "order" = "order" + 1</c>, здесь это просто сдвиг массива. Репозиторий
/// сохраняет расписание целиком.
/// </para>
/// <para>
/// Инвариант — хотя бы одна дата. Игры без строки <c>order = 0</c> PHP не показывает нигде
/// (<c>INNER JOIN</c> в <c>get_game_for_edit</c>), поэтому в домене такой игры не бывает.
/// </para>
/// </remarks>
public sealed record GameSchedule
{
    private GameSchedule(ImmutableArray<DateRange> dates) => Dates = dates;

    /// <summary>Даты по порядку: индекс в массиве = <c>order</c> в БД.</summary>
    public ImmutableArray<DateRange> Dates { get; }

    /// <summary>Текущая дата (<c>order = 0</c>).</summary>
    public DateRange Current => Dates[0];

    /// <summary>Прежние даты, с которых игру переносили (<c>order &gt; 0</c>), от свежей к старой.</summary>
    public ImmutableArray<DateRange> Previous => Dates[1..];

    public bool WasRescheduled => Dates.Length > 1;

    public static GameSchedule Single(DateRange date) => new([date]);

    /// <summary>Восстановление из хранилища. Пропуски в <c>order</c> схлопываются, порядок сохраняется.</summary>
    public static GameSchedule FromOrdered(IEnumerable<DateRange> datesInOrder)
    {
        var dates = datesInOrder.ToImmutableArray();
        return dates.IsEmpty
            ? throw new ArgumentException("У игры должна быть хотя бы одна дата", nameof(datesInOrder))
            : new GameSchedule(dates);
    }

    /// <summary>
    /// Перенос с сохранением старой даты (<c>do_movedate</c>, галка «Сохранить старую дату в базе»):
    /// новая дата становится текущей, старая уходит в историю.
    /// </summary>
    public GameSchedule Postpone(DateRange newDate) => new(Dates.Insert(0, newDate));

    /// <summary>Исправление текущей даты без следа в истории (<c>do_updatedate</c>).</summary>
    public GameSchedule CorrectCurrent(DateRange newDate) => new(Dates.SetItem(0, newDate));

    /// <summary>
    /// Удаление даты (<c>do_deletedate</c>). Последнюю дату удалить нельзя — расхождение с PHP: там
    /// можно, и игра после этого пропадает отовсюду
    /// (<see href="https://github.com/joinrpg/kogda-igra/issues/156">joinrpg/kogda-igra#156</see>).
    /// </summary>
    public GameSchedule Remove(int order)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(order);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(order, Dates.Length);
        return Dates.Length == 1
            ? throw new InvalidOperationException("Нельзя удалить единственную дату игры")
            : new(Dates.RemoveAt(order));
    }

    /// <summary>
    /// Кнопки «Вверх»/«Вниз» (<c>do_change_date_order</c>): обмен с соседней датой.
    /// Подняв прежнюю дату на позицию 0, редактор делает её текущей.
    /// </summary>
    public GameSchedule Move(int order, DateMoveDirection direction)
    {
        var target = order + (direction == DateMoveDirection.Up ? -1 : 1);
        if (order < 0 || order >= Dates.Length || target < 0 || target >= Dates.Length)
        {
            // PHP в этом случае тихо ничего не меняет.
            return this;
        }

        return new(Dates.SetItem(order, Dates[target]).SetItem(target, Dates[order]));
    }

    /// <summary>
    /// Слияние: даты поглощаемой игры встают в историю этой (<c>do_game_merge</c>). Текущая дата
    /// остаётся, история — от свежей к старой.
    /// </summary>
    /// <remarks>
    /// Расхождение с PHP: там из-за затёртой переменной (<c>$order = 1;</c>) каждая очередная дата встаёт
    /// на позицию 1, и даты дубликата оказываются сразу после текущей в обратном порядке
    /// (<see href="https://github.com/joinrpg/kogda-igra/issues/154">joinrpg/kogda-igra#154</see>).
    /// </remarks>
    public GameSchedule Absorb(GameSchedule other)
        => new([Current, .. Previous.Concat(other.Dates).OrderByDescending(date => date.Begin)]);

    public bool Equals(GameSchedule? other) => other is not null && Dates.SequenceEqual(other.Dates);

    public override int GetHashCode() => Dates.Aggregate(0, (hash, date) => HashCode.Combine(hash, date));
}

public enum DateMoveDirection
{
    /// <summary>К началу списка, то есть к текущей дате.</summary>
    Up,

    /// <summary>В глубь истории.</summary>
    Down,
}
