using KogdaIgra.Domain.Calendar;
using KogdaIgra.Domain.Games;
using KogdaIgra.Domain.Geography;
using KogdaIgra.Domain.Journal;
using KogdaIgra.Domain.Media;
using KogdaIgra.Domain.Reviews;
using KogdaIgra.Domain.Suggestions;
using KogdaIgra.Domain.Users;

namespace KogdaIgra.Domain.Repositories;

// Интерфейсы хранилища (ADR 0003: объявлены в Domain, реализованы в Dal). Чтение возвращает
// доменные типы и read-модели, запись принимает агрегаты целиком. Транзакцию и пересчёт
// денормализованных полей (review_count, photo_count, ki_years_cache) держит реализация.

public interface IGameRepository
{
    /// <summary>Игра в любом состоянии модерации, редирект слитой записи или ничего (запись без дат — тоже ничего).</summary>
    Task<GameLookup<Game>> GetGame(KogdaIgraIdentification id, CancellationToken ct);

    Task<GameLookup<GameCard>> GetCard(KogdaIgraIdentification id, bool includeHistory, CancellationToken ct);

    /// <summary>
    /// Строки грида. <see cref="GameListQuery.MainCalendar"/> — по строке на каждую дату игры, начинающуюся
    /// в этом году (прежние тоже, <c>date_part('year', kgd.begin) = $year</c>);
    /// <see cref="GameListQuery.Deleted"/> и <see cref="GameListQuery.PendingModeration"/> — по строке на
    /// каждую дату (у слитых записей — одна строка без даты); остальные запросы — только текущая дата.
    /// </summary>
    Task<IReadOnlyList<GameRow>> List(GameListQuery query, CancellationToken ct);

    /// <summary>
    /// Подсказки поиска (<c>get_suggestions</c>): названия и мастерские группы опубликованных игр и названия
    /// полигонов, содержащие <paramref name="text"/>, по алфавиту и без повторов. Скрытые редактором игры
    /// не подсказываются.
    /// </summary>
    Task<IReadOnlyList<string>> GetSearchSuggestions(string text, CancellationToken ct);

    /// <summary>
    /// Игра по событию allrpg.info (<c>/api/allrpg-info/</c>): удалённые находятся, игры на модерации — нет
    /// (<c>deleted_flag &lt;&gt; -1</c>).
    /// </summary>
    Task<GameRow?> FindByAllrpgEvent(AllrpgEventIdentification eventId, CancellationToken ct);

    /// <summary>
    /// Годы, в которых есть опубликованные игры; <see langword="null"/> — все регионы. Запрос с кешем в памяти
    /// (вопрос 41); <c>ki_years_cache</c> обновляется, только пока жив PHP.
    /// </summary>
    Task<IReadOnlyList<int>> GetYears(MacroRegion? region, CancellationToken ct);

    /// <summary>Статистика по годам, в которых есть опубликованные игры, по возрастанию года.</summary>
    Task<IReadOnlyList<YearStatistics>> GetYearStatistics(CancellationToken ct);

    /// <summary>
    /// Мастерские группы опубликованных игр по алфавиту и без повторов (<c>get_mg_list</c>). Группы игр, скрытых
    /// редактором, не выдаются.
    /// </summary>
    Task<IReadOnlyList<string>> GetMasterGroups(CancellationToken ct);

    /// <summary>
    /// Изменённые после <paramref name="since"/> игры для API (<c>get_games_by_timestamp</c>):
    /// id, состояние модерации или редирект и время последнего изменения. Даты здесь не нужны, поэтому
    /// слитые записи в выборку попадают; <see cref="GameLookup{T}.NotFound"/> не встречается.
    /// </summary>
    Task<IReadOnlyList<(KogdaIgraIdentification Id, GameLookup<GameModeration> State, DateTimeOffset UpdatedAt)>> GetChangedSince(
        DateTimeOffset since,
        CancellationToken ct);

    Task<KogdaIgraIdentification> Add(NewGame game, IReadOnlyList<UpdateLogRecord> events, CancellationToken ct);

