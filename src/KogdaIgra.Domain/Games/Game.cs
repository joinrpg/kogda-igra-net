using KogdaIgra.Domain.Journal;

namespace KogdaIgra.Domain.Games;

/// <summary>
/// Игра в календаре — корень агрегата. Строка <c>ki_games</c> плюс её строки <c>ki_game_date</c>.
/// </summary>
/// <remarks>
/// Части разделены по тому, <b>кто и как их меняет</b>, а не по таблицам:
/// <list type="bullet">
/// <item><see cref="Description"/> — правит любой, кто заполняет форму (и посетитель, предлагая игру);</item>
/// <item><see cref="Editorial"/> — только редактор календаря;</item>
/// <item><see cref="Schedule"/> — отдельные кнопки «Перенести», «Удалить дату», «Вверх/Вниз»;</item>
/// <item><see cref="Moderation"/> — удаление, восстановление, одобрение;</item>
/// <item><see cref="Stats"/> — никто руками, это производные данные.</item>
/// </list>
/// Ровно эти части и становятся секциями формы редактирования.
/// </remarks>
public sealed record Game(
    KogdaIgraIdentification Id,
    GameDescription Description,
    GameEditorialData Editorial,
    GameSchedule Schedule,
    GameModeration Moderation,
    GameStats Stats)
{
    public GameStatus Status => Editorial.Status;

    /// <summary>
    /// Статус для показа в календаре (<c>status_cell_creator</c>): «OK» у игры, чей последний день
    /// уже закончился, превращается в «Прошла?».
    /// </summary>
    public DisplayedStatus GetDisplayedStatus(DateOnly today)
        => DisplayedStatus.ForCurrentDate(Status, Schedule.Current, today);

    /// <summary>
    /// Сохранение формы редактором (<c>do_game_update</c> для существующей игры): новая версия игры
    /// и события для журнала в том порядке, в каком их пишет PHP.
    /// </summary>
    public (Game Updated, IReadOnlyList<UpdateLogRecord> Events) SaveByEditor(
        GameDescription description,
        GameEditorialData editorial)
    {
        var subject = new UpdateSubject.Game(Id);
        var events = new List<UpdateLogRecord>();

        if (Moderation.EventOnEditorSave is { } moderationEvent)
        {
            events.Add(new UpdateLogRecord(moderationEvent, subject));
        }

        if (editorial.Status != Editorial.Status)
        {
            events.Add(new UpdateLogRecord(
                UpdateType.GameStatusChanged,
                subject,
                $"{Editorial.Status.DisplayName} -> {editorial.Status.DisplayName}"));
        }

        if (IsDescriptionChanged(description, editorial))
        {
            events.Add(new UpdateLogRecord(UpdateType.GameDescriptionChanged, subject));
        }

        return (this with { Description = description, Editorial = editorial, Moderation = GameModeration.Active }, events);
    }

    /// <summary>
    /// Что PHP считает «изменено описание»: все поля описания плюс видимость, скрытие почты и комментарий —
    /// но не статус (у него своё событие) и не связь с allrpg.info.
    /// </summary>
    /// <remarks>
    /// PHP сравнивает соцсети уже взятыми в SQL-кавычки, а пустое число игроков — строкой <c>'NULL'</c>,
    /// поэтому у игры с любой соцсетью или без числа игроков «изменено описание» пишется при каждом
    /// сохранении. Здесь сравнение честное — сознательное расхождение с PHP.
    /// </remarks>
    private bool IsDescriptionChanged(GameDescription description, GameEditorialData editorial)
        => description != Description
            || editorial.Visibility != Editorial.Visibility
            || editorial.HideEmail != Editorial.HideEmail
            || editorial.EditorComment != Editorial.EditorComment;

    /// <summary>Удаление редактором (<c>do_game_delete</c>).</summary>
    public (Game Updated, UpdateLogRecord Event) Delete()
        => (this with { Moderation = GameModeration.Removed }, new UpdateLogRecord(UpdateType.GameDeleted, new UpdateSubject.Game(Id)));

    /// <summary>
    /// Отметка «прошла» из очереди проблем (<c>mark_as_passed</c>). Пишет «статус изменён» без пояснения.
    /// </summary>
    public (Game Updated, UpdateLogRecord Event) MarkAsPassed()
        => (this with { Editorial = Editorial with { Status = GameStatus.Passed } },
            new UpdateLogRecord(UpdateType.GameStatusChanged, new UpdateSubject.Game(Id)));

    /// <summary>
    /// Слияние дубликата <paramref name="duplicate"/> в эту игру (<c>do_game_merge</c>): даты переезжают сюда.
    /// Дубликат перестаёт быть игрой и становится редиректом (<see cref="GameLookup{T}.Redirect"/>); это,
    /// перенос рецензий и фото и пересчёт счётчиков делает
    /// <see cref="Repositories.IGameRepository.SaveMerge"/>.
    /// </summary>
    /// <remarks>
    /// PHP не пишет журнал и не пересчитывает счётчики — баг
    /// (<see href="https://github.com/joinrpg/kogda-igra/issues/154">joinrpg/kogda-igra#154</see>).
    /// Событие журнала здесь появится, когда в issue выберут для него тип.
    /// </remarks>
    public Game Absorb(Game duplicate) => this with { Schedule = Schedule.Absorb(duplicate.Schedule) };

    /// <summary>
    /// Перенос даты. Как и в PHP, журнал не пишется (тип «Изменена дата игры» есть, но не используется),
    /// а мастерам уходит письмо.
    /// </summary>
    public Game Reschedule(DateRange newDate, bool keepOldDate)
        => this with { Schedule = keepOldDate ? Schedule.Postpone(newDate) : Schedule.CorrectCurrent(newDate) };
}

/// <summary>Статус, как его видит посетитель календаря.</summary>
public closed record DisplayedStatus
{
    public sealed record AsIs(GameStatus Status) : DisplayedStatus;

    /// <summary>«Прошла?»: статус «OK», но игра уже идёт или прошла, а редактор не отметил.</summary>
    public sealed record ProbablyPassed : DisplayedStatus;

    /// <summary>«Перенесена!» — строка календаря с прежней датой игры.</summary>
    public sealed record Rescheduled : DisplayedStatus;

    /// <summary>
    /// Статус на текущей дате игры (<c>status_cell_creator</c>): «OK» у игры, чей последний день уже
    /// закончился, превращается в «Прошла?». Общее правило для <see cref="Game"/> и строки грида.
    /// </summary>
    public static DisplayedStatus ForCurrentDate(GameStatus status, DateRange currentDate, DateOnly today)
        => status.IsFutureOnly && currentDate.HasEnded(today) ? new ProbablyPassed() : new AsIs(status);

    public string DisplayName => this switch
    {
        AsIs asIs => asIs.Status.DisplayName,
        ProbablyPassed => "Прошла?",
        Rescheduled => "Перенесена!",
    };
}
