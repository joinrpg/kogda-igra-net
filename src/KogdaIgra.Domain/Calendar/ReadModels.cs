using KogdaIgra.Domain.Authors;
using KogdaIgra.Domain.Games;
using KogdaIgra.Domain.Geography;
using KogdaIgra.Domain.Journal;
using KogdaIgra.Domain.Media;
using KogdaIgra.Domain.Reviews;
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
/// Игра для списков и гридов: календарь, очереди проблем, поиск, удалённые, на модерации.
/// </summary>
/// <param name="FirstReview">
/// Самая ранняя рецензия (<c>MIN(review_id)</c>) — календарь ставит на неё ссылку. Берётся без учёта видимости, как в PHP.
/// </param>
/// <remarks>
/// Ссылка «подать заявку» из <c>ki_zayavka_allrpg</c> не переносится: синхронизация с allrpg.info мертва
/// с 2022 года (вопрос 45).
/// </remarks>
public sealed record GameListItem(
    Game Game,
    GameReferences References,
    ReviewView? FirstReview)
{
    public KogdaIgraIdentification Id => Game.Id;

    /// <summary>
    /// Строки календаря года <paramref name="year"/>: по одной на каждую дату игры, включая прежние, если она
    /// начинается в этом году (<c>get_main_calendar</c>: <c>date_part('year', kgd.begin) = $year</c>).
    /// </summary>
    public IEnumerable<CalendarEntry> ToCalendarEntries(int year)
        => Enumerable.Range(0, Game.Schedule.Dates.Length)
            .Where(order => Game.Schedule.Dates[order].Begin.Year == year)
            .Select(order => new CalendarEntry(this, order));
}

/// <summary>
/// Строка календаря. Календарь показывает игру на <b>каждой</b> её дате: на прежней — с пометкой
/// «Перенесена!» и без якоря <c>id</c> (<c>status_cell_creator</c>).
/// </summary>
/// <param name="DateOrder"><c>order</c>: 0 — текущая дата, больше — прежняя.</param>
public sealed record CalendarEntry(GameListItem Item, int DateOrder)
{
    public DateRange Date => Item.Game.Schedule.Dates[DateOrder];

    public bool IsCurrentDate => DateOrder == 0;

    public DisplayedStatus GetDisplayedStatus(DateOnly today)
        => IsCurrentDate ? Item.Game.GetDisplayedStatus(today) : new DisplayedStatus.Rescheduled();
}

/// <summary>
/// Карточка игры (<c>/game/{id}</c>) и шапка страницы редактирования.
/// </summary>
/// <param name="Intersections">Другие опубликованные неотменённые игры в те же даты (письмо мастерам, блок на странице).</param>
/// <param name="History">История изменений — только для страницы редактирования, иначе пусто.</param>
public sealed record GameCard(
    GameListItem Item,
    IReadOnlyList<ReviewView> Reviews,
    IReadOnlyList<PhotoView> Media,
    IReadOnlyList<GameListItem> Intersections,
    IReadOnlyList<UpdateFeedItem> History)
{
    public Game Game => Item.Game;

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
public sealed record UpdateFeedItem(
    UpdateLogEntry Entry,
    string? ActorName,
    GameListItem? Game,
    string? AffectedUserName,
    string? PolygonName);

/// <summary>Пользователь с его правами — строка грида <c>/edit/users/</c>.</summary>
public sealed record UserListItem(SiteUser User, int RecentUpdateCount, int RecentNewGamesCount);
