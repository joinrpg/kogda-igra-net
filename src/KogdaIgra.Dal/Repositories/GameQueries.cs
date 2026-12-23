using System.Linq.Expressions;
using KogdaIgra.Dal.Entities;
using KogdaIgra.Domain.Games;

namespace KogdaIgra.Dal.Repositories;

/// <summary>Игра вместе с одной своей датой — строка выборки <c>_get_games</c>.</summary>
internal sealed class GameDateRow
{
    public required KiGame Game { get; init; }

    /// <summary><see langword="null"/> — у записи нет дат (слитая игра), только в выборках с <c>LEFT JOIN</c>.</summary>
    public KiGameDate? Date { get; init; }
}

/// <summary>Строка перед переводом в <see cref="Domain.Calendar.GameRow"/>: плюс самая ранняя рецензия.</summary>
internal sealed class GameRowSource
{
    public required KiGame Game { get; init; }

    public KiGameDate? Date { get; init; }

    public AuthoredReview? FirstReview { get; init; }
}

internal sealed class AuthoredReview
{
    public required KiReview Review { get; init; }

    public string? Username { get; init; }
}

internal sealed class AuthoredPhoto
{
    public required KiPhoto Photo { get; init; }

    public string? Username { get; init; }
}

/// <summary>Условия на легаси-колонки, общие для запросов списков. Статусы — из правил домена, а не из <c>ki_status</c>.</summary>
internal static class GameConditions
{
    private const short PublishedFlag = 0;

    public static readonly short[] CancelledStatuses = StatusesWhere(s => s.IsCancelled);

    public static readonly short[] ProblemStatuses = StatusesWhere(s => s.IsProblem);

    public static readonly short[] FutureOnlyStatuses = StatusesWhere(s => s.IsFutureOnly);

    public static readonly short[] GoodStatuses = StatusesWhere(s => s.IsGood);

    private static short[] StatusesWhere(Func<GameStatus, bool> predicate)
        => [.. Enum.GetValues<GameStatus>().Where(predicate).Select(s => (short)s)];

    public static Expression<Func<GameDateRow, bool>> IsPublished { get; } = x => x.Game.DeletedFlag == PublishedFlag;

    /// <summary><c>ks.cancelled_status = 0</c>; игра без статуса в PHP отсекается <c>INNER JOIN ki_status</c>.</summary>
    public static Expression<Func<GameDateRow, bool>> IsNotCancelled { get; }
        = x => x.Game.Status != null && !CancelledStatuses.Contains(x.Game.Status.Value);

    /// <summary>Текущая дата начинается позже сегодняшнего дня (<c>kgd.begin &gt; NOW()</c>, <c>!HasStarted(today)</c>).</summary>
    public static Expression<Func<GameDateRow, bool>> StartsAfter(DateOnly today) => x => x.Date!.Begin > today;
}
