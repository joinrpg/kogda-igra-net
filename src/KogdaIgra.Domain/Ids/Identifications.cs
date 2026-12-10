namespace KogdaIgra.Domain.Ids;

// Типизированные ключи (ADR 0003, раздел 3). Генератор JoinRpg.Common.PrimitiveTypes.SourceGenerator
// добавляет Parse/TryParse, ToString вида "ReviewId(42)", JSON- и TypeConverter, неявное приведение к int.
//
// Колонки в БД — bigint, но значения далеко от предела int, а генератор допускает long только
// для id из одного числа без вложенности. Берём int — так же, как KogdaIgraClient и joinrpg.

// Игра (ki_games.id) — KogdaIgraIdentification из пакета: тот же номер, которым игру знают
// joinrpg.ru и KogdaIgraClient, свой тип не заводим (ADR 0004, раздел 6).

/// <summary>
/// Пользователь сайта (<c>users.user_id</c>). Это <b>не</b> <see cref="UserIdentification"/> из пакета:
/// тот — номер пользователя на joinrpg.ru, а у нас своя нумерация; учётки сопоставляются по почте.
/// </summary>
[TypedEntityId(ShortName = "SiteUser")]
public partial record SiteUserIdentification(int Value);

/// <summary>Тип игры (<c>ki_game_types.game_type_id</c>).</summary>
[TypedEntityId]
public partial record GameTypeIdentification(int Value);

/// <summary>Регион (<c>ki_regions.region_id</c>).</summary>
[TypedEntityId]
public partial record RegionIdentification(int Value);

/// <summary>Субрегион — субъект РФ или страна (<c>ki_sub_regions.sub_region_id</c>).</summary>
[TypedEntityId]
public partial record SubRegionIdentification(int Value);

/// <summary>Полигон (<c>ki_polygons.polygon_id</c>).</summary>
[TypedEntityId]
public partial record PolygonIdentification(int Value);

/// <summary>Рецензия (<c>ki_review.review_id</c>).</summary>
[TypedEntityId]
public partial record ReviewIdentification(int Value);

/// <summary>Фото- или видеоотчёт (<c>ki_photo.photo_id</c>).</summary>
[TypedEntityId]
public partial record PhotoIdentification(int Value);

/// <summary>Запись журнала изменений (<c>ki_updates.ki_update_id</c>).</summary>
[TypedEntityId(ShortName = "UpdateId")]
public partial record UpdateLogEntryIdentification(int Value);

/// <summary>Предложенная посетителем ссылка на анонс (<c>ki_add_uri.add_uri_id</c>).</summary>
[TypedEntityId(ShortName = "SuggestionId")]
public partial record GameSuggestionIdentification(int Value);

/// <summary>
/// Внешний ключ: событие в календаре allrpg.info (<c>ki_games.allrpg_info_id</c>, <c>ki_add_uri.allrpg_info_id</c>).
/// </summary>
[TypedEntityId(ShortName = "AllrpgEvent")]
public partial record AllrpgEventIdentification(int Value);
