using System.Globalization;

namespace KogdaIgra.Domain.Games;

/// <summary>
/// Нормализация ссылок на соцсети, как в <c>normalize_link</c> (<c>uri_funcs.php</c>): из строки
/// вырезаются <b>все вхождения</b> известных префиксов и суффиксов, а не только в начале.
/// В БД хранится результат — «хэндл» без схемы и домена.
/// </summary>
public static class SocialHandle
{
    // Порядок важен: str_replace с массивом применяет замены последовательно.
    private static readonly string[] StrippedFragments =
    [
        "http://", "https://",
        "vk.com/", "vk.ru/", "vkontakte.ru/",
        ".livejournal.com", ".lj.ru",
        "facebook.com/groups/",
        "t.me/", "@",
        "/",
    ];

    /// <summary>
    /// Нормализует ввод пользователя. Пустая (после <c>trim</c>) строка — <see langword="null"/>,
    /// как <c>cleanup_string_field</c> пишет <c>NULL</c>.
    /// </summary>
    public static string? Normalize(string? input)
    {
        var value = input?.Trim();
        if (string.IsNullOrEmpty(value))
        {
            return null;
        }

        foreach (var fragment in StrippedFragments)
        {
            value = value.Replace(fragment, "", StringComparison.Ordinal);
        }

        return value;
    }
}

/// <summary>Ссылки на соцсети и мессенджеры игры. Хранятся нормализованными хэндлами (<see cref="SocialHandle"/>).</summary>
/// <param name="VkGroup"><c>vk_club</c> → <c>https://vk.ru/{handle}</c>.</param>
/// <param name="TelegramChannel"><c>telegram_channel</c> → <c>https://t.me/{handle}</c>.</param>
/// <param name="TelegramContact"><c>telegram_contact</c> → <c>https://t.me/{handle}</c>.</param>
/// <param name="LiveJournalCommunity"><c>lj_comm</c> → <c>http://{handle}.livejournal.com/profile</c>.</param>
/// <param name="FacebookGroup"><c>fb_comm</c> → <c>https://www.facebook.com/groups/{handle}/</c>.</param>
public sealed record GameSocialLinks(
    string? VkGroup,
    string? TelegramChannel,
    string? TelegramContact,
    string? LiveJournalCommunity,
    string? FacebookGroup)
{
    public static GameSocialLinks None { get; } = new(null, null, null, null, null);

    /// <summary>Нормализует ввод формы так же, как <c>do_game_update</c>.</summary>
    public static GameSocialLinks FromUserInput(
        string? vkGroup,
        string? telegramChannel,
        string? telegramContact,
        string? liveJournalCommunity,
        string? facebookGroup)
        => new(
            SocialHandle.Normalize(vkGroup),
            SocialHandle.Normalize(telegramChannel),
            SocialHandle.Normalize(telegramContact),
            SocialHandle.Normalize(liveJournalCommunity),
            SocialHandle.Normalize(facebookGroup));

    // Хэндл — произвольный текст из старой БД, поэтому ссылка может и не собраться: тогда null, а не исключение.
    public Uri? VkGroupUri => ToUri(VkGroup, "https://vk.ru/{0}");

    public Uri? TelegramChannelUri => ToUri(TelegramChannel, "https://t.me/{0}");

    public Uri? TelegramContactUri => ToUri(TelegramContact, "https://t.me/{0}");

    public Uri? LiveJournalCommunityUri => ToUri(LiveJournalCommunity, "http://{0}.livejournal.com/profile");

    public Uri? FacebookGroupUri => ToUri(FacebookGroup, "https://www.facebook.com/groups/{0}/");

    private static Uri? ToUri(string? handle, string format)
        => handle is not null && Uri.TryCreate(string.Format(CultureInfo.InvariantCulture, format, handle), UriKind.Absolute, out var uri)
            ? uri
            : null;
}
