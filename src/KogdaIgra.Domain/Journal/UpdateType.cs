namespace KogdaIgra.Domain.Journal;

/// <summary>
/// Тип записи журнала изменений. Значения совпадают с <c>ki_update_types.ki_update_type_id</c>
/// (значения 4 в справочнике нет).
/// </summary>
public enum UpdateType
{
    GameAdded = 1,
    GameDescriptionChanged = 2,
    GameDeleted = 3,
    GameDateChanged = 5,

    /// <summary>Наследие bastilia: новостей на сайте больше нет. Значение нужно только для чтения старых записей журнала.</summary>
    [Obsolete("Новостей на сайте больше нет: новых записей этого типа не создаём")]
    NewsAdded = 6,

    GameRestored = 7,
    GameStatusChanged = 8,
    PolygonDeleted = 9,
    PolygonAdded = 10,
    PolygonRenamed = 11,
    PolygonRestored = 12,
    ReviewAdded = 13,
    ReviewDeleted = 14,
    PhotoAdded = 15,
    PhotoChanged = 16,
    PhotoDeleted = 17,

    /// <summary>Текстовый автор рецензий/фото привязан к учётке (<c>update_author_to_user</c>).</summary>
    AuthorLinkedToUser = 18,

    /// <summary>Игра (или ссылка на анонс) добавлена анонимным пользователем, ждёт модерации.</summary>
    GameSuggested = 19,

    /// <summary>Игра прошла модерацию.</summary>
    GameApproved = 20,

    ReviewRestored = 21,
}

/// <summary>
/// Флаги типа события — перенос колонок <c>ki_update_types</c>.
/// </summary>
// Правила обязаны разбирать и NewsAdded: старые записи журнала этого типа читаются.
#pragma warning disable CS0618
public static class UpdateTypeRules
{
    extension(UpdateType type)
    {
        /// <summary><c>ki_update_type_name</c>.</summary>
        public string DisplayName => type switch
        {
            UpdateType.GameAdded => "Добавлена новая игра",
            UpdateType.GameDescriptionChanged => "Изменено описание игры",
            UpdateType.GameDeleted => "Игра удалена из календаря",
            UpdateType.GameDateChanged => "Изменена дата игры",
            UpdateType.NewsAdded => "Добавлена новость",
            UpdateType.GameRestored => "Игра восстановлена в календаре",
            UpdateType.GameStatusChanged => "У игры изменился статус",
            UpdateType.PolygonDeleted => "Удален полигон",
            UpdateType.PolygonAdded => "Добавлен новый полигон",
            UpdateType.PolygonRenamed => "Полигон переименован",
            UpdateType.PolygonRestored => "Полигон восстановлен",
            UpdateType.ReviewAdded => "Добавлена новая рецензия",
            UpdateType.ReviewDeleted => "Удалена рецензия",
            UpdateType.PhotoAdded => "Добавлен фотоотчет",
            UpdateType.PhotoChanged => "Изменен фотоотчет",
            UpdateType.PhotoDeleted => "Удален фотоотчет",
            UpdateType.AuthorLinkedToUser => "Автор ассоциирован с ЖЖ",
            UpdateType.GameSuggested => "Игра добавлена пользователем",
            UpdateType.GameApproved => "Игра проверена редактором",
            UpdateType.ReviewRestored => "Рецензия восстановлена",
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, null),
        };

        /// <summary><c>update_type_polygon_flag</c> — попадает в ленту полигонов.</summary>
        public bool IsPolygonEvent => type is >= UpdateType.PolygonDeleted and <= UpdateType.PolygonRestored;

        /// <summary><c>update_type_photo_flag</c> — попадает в фотоленту.</summary>
        public bool IsPhotoEvent => type is UpdateType.PhotoAdded or UpdateType.PhotoChanged or UpdateType.PhotoDeleted;

        /// <summary><c>update_type_review_flag</c>.</summary>
        public bool IsReviewEvent => type is UpdateType.ReviewAdded or UpdateType.ReviewDeleted or UpdateType.ReviewRestored;

        /// <summary><c>update_type_game_flag</c>.</summary>
        public bool IsGameEvent => type is not (UpdateType.NewsAdded or UpdateType.AuthorLinkedToUser) && !type.IsPolygonEvent;

        /// <summary><c>advertise_update_flag</c> — событие анонсируется в публичной ленте «что нового».</summary>
        public bool IsAdvertised => type is UpdateType.GameAdded or UpdateType.NewsAdded or UpdateType.ReviewAdded
            or UpdateType.PhotoAdded or UpdateType.GameApproved;

        /// <summary>
        /// Шаблон текста для публичной ленты (<c>update_type_user_text</c>) с подстановками
        /// <c>%game%</c>, <c>%review_link%</c>, <c>%photo%</c>, <c>%updated_user%</c>.
        /// </summary>
        public string? PublicFeedTemplate => type switch
        {
            UpdateType.GameAdded or UpdateType.GameApproved => "игра %game%",
            UpdateType.NewsAdded => "на сайте:",
            UpdateType.ReviewAdded => "%review_link% на игру %game% от %updated_user%",
            UpdateType.PhotoAdded => "%photo% к игре %game% от %updated_user%",
            _ => null,
        };
    }
}
#pragma warning restore CS0618