    /// <summary>Сохраняет игру целиком (поля, расписание, модерацию) и записи журнала в одной транзакции.</summary>
    Task Save(Game game, IReadOnlyList<UpdateLogRecord> events, CancellationToken ct);

    /// <summary>
    /// Слияние: сохраняет основную игру (с перенесёнными датами), превращает дубликат в редирект
    /// (<c>deleted_flag = 1</c>, <c>redirect_id</c>), переносит его рецензии и фото и пересчитывает
    /// <c>review_count</c>/<c>photo_count</c> у обеих записей.
    /// </summary>
    Task SaveMerge(Game survivor, KogdaIgraIdentification duplicate, CancellationToken ct);

    Task UpdateVkLikes(KogdaIgraIdentification id, int likes, CancellationToken ct);
}

public interface IGeographyRepository
{
    /// <summary>Макрорегионы без псевдорегиона «Все игры».</summary>
    Task<IReadOnlyList<MacroRegionInfo>> GetMacroRegions(CancellationToken ct);

    /// <summary>
    /// Субрегионы для выпадающих списков (<c>get_region_dict</c>): по названию макрорегиона, затем по своему; без тех,
    /// чьего макрорегиона в базе нет.
    /// </summary>
    Task<IReadOnlyList<RegionInfo>> GetRegions(CancellationToken ct);

    /// <summary>
    /// Все полигоны по названию. «Неизвестен» (<see cref="Polygon.UnknownId"/>) есть всегда: если его строки в БД нет,
    /// это заглушка <see cref="Polygon.Unknown"/> — её нельзя переименовать или удалить, записи за ней нет.
    /// </summary>
    Task<IReadOnlyList<Polygon>> GetPolygons(CancellationToken ct);

    Task<IReadOnlyList<GameType>> GetGameTypes(CancellationToken ct);

    /// <summary>Настоящие полигоны (без мета-полигонов) по макрорегиону, субрегиону и названию.</summary>
    Task<IReadOnlyList<PolygonListItem>> GetPolygonsForEditing(CancellationToken ct);

    Task<PolygonIdentification> AddPolygon(string name, Region region, Actor actor, CancellationToken ct);

    /// <summary><see langword="false"/> — настоящего полигона с таким номером нет: мета-полигоны не правятся.</summary>
    Task<bool> UpdatePolygon(PolygonIdentification id, string name, Region region, Actor actor, CancellationToken ct);

    Task<PolygonDeletion> DeletePolygon(PolygonIdentification id, Actor actor, CancellationToken ct);
}

public interface IReviewRepository
{
    Task<IReadOnlyList<ReviewView>> GetForGame(KogdaIgraIdentification gameId, bool includeHidden, CancellationToken ct);

    Task<IReadOnlyList<ReviewView>> GetForAuthor(SiteUserIdentification authorId, CancellationToken ct);

    /// <summary>Добавляет рецензию сразу видимой, пишет журнал и пересчитывает счётчик игры.</summary>
    Task<ReviewIdentification> Add(
        KogdaIgraIdentification gameId,
        Authors.ContentAuthor author,
        ReviewLocation.ExternalLink location,
        Actor actor,
        CancellationToken ct);

    /// <summary>Скрывает или возвращает рецензию. Если такой нет, ничего не происходит.</summary>
    Task SetVisibility(ReviewIdentification id, bool isVisible, Actor actor, CancellationToken ct);
}

public interface IPhotoRepository
{
    Task<PhotoView?> Get(PhotoIdentification id, CancellationToken ct);

    Task<IReadOnlyList<PhotoView>> GetForGame(KogdaIgraIdentification gameId, CancellationToken ct);

    Task<IReadOnlyList<PhotoView>> GetForAuthor(SiteUserIdentification authorId, CancellationToken ct);

    /// <summary>Добавляет фото, пишет журнал и пересчитывает счётчик игры.</summary>
    Task<PhotoIdentification> Add(NewPhoto photo, Actor actor, CancellationToken ct);

