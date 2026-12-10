namespace KogdaIgra.Domain.Journal;

/// <summary>Кто совершил действие.</summary>
public closed record Actor
{
    /// <summary>Вошедший пользователь (<c>ki_updates.user_id</c>).</summary>
    public sealed record User(SiteUserIdentification UserId) : Actor;

    /// <summary>
    /// Аноним (<c>user_id = 0</c>). IP пишется только для событий по игре и предложенным ссылкам —
    /// по нему редактор находит и массово отклоняет спам (<c>/lenta/ip/</c>).
    /// </summary>
    public sealed record Anonymous(string? IpAddress) : Actor;
}

/// <summary>О чём запись журнала. В БД — набор nullable-колонок, из которых заполнены одна-две.</summary>
public closed record UpdateSubject
{
    public sealed record Game(KogdaIgraIdentification GameId) : UpdateSubject;

    public sealed record Polygon(PolygonIdentification PolygonId) : UpdateSubject;

    /// <summary>Рецензия; <c>game_id</c> пишется рядом, чтобы событие попадало в историю игры.</summary>
    public sealed record Review(ReviewIdentification ReviewId, KogdaIgraIdentification GameId) : UpdateSubject;

    public sealed record Photo(PhotoIdentification PhotoId, KogdaIgraIdentification GameId) : UpdateSubject;

    /// <summary>Действие над пользователем (<c>updated_user_id</c>) — привязка текстового автора.</summary>
    public sealed record User(SiteUserIdentification UserId) : UpdateSubject;

    /// <summary>Посетитель оставил ссылку на анонс (<c>add_uri_id</c>).</summary>
    public sealed record Suggestion(GameSuggestionIdentification SuggestionId) : UpdateSubject;

    /// <summary>Событие без объекта — наследие новостей bastilia.</summary>
    public sealed record Site : UpdateSubject;

    /// <summary>Игра, к которой относится событие, — для истории на странице редактирования.</summary>
    public KogdaIgraIdentification? RelatedGameId => this switch
    {
        Game game => game.GameId,
        Review review => review.GameId,
        Photo photo => photo.GameId,
        Polygon or User or Suggestion or Site => null,
    };
}

/// <summary>Запись журнала изменений (<c>ki_updates</c>). По журналу строятся ленты, история и API «изменённые игры».</summary>
/// <param name="Message">Пояснение (<c>msg</c>): «OK -&gt; Отменена» для смены статуса, «автор/ссылка» для фото.</param>
public sealed record UpdateLogEntry(
    UpdateLogEntryIdentification Id,
    UpdateType Type,
    Actor Actor,
    DateTimeOffset Timestamp,
    UpdateSubject Subject,
    string? Message);

/// <summary>Событие, которое надо записать. Кто и когда — добавляет сервис.</summary>
public sealed record UpdateLogRecord(UpdateType Type, UpdateSubject Subject, string? Message = null);

/// <summary>Правила записи журнала.</summary>
public static class UpdateLogPolicy
{
    /// <summary>Окно схлопывания повторов.</summary>
    public static TimeSpan DeduplicationWindow { get; } = TimeSpan.FromMinutes(15);

    /// <summary>
    /// Можно ли вместо новой записи обновить время у <paramref name="last"/>
    /// (<c>internal_log_game</c>, <c>internal_log_polygon</c>: «совместим две записи для уменьшения мировой энтропии»).
    /// </summary>
    /// <param name="last">
    /// Последняя запись по тому же объекту за окно. Для игры — любая запись с этим <c>game_id</c>,
    /// включая события о её рецензиях и фото: так выбирает PHP.
    /// </param>
    public static bool ShouldMergeInto(UpdateLogEntry last, UpdateLogRecord record, Actor actor, DateTimeOffset now)
    {
        var mergeableSubject = record.Subject switch
        {
            UpdateSubject.Game => string.IsNullOrEmpty(record.Message),
            UpdateSubject.Polygon => true,
            UpdateSubject.Review or UpdateSubject.Photo or UpdateSubject.User or UpdateSubject.Suggestion
                or UpdateSubject.Site => false,
        };

        return mergeableSubject
            && now - last.Timestamp < DeduplicationWindow
            && last.Type == record.Type
            && SameUser(last.Actor, actor);
    }

    // PHP сравнивает user_id: все анонимы — это user_id = 0, IP не учитывается.
    private static bool SameUser(Actor left, Actor right) => (left, right) switch
    {
        (Actor.User a, Actor.User b) => a.UserId == b.UserId,
        (Actor.Anonymous, Actor.Anonymous) => true,
        _ => false,
    };

    /// <summary>Пишется ли IP анонима для этого объекта.</summary>
    public static bool RecordsIpAddress(UpdateSubject subject) => subject is UpdateSubject.Game or UpdateSubject.Suggestion;
}
