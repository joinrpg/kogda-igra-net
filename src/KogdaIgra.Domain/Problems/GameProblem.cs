using KogdaIgra.Domain.Games;
using KogdaIgra.Domain.Geography;

namespace KogdaIgra.Domain.Problems;

/// <summary>
/// Что не так с записью об игре — очереди на <c>/edit/problems/*</c> (<c>logic/problems.php</c>).
/// Все очереди смотрят только на опубликованные игры.
/// </summary>
public enum GameProblem
{
    /// <summary><c>passed</c>: статус «OK», а игра уже закончилась — пора отметить «Прошла».</summary>
    PassedButNotMarked,

    /// <summary><c>noinfo</c>: статус «???» или «Дата?».</summary>
    NoInformation,

    /// <summary><c>noemail</c>: нет почты мастеров. Отменённые тоже считаются.</summary>
    NoEmail,

    /// <summary><c>noplayers-count</c>: неизвестно число игроков.</summary>
    NoPlayersCount,

    /// <summary><c>allrpg-info</c>: нет связи с allrpg.info.</summary>
    NoAllrpgLink,

    /// <summary><c>nopolygon</c>: стоит мета-полигон.</summary>
    UnknownPolygon,

    /// <summary><c>comment</c>: у редактора осталась заметка.</summary>
    HasEditorComment,
}

/// <summary>Очередь на странице проблем: проблема плюс «только будущие игры».</summary>
public sealed record ProblemQueue(GameProblem Problem, bool FutureOnly);

public static class GameProblemDetector
{
    /// <summary>
    /// Проблемы игры на сегодня — для бейджей в карточке. Очереди и их счётчики строит запрос
    /// (<see cref="Calendar.GameListQuery.Problems"/>): в строке грида полей для этого нет (вопрос 44).
    /// </summary>
    /// <param name="polygonKind">Вид полигона игры — полигон лежит в справочнике, а не в агрегате.</param>
    public static IEnumerable<GameProblem> Detect(Game game, PolygonKind polygonKind, DateOnly today)
    {
        if (!game.Moderation.IsPublished)
        {
            yield break;
        }

        var status = game.Status;
        var cancelled = status.IsCancelled;

        if (status.IsFutureOnly && game.Schedule.Current.HasEnded(today))
        {
            yield return GameProblem.PassedButNotMarked;
        }

        if (status.IsProblem)
        {
            yield return GameProblem.NoInformation;
        }

        if (game.Description.Email is null)
        {
            yield return GameProblem.NoEmail;
        }

        if (!cancelled && game.Description.PlayersCount is null)
        {
            yield return GameProblem.NoPlayersCount;
        }

        if (!cancelled && game.Editorial.AllrpgEventId is null)
        {
            yield return GameProblem.NoAllrpgLink;
        }

        if (!cancelled && polygonKind == PolygonKind.Meta)
        {
            yield return GameProblem.UnknownPolygon;
        }

        if (!cancelled && game.Editorial.HasEditorComment)
        {
            yield return GameProblem.HasEditorComment;
        }
    }

    /// <summary>Попадает ли игра в очередь (вариант «только будущие» — <c>begin &gt; NOW()</c>).</summary>
    public static bool IsIn(ProblemQueue queue, Game game, PolygonKind polygonKind, DateOnly today)
        => (!queue.FutureOnly || !game.Schedule.Current.HasStarted(today))
            && Detect(game, polygonKind, today).Contains(queue.Problem);
}