    /// <summary>Меняет всё, кроме игры.</summary>
    Task Update(Photo photo, Actor actor, CancellationToken ct);

    Task Delete(PhotoIdentification id, Actor actor, CancellationToken ct);
}

public interface IUserRepository
{
    Task<SiteUser?> Get(SiteUserIdentification id, CancellationToken ct);

    Task<SiteUser?> FindByName(string username, CancellationToken ct);

    Task<SiteUser?> FindByEmail(Email email, CancellationToken ct);

    Task<IReadOnlyList<SiteUser>> GetAll(CancellationToken ct);

    /// <summary>
    /// Вход по почте (<c>set_username</c>): находит учётку или создаёт новую и отмечает посещение.
    /// </summary>
    Task<SiteUser> SignIn(Email email, CancellationToken ct);

    /// <summary>
    /// Учётка для управления правами (<c>edit/users/by-email</c>): незнакомой почте она заводится, чтобы права
    /// можно было выдать до первого входа.
    /// </summary>
    Task<SiteUser> GetOrCreateByEmail(Email email, CancellationToken ct);

    /// <summary>Всё для страницы пользователя; <see langword="null"/> — учётки с таким именем нет.</summary>
    Task<UserProfile?> FindProfile(string username, CancellationToken ct);

    /// <summary>Меняет почту (<c>force_set_email</c>).</summary>
    /// <returns><see langword="false"/> — почта занята другой учёткой, ничего не изменилось.</returns>
    Task<bool> TryChangeEmail(SiteUserIdentification id, Email email, CancellationToken ct);

    Task Grant(SiteUserIdentification id, Privilege privilege, CancellationToken ct);

    Task Revoke(SiteUserIdentification id, Privilege privilege, CancellationToken ct);

    /// <summary>
    /// Привязывает текстового автора ко всем его рецензиям и фото (<c>update_author_to_user</c>).
    /// </summary>
    /// <remarks>
    /// Только к существующей учётке (<see cref="FindByName"/>). Заглушек по имени (<c>get_user_id_from_name</c>)
    /// порт не заводит: неизвестный автор остаётся текстовым <see cref="Authors.AuthorName"/> (вопрос 38).
    /// </remarks>
    Task LinkAuthor(Authors.AuthorName author, SiteUserIdentification userId, Actor actor, CancellationToken ct);
}

public interface IUpdateLogRepository
{
    Task<IReadOnlyList<UpdateFeedItem>> GetFeed(UpdateFeedQuery query, CancellationToken ct);

    Task<IReadOnlyList<EditorStatistics>> GetEditorStatistics(TimeSpan period, CancellationToken ct);
}

/// <summary>Ленты изменений (<c>/lenta/*</c>). Все, кроме IP, ограничены последними тремя месяцами.</summary>
public closed record UpdateFeedQuery
{
    public sealed record All : UpdateFeedQuery;

    public sealed record Polygons : UpdateFeedQuery;

    public sealed record Photos(SiteUserIdentification? ExcludedUser) : UpdateFeedQuery;

    public sealed record ByUser(SiteUserIdentification UserId) : UpdateFeedQuery;

    public sealed record AllExceptUser(SiteUserIdentification UserId) : UpdateFeedQuery;

    public sealed record ByIpAddress(string IpAddress) : UpdateFeedQuery;
}

public interface ISuggestionRepository
{
    Task<IReadOnlyList<GameSuggestion>> GetUnresolved(int limit, CancellationToken ct);

    Task<GameSuggestion?> Get(GameSuggestionIdentification id, CancellationToken ct);

    /// <summary>
    /// Добавляет ссылку, если такой ещё нет (для allrpg — если игры с этим событием ещё нет).
    /// <see langword="null"/> — дубликат, ничего не добавлено.
    /// </summary>
    Task<GameSuggestionIdentification?> AddIfNew(GameSuggestionSource source, CancellationToken ct);

    Task Resolve(GameSuggestionIdentification id, CancellationToken ct);
}
