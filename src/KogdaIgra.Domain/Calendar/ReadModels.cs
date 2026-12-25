using KogdaIgra.Domain.Authors;
using KogdaIgra.Domain.Games;
using KogdaIgra.Domain.Geography;
using KogdaIgra.Domain.Journal;
using KogdaIgra.Domain.Media;
using KogdaIgra.Domain.Reviews;
using KogdaIgra.Domain.Suggestions;
using KogdaIgra.Domain.Users;

namespace KogdaIgra.Domain.Calendar;

// Модели для чтения: агрегат Game плюс разрешённые справочники. Их отдают репозитории
// одним запросом (аналог _get_games в gamebase.php), а UI только раскладывает по ячейкам.

/// <summary>Справочные данные игры, уже найденные по id.</summary>
public sealed record GameReferences(GameType Type, Polygon Polygon, RegionInfo Region, MacroRegionInfo MacroRegion);

/// <summary>Рецензия вместе с именем автора.</summary>
public sealed record ReviewView(Review Review, ResolvedAuthor Author);

/// <summary>Фото вместе с именем автора.</summary>
public sealed record PhotoView(Photo Photo, ResolvedAuthor Author);

/// <summary>
/// Строка грида: календарь, очереди проблем, поиск, удалённые, на модерации, пересечения.
/// Узкая проекция (вопрос 44): только то, что показывают <c>Calendar::write_calendar</c> и его наследник
/// <c>BestCalendar</c> (колонка «Лайки»), а не весь агрегат — без расписания, комментария редактора, связи
/// с allrpg.info и состояния модерации.
/// </summary>
/// <remarks>
/// <para>
/// Одна строка — одна дата игры, как строка <c>ki_game_date</c> в выборке PHP (<c>_get_games</c>,
/// <c>LEFT JOIN</c> без фильтра по <c>order</c>). Какие даты попадают в выдачу, решает запрос
/// (<see cref="Repositories.IGameRepository.List"/>): главный календарь, удалённые и модерация показывают игру на
/// <b>каждой</b> её дате — на прежней с пометкой «Перенесена!» и без якоря <c>id</c>
/// (<c>status_cell_creator</c>); остальные списки — только на текущей.
/// </para>
/// <para>
/// Ссылка «подать заявку» из <c>ki_zayavka_allrpg</c> не переносится: синхронизация с allrpg.info мертва
/// с 2022 года (вопрос 45).
/// </para>
/// </remarks>
/// <param name="Date">
/// Дата этой строки. <see langword="null"/> — у записи нет дат: слитая игра (<c>do_game_merge</c> переносит
/// все даты основной) в списке удалённых, где PHP подключает даты через <c>LEFT JOIN</c>.
/// </param>
/// <param name="IsCurrentDate">
/// <c>order = 0</c>; иначе — прежняя дата перенесённой игры. Для строки без даты (<c>order</c> — <c>NULL</c>)
/// — <see langword="true"/>: PHP выводит её как текущую, с якорем <c>id</c>.
/// </param>
/// <param name="Email">
/// Почта мастеров как есть. Показывать через <see cref="Viewer.VisibleEmail(GameRow)"/>: скрытую
/// (<paramref name="HideEmail"/>) видят только редакторы, как в <c>get_email_link</c>.
/// </param>
/// <param name="FirstReview">
/// Самая ранняя рецензия (<c>MIN(review_id)</c>) — календарь ставит на неё ссылку. Берётся без учёта видимости, как в PHP.
/// </param>
/// <param name="ReviewCount"><c>review_count</c> — «N рецензий» в ячейке статуса.</param>
/// <param name="PhotoCount"><c>photo_count</c> — «N фотоотчётов» в ячейке статуса.</param>
/// <param name="VkLikes"><c>vk_likes</c> — колонка «Лайки» в «Лучших играх» (<c>BestCalendar</c>).</param>
public sealed record GameRow(
    KogdaIgraIdentification Id,
    GameName Name,
    string? SiteHref,
    GameStatus Status,
    GameVisibility Visibility,
    DateRange? Date,
    bool IsCurrentDate,
    string MasterGroup,
    Email? Email,
    bool HideEmail,
    int? PlayersCount,
    GameSocialLinks Social,
    GameReferences References,
    ReviewView? FirstReview,
    int ReviewCount,
    int PhotoCount,
    int VkLikes)
{
    /// <summary>Строка для текущей даты игры — когда агрегат уже загружен (карточка, после сохранения).</summary>
    public static GameRow FromGame(Game game, GameReferences references, ReviewView? firstReview)
        => new(
            game.Id,
            game.Description.Name,
            game.Description.SiteHref,
            game.Status,
            game.Editorial.Visibility,
            game.Schedule.Current,
            IsCurrentDate: true,
            game.Description.MasterGroup,
            game.Description.Email,
            game.Editorial.HideEmail,
            game.Description.PlayersCount,
            game.Description.Social,
            references,
            firstReview,
            game.Stats.ReviewCount,
            game.Stats.PhotoCount,
            game.Stats.VkLikes);

    /// <remarks>Без даты (слитая запись) — статус как есть: «Прошла?» считать не от чего.</remarks>
    public DisplayedStatus GetDisplayedStatus(DateOnly today) => (IsCurrentDate, Date) switch
    {
        (_, null) => new DisplayedStatus.AsIs(Status),
        (false, _) => new DisplayedStatus.Rescheduled(),
        (true, { } date) => DisplayedStatus.ForCurrentDate(Status, date, today),
    };
}

