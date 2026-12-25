using KogdaIgra.Domain.Geography;
using KogdaIgra.Domain.Problems;

namespace KogdaIgra.Domain.Calendar;

/// <summary>
/// Запрос главного календаря (<c>get_main_calendar</c>): год, регион, «только конвенты».
/// В выдаче — все даты опубликованных игр, попавшие в год, включая прежние.
/// Параметр PHP <c>$show_only_future</c> не перенесён: все вызовы передают <c>false</c>.
/// </summary>
public sealed record CalendarQuery(int Year, RegionFilter Region, bool OnlyConventions = false);

/// <summary>Все списки игр, которые строит сайт. Репозиторий переводит каждый в свой SQL.</summary>
public closed record GameListQuery
{
    public sealed record MainCalendar(CalendarQuery Query) : GameListQuery;

    /// <summary>«Лучшие игры» года по лайкам VK, топ-10 (<c>get_best</c>).</summary>
    public sealed record BestOfYear(int Year, RegionFilter Region) : GameListQuery;

    /// <summary>Очередь проблем.</summary>
    public sealed record Problems(ProblemQueue Queue) : GameListQuery;

    /// <summary>Игры на модерации (<c>deleted_flag = -1</c>).</summary>
    public sealed record PendingModeration : GameListQuery;

    /// <summary>Удалённые игры, включая слитые (у них строка без даты).</summary>
    public sealed record Deleted : GameListQuery;

    /// <summary>Поиск по названию, МГ, почте, полигону, сайту, ЖЖ, Facebook (<c>get_search</c>, ILIKE).</summary>
    /// <param name="IncludeHiddenEmail">
    /// Искать и по скрытой почте — только для тех, кто её видит (<see cref="Users.Viewer.IsGameEditor"/>).
    /// </param>
    public sealed record Search(string Text, bool IncludeHiddenEmail = false) : GameListQuery;

    /// <summary>Пересечения по датам с игрой (<c>get_intersections</c>).</summary>
    public sealed record IntersectingWith(KogdaIgraIdentification GameId) : GameListQuery;

    /// <summary>Игры с видимыми рецензиями / с фото (<c>/reviews/</c>, <c>/photo/</c>).</summary>
    public sealed record WithReviews : GameListQuery;

    public sealed record WithPhotos : GameListQuery;

    /// <summary>Будущие опубликованные неотменённые игры по алфавиту (<c>get_future_games</c>).</summary>
    public sealed record Future : GameListQuery;

    /// <summary>Новые игры за неделю для блока на главной (<c>get_new_games_for_week</c>), до 5 штук.</summary>
    public sealed record NewThisWeek : GameListQuery;

    /// <summary>Возможные дубликаты: одинаковые названия у опубликованных игр.</summary>
    public sealed record DuplicateNames(string Name) : GameListQuery;
}

/// <summary>Статистика по году (<c>/stat/</c>, <c>get_full_statistics</c>).</summary>
/// <param name="TotalCount">Все строки дат опубликованных игр за год (прежние даты тоже считаются — как в PHP).</param>
/// <param name="NotCancelledCount">Из них со «хорошим» статусом.</param>
/// <param name="RealGamesCount">Из всех — «настоящие игры» по типу.</param>
/// <param name="RealGamesNotCancelledCount">«Настоящие» и с хорошим статусом.</param>
public sealed record YearStatistics(
    int Year,
    int TotalCount,
    int NotCancelledCount,
    int RealGamesCount,
    int RealGamesNotCancelledCount);

/// <summary>Активность редактора за период (<c>get_editors_statistics</c>).</summary>
public sealed record EditorStatistics(
    SiteUserIdentification UserId,
    string Username,
    int UpdateCount,
    int NewGamesCount,
    DateTimeOffset? LastVisit);

/// <summary>Сводка очередей проблем для панели редактора (<c>get_problems_summary</c>).</summary>
/// <remarks>Счётчик <c>old_games</c> не переносится: таблица в проде пуста (вопрос 40).</remarks>
public sealed record ProblemsSummary(IReadOnlyDictionary<ProblemQueue, int> Counts);
