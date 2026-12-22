namespace KogdaIgra.Domain.Games;

/// <summary>
/// Сведения об игре, которые может заполнить любой посетитель (форма «Добавить игру» без прав).
/// </summary>
/// <param name="Site">
/// Сайт игры (<c>uri</c>) — строка, как её ввели: <c>www.example.ru</c> тоже бывает. Новый ввод
/// проверяется (<see cref="IsValidSite"/>), в старых данных бывает что угодно, включая <c>mailto:</c>.
/// Готовую ссылку даёт <see cref="SiteHref"/>.
/// </param>
/// <param name="MasterGroup">Мастерская группа (<c>mg</c>). Пустая строка — «не указана».</param>
/// <param name="Email">Почта мастеров. <see langword="null"/> — не указана (в БД пустая строка).</param>
/// <param name="PlayersCount">Ожидаемое число игроков. В БД <c>0</c> превращается в <c>NULL</c>.</param>
public sealed record GameDescription(
    GameName Name,
    string? Site,
    GameTypeIdentification TypeId,
    Region Region,
    PolygonIdentification PolygonId,
    string MasterGroup,
    Email? Email,
    int? PlayersCount,
    GameSocialLinks Social)
{
    /// <summary>
    /// Ссылка на сайт (<c>format_site_link</c>, issue #114): строку без схемы браузер считает относительной,
    /// поэтому к ней дописывается <c>http://</c>.
    /// </summary>
    public string? SiteHref => Site switch
    {
        null or "" => null,
        var site => ToHref(site),
    };

    /// <summary>
    /// Годится ли ввод в сайт игры: после дописывания <c>http://</c> (как в <see cref="SiteHref"/>) это
    /// абсолютный <c>http</c>/<c>https</c>-адрес с доменным именем (вопрос 34). Старые данные не проверяются:
    /// неизменённый сайт при пересохранении формы не мешает сохранению.
    /// </summary>
    public static bool IsValidSite(string site)
        => Uri.TryCreate(ToHref(site), UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
            && uri.Host.Contains('.', StringComparison.Ordinal);

    private static string ToHref(string site)
        => HasScheme(site) || site.StartsWith('/') ? site : "http://" + site;

    private static bool HasScheme(string site)
    {
        if (site.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var separator = site.IndexOf("://", StringComparison.Ordinal);
        return separator > 0
            && char.IsAsciiLetter(site[0])
            && site.AsSpan(0, separator).ContainsOnlyAsciiLettersDigitsOr("+.-");
    }
}

file static class SchemeExtensions
{
    public static bool ContainsOnlyAsciiLettersDigitsOr(this ReadOnlySpan<char> span, string extra)
    {
        foreach (var c in span)
        {
            if (!char.IsAsciiLetterOrDigit(c) && !extra.Contains(c))
            {
                return false;
            }
        }

        return true;
    }
}
