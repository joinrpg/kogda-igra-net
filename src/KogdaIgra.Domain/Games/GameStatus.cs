namespace KogdaIgra.Domain.Games;

/// <summary>
/// Статус игры. Значения совпадают с <c>ki_status.status_id</c>.
/// </summary>
/// <remarks>
/// В БД статусы лежат таблицей с поведенческими флагами, но PHP-код держит их список
/// захардкоженным (<c>get_array('status')</c> в <c>funcs.php</c>), а новый статус без правки кода
/// всё равно ничего бы не значил. Поэтому это перечисление, а флаги — правила в <see cref="GameStatusRules"/>.
/// </remarks>
public enum GameStatus
{
    /// <summary>«OK» — игра состоится.</summary>
    Ok = 0,

    /// <summary>«Прошла».</summary>
    Passed = 1,

    /// <summary>«???» — нет информации, проводится ли игра.</summary>
    Unknown = 2,

    /// <summary>«Отложена».</summary>
    Postponed = 3,

    /// <summary>«Дата?» — дата не определена.</summary>
    DateUnknown = 4,

    /// <summary>«Отменена».</summary>
    Cancelled = 5,
}

/// <summary>
/// Поведенческие флаги статуса — перенос колонок <c>ki_status</c> в код.
/// </summary>
public static class GameStatusRules
{
    extension(GameStatus status)
    {
        /// <summary>Отображаемое имя (<c>status_name</c>).</summary>
        public string DisplayName => status switch
        {
            GameStatus.Ok => "OK",
            GameStatus.Passed => "Прошла",
            GameStatus.Unknown => "???",
            GameStatus.Postponed => "Отложена",
            GameStatus.DateUnknown => "Дата?",
            GameStatus.Cancelled => "Отменена",
            _ => throw new ArgumentOutOfRangeException(nameof(status), status, null),
        };

        /// <summary>
        /// <c>problem_status</c>: игра попадает в очередь «нет информации».
        /// </summary>
        public bool IsProblem => status is GameStatus.Unknown or GameStatus.DateUnknown;

        /// <summary>
        /// <c>future_only_status</c>: статус имеет смысл только для будущей игры. Если дата прошла,
        /// а статус остался таким, игра попадает в очередь «прошедшие» и показывается как «Прошла?».
        /// </summary>
        public bool IsFutureOnly => status is GameStatus.Ok;

        /// <summary><c>cancelled_status</c>: игра не состоится (зачёркивается в календаре, исключается из очередей).</summary>
        public bool IsCancelled => status is GameStatus.Postponed or GameStatus.Cancelled;

        /// <summary><c>show_review_flag</c>: у игры уместно показывать рецензии и фото.</summary>
        public bool AllowsReviews => status is GameStatus.Ok or GameStatus.Passed;

        /// <summary><c>show_date_flag</c>: дату игры стоит показывать (в письме мастерам).</summary>
        public bool ShowsDate => status is not GameStatus.DateUnknown;

        /// <summary><c>good_status</c>: игра учитывается в статистике как «не отменённая».</summary>
        public bool IsGood => status is GameStatus.Ok or GameStatus.Passed;
    }

    // status_style (CSS-класс) сюда сознательно не перенесён: это забота Portal.
}
