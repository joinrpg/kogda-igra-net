using KogdaIgra.Dal.Entities;
using KogdaIgra.Domain.Authors;
using KogdaIgra.Domain.Games;
using KogdaIgra.Domain.Geography;

namespace KogdaIgra.Dal.Repositories;

/// <summary>
/// Перевод легаси-значений в доменные типы на границе хранилища (ADR 0003, раздел 2). Правила чтения
/// грязных данных собраны здесь: пустая строка — «не указано», <c>time = 0</c> — один день, невалидная почта — нет почты.
/// </summary>
internal static class LegacyMapping
{
    public static GameModeration ToModeration(short? deletedFlag) => deletedFlag switch
    {
        -1 => GameModeration.Pending,
        0 or null => GameModeration.Active,
        1 => GameModeration.Removed,
        _ => throw new InvalidDataException($"Неизвестное значение ki_games.deleted_flag: {deletedFlag}"),
    };

    public static GameStatus ToStatus(short? status)
        => Enum.IsDefined((GameStatus)(status ?? 0))
            ? (GameStatus)(status ?? 0)
            : throw new InvalidDataException($"Неизвестное значение ki_games.status: {status}");

    /// <summary>Любое ненулевое значение — «скрыта», как <c>$game['show_flags'] &amp;&amp; 1</c> в <c>calendar.php</c>.</summary>
    public static GameVisibility ToVisibility(long? showFlags)
        => showFlags is null or 0 ? GameVisibility.Public : GameVisibility.EditorsOnly;

    /// <summary>
    /// Субрегион по <c>sub_region_id</c>. Справочник пакета снят с тех же данных, поэтому неизвестный id —
    /// рассинхронизация справочника, а не пользовательская ошибка.
    /// </summary>
    public static Region ToRegion(long? subRegionId, string source)
        => (subRegionId is >= int.MinValue and <= int.MaxValue ? RegionMapping.ToRegion((int)subRegionId.Value) : null)
            ?? throw new InvalidDataException($"{source}: субрегиона {subRegionId} нет в справочнике Region");

    /// <summary>
    /// Почта игры или пользователя: с trim, пустая — <see langword="null"/>; невалидная (до чистки в #161) —
    /// тоже <see langword="null"/>.
    /// </summary>
    public static Email? ToEmail(string? email)
        => Email.TryParse(email?.Trim(), null, out var parsed) ? parsed : null;

    public static string? EmptyToNull(string? value) => string.IsNullOrEmpty(value) ? null : value;

    /// <summary>Сайт и соцсети: PHP обрезает пробелы при показе (<c>write_game_icons</c>), в старых записях они бывают.</summary>
    private static string? ToLinkText(string? value) => EmptyToNull(value?.Trim());

    /// <summary>Строка <c>ki_game_date</c> без даты начала не бывает датой игры.</summary>
    public static DateRange? ToDateRange(KiGameDate date)
        => date.Begin is { } begin ? DateRange.FromUserInput(begin, date.Time ?? 1) : null;

    public static int ToCount(long? value) => checked((int)(value ?? 0));

    /// <param name="region">Субрегион игры: что делать с неизвестным, решает вызывающий (не находится или пропускается).</param>
    /// <remarks>Пустой <c>polygon</c> — «Неизвестен», как значение по умолчанию у новых игр.</remarks>
    public static GameDescription ToDescription(KiGame game, Region region)
        => new(
            new GameName(game.Name ?? ""),
            ToLinkText(game.Uri),
            game.Type ?? new GameTypeIdentification(0),
            region,
            game.Polygon ?? Polygon.UnknownId,
            game.Mg ?? "",
            ToEmail(game.Email),
            game.PlayersCount is { } players ? checked((int)players) : null,
            ToSocialLinks(game));

    public static GameSocialLinks ToSocialLinks(KiGame game)
        => new(
            ToLinkText(game.VkClub),
            ToLinkText(game.TelegramChannel),
            ToLinkText(game.TelegramContact),
            ToLinkText(game.LjComm),
            ToLinkText(game.FbComm));

    public static GameEditorialData ToEditorial(KiGame game)
        => new(
            ToStatus(game.Status),
            ToVisibility(game.ShowFlags),
            game.HideEmail is not (null or 0),
            EmptyToNull(game.Comment),
            game.AllrpgInfoId);

    /// <summary>
    /// Автор рецензии или фото: учётка, если <c>author_id</c> задан, иначе текстовое имя.
    /// Имя для показа — <c>users.username</c>, а если учётки нет — записанное текстом.
    /// </summary>
    public static ResolvedAuthor ToAuthor(SiteUserIdentification? authorId, string? authorName, string? username)
    {
        ContentAuthor author = authorId is { Value: > 0 } id ? id : new AuthorName(authorName ?? "");
        return new ResolvedAuthor(author, username ?? authorName ?? "");
    }

    /// <summary>Обратно: заполнена ровно одна из двух колонок.</summary>
    public static (SiteUserIdentification? AuthorId, string? AuthorName) FromAuthor(ContentAuthor author) => author switch
    {
        SiteUserIdentification id => (id, null),
        AuthorName name => (null, name.Value),
    };
}
