using System.Globalization;
using System.Text.Json.Serialization;
using KogdaIgra.Domain.Calendar;
using KogdaIgra.Domain.Games;

namespace KogdaIgra.Portal.Api;

/// <summary>
/// Игра в ответе <c>/api/game/{id}</c> — белый список полей из <c>strip_game_object_before_json</c>.
/// Порядок полей — порядок в ответе PHP.
/// </summary>
/// <param name="Email">Скрытой почты в ответе нет совсем, у игры без почты — пустая строка.</param>
internal sealed record GameJson(
    [property: JsonPropertyName("id")] int Id,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("uri")] string Uri,
    [property: JsonPropertyName("type")] int Type,
    [property: JsonPropertyName("polygon")] int Polygon,
    [property: JsonPropertyName("mg")] string MasterGroup,
    [property: JsonPropertyName("email"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Email,
    [property: JsonPropertyName("status")] int Status,
    [property: JsonPropertyName("comment")] string Comment,
    [property: JsonPropertyName("sub_region_id")] int SubRegionId,
    [property: JsonPropertyName("deleted_flag")] int DeletedFlag,
    [property: JsonPropertyName("players_count")] int? PlayersCount,
    [property: JsonPropertyName("allrpg_info_id")] int? AllrpgInfoId,
    [property: JsonPropertyName("vk_club")] string? VkClub,
    [property: JsonPropertyName("lj_comm")] string? LiveJournalCommunity,
    [property: JsonPropertyName("fb_comm")] string? FacebookCommunity,
    [property: JsonPropertyName("telegram_channel")] string? TelegramChannel,
    [property: JsonPropertyName("telegram_contact")] string? TelegramContact,
    [property: JsonPropertyName("polygon_name")] string PolygonName,
    [property: JsonPropertyName("game_type_name")] string GameTypeName,
    [property: JsonPropertyName("sub_region_disp_name")] string SubRegionShortName,
    [property: JsonPropertyName("sub_region_name")] string SubRegionName,
    [property: JsonPropertyName("status_name")] string StatusName,
    [property: JsonPropertyName("begin")] string Begin,
    [property: JsonPropertyName("time")] int DurationDays,
    [property: JsonPropertyName("update_date"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? UpdatedAt)
{
    public static GameJson From(GameCard card)
    {
        var (game, references) = (card.Game, card.References);
        var (description, editorial, date) = (game.Description, game.Editorial, game.Schedule.Current);
        return new GameJson(
            game.Id.Value,
            description.Name.Value,
            description.Site ?? "",
            description.TypeId.Value,
            description.PolygonId.Value,
            description.MasterGroup,
            // Всем одинаково, даже редактору.
            editorial.HideEmail ? null : description.Email?.Value ?? "",
            (int)game.Status,
            editorial.EditorComment ?? "",
            (int)description.Region,
            ToDeletedFlag(game.Moderation),
            description.PlayersCount,
            editorial.AllrpgEventId?.Value,
            description.Social.VkGroup,
            description.Social.LiveJournalCommunity,
            description.Social.FacebookGroup,
            description.Social.TelegramChannel,
            description.Social.TelegramContact,
            references.Polygon.Name,
            references.Type.Name,
            references.Region.ShortName,
            references.Region.Name,
            game.Status.DisplayName,
            date.Begin.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            date.End.DayNumber - date.Begin.DayNumber + 1,
            game.Stats.LastUpdated is { } updatedAt ? FormatTime(updatedAt) : null);
    }

    /// <summary><c>deleted_flag</c>.</summary>
    public static int ToDeletedFlag(GameModeration moderation) => moderation switch
    {
        GameModeration.PendingModeration => -1,
        GameModeration.Published => 0,
        GameModeration.Deleted => 1,
    };

    /// <summary><c>DateTime::ATOM</c>.</summary>
    public static string FormatTime(DateTimeOffset time)
        => time.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture);
}

/// <summary>Игра, скрытая редактором: о ней известно только, что она есть.</summary>
internal sealed record HiddenGameJson([property: JsonPropertyName("id")] int Id)
{
    [JsonPropertyName("access-denied")]
    public int AccessDenied => 1;
}

/// <summary>Слитая запись. Номер основной — строкой, как его отдаёт PHP.</summary>
internal sealed record MergedGameJson(
    [property: JsonPropertyName("id")] int Id,
    [property: JsonPropertyName("redirect_id")] string RedirectId);

/// <summary>Строка <c>/api/changed/</c>. <c>deleted_flag</c> здесь — строка, а в <see cref="GameJson"/> — число.</summary>
internal sealed record ChangedGameJson(
    [property: JsonPropertyName("id")] int Id,
    [property: JsonPropertyName("deleted_flag")] string DeletedFlag,
    [property: JsonPropertyName("update_date")] string UpdatedAt);

/// <summary>Ответ <c>/api/allrpg-info/{id}</c>.</summary>
internal sealed record AllrpgLinkJson(
    [property: JsonPropertyName("id")] int Id,
    [property: JsonPropertyName("allrpg_info_id")] int AllrpgInfoId,
    [property: JsonPropertyName("profile_uri")] string ProfileUri);