/// <summary>
/// Карточка игры (<c>/game/{id}</c>) и шапка страницы редактирования: весь агрегат, а не строка грида.
/// </summary>
/// <param name="FirstReview">Самая ранняя рецензия — та же, что ставит ссылку в гриде.</param>
/// <param name="Intersections">Другие опубликованные неотменённые игры в те же даты (письмо мастерам, блок на странице).</param>
/// <param name="History">История изменений — только для страницы редактирования, иначе пусто.</param>
public sealed record GameCard(
    Game Game,
    GameReferences References,
    ReviewView? FirstReview,
    IReadOnlyList<ReviewView> Reviews,
    IReadOnlyList<PhotoView> Media,
    IReadOnlyList<GameRow> Intersections,
    IReadOnlyList<UpdateFeedItem> History)
{
    /// <summary>Игра строкой грида — для общих с календарём частей разметки.</summary>
    public GameRow Row => GameRow.FromGame(Game, References, FirstReview);

    /// <summary>Рецензии, видимые посетителю.</summary>
    public IEnumerable<ReviewView> VisibleReviews => Reviews.Where(r => r.Review.IsVisible);

    /// <summary>Фото «Выбор модератора» — первым блоком, затем остальные; внутри — по авторам (<c>_normalize_photo_array</c>).</summary>
    public ILookup<string, PhotoView> ModeratorChoice => Media.Where(p => p.Photo.IsModeratorChoice).ToLookup(p => p.Author.DisplayName);

    public ILookup<string, PhotoView> OtherMedia => Media.Where(p => !p.Photo.IsModeratorChoice).ToLookup(p => p.Author.DisplayName);
}

/// <summary>
/// Строка ленты изменений (<c>/lenta/*</c>, история игры): запись журнала и имена всего, на что она ссылается.
/// </summary>
/// <param name="ActorName"><c>users.username</c> автора действия; <see langword="null"/> для анонима.</param>
/// <param name="Game">Игра, к которой относится событие (напрямую или через фото/рецензию).</param>
/// <param name="AffectedUserName">Пользователь-объект события или автор рецензии.</param>
/// <param name="PolygonName">Название полигона — для событий о полигонах.</param>
/// <param name="Review">Где лежит текст рецензии — для событий о рецензиях.</param>
/// <param name="Suggestion">Ссылка на анонс, которую оставил посетитель.</param>
public sealed record UpdateFeedItem(
    UpdateLogEntry Entry,
    string? ActorName,
    UpdateFeedGame? Game,
    string? AffectedUserName,
    string? PolygonName,
    ReviewLocation? Review,
    GameSuggestionSource? Suggestion);

/// <summary>
/// Игра в строке ленты. Не <see cref="GameRow"/>: лента показывает и слитые игры, и игры без справочных данных
/// (<c>LEFT JOIN</c>), а нужна ей только ссылка с названием.
/// </summary>
public sealed record UpdateFeedGame(KogdaIgraIdentification Id, string Name);

/// <summary>Пользователь с его правами — строка грида <c>/edit/users/</c>.</summary>
public sealed record UserListItem(SiteUser User, int RecentUpdateCount, int RecentNewGamesCount);
