using System.Globalization;
using KogdaIgra.Domain.Geography;

namespace KogdaIgra.Portal.Components.Calendar;

/// <summary>
/// Адреса календаря — правила <c>.htaccess</c> и разбор параметров в <c>index.php</c>.
/// </summary>
internal static class CalendarAddress
{
    public const string Conventions = "konvent";
    public const string Best = "best";

    // Годы вне 1900–2099 и незнакомые разделы маршрутам не подходят и дают 404.
    public const string YearRoute = "/{RouteYear:regex(^(19|20)[0-9][0-9]$)}";
    public const string SectionRoute = "/{Section:regex(^(ural|south|sibir|nw|msk|spb|konvent|dv|volga|ua|bel|kz|foreign)$)}";
    public const string SectionYearRoute = SectionRoute + YearRoute;
    public const string BestRegionRoute = BestSection + "/{BestRegion}";
    public const string BestRegionYearRoute = BestRegionRoute + YearRoute;
    public const string BestYearRoute = BestSection + YearRoute;
    private const string BestSection = "/{Section:regex(^best$)}";

    /// <summary>Год для <c>/best/{регион}/</c> без года, записанный в <c>.htaccess</c>.</summary>
    public const int BestDefaultYear = 2014;

    /// <summary>Границы из <c>validate_year</c>; за ними — редирект на главную.</summary>
    private const int MinYear = 1981;

    private const int MaxYear = 2029;

    /// <summary>
    /// Регион раздела. <c>/kz/</c> — старый адрес: Казахстан теперь в «Зарубежье». Код <c>nw</c> тоже старый,
    /// но такого региона в справочнике больше нет.
    /// </summary>
    public static MacroRegionInfo? FindRegionOfSection(IEnumerable<MacroRegionInfo> regions, string? section)
        => FindRegion(regions, string.Equals(section, "kz", StringComparison.OrdinalIgnoreCase) ? "foreign" : section);

    /// <summary>Регион по коду из справочника; незнакомый код — все регионы.</summary>
    public static MacroRegionInfo? FindRegion(IEnumerable<MacroRegionInfo> regions, string? code)
        => regions.FirstOrDefault(r => string.Equals(r.Code, code, StringComparison.OrdinalIgnoreCase));

    /// <summary>Регион по номеру (<c>?region=3</c>); незнакомый — все регионы.</summary>
    public static MacroRegionInfo? FindRegionById(IEnumerable<MacroRegionInfo> regions, string? id)
        => int.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out var number)
            ? regions.FirstOrDefault(r => (int)r.Id == number)
            : null;

    /// <summary>Разбирает год: нет его или <c>0</c> — текущий.</summary>
    public static YearResult ParseYear(string? text, int currentYear)
    {
        if (text is null)
        {
            return new YearResult.Valid(currentYear);
        }

        if (text.Length == 0 || !text.All(char.IsAsciiDigit))
        {
            return new YearResult.Malformed();
        }

        // Слишком длинное число в int не помещается — это тоже год вне границ.
        return int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var year)
            ? year switch
            {
                0 => new YearResult.Valid(currentYear),
                >= MinYear and <= MaxYear => new YearResult.Valid(year),
                _ => new YearResult.OutOfRange(),
            }
            : new YearResult.OutOfRange();
    }
}

/// <summary>Год из адреса календаря.</summary>
internal closed record YearResult
{
    public sealed record Valid(int Year) : YearResult;

    /// <summary>Не число — страницы нет.</summary>
    public sealed record Malformed : YearResult;

    /// <summary>Число, но не год календаря — редирект на главную.</summary>
    public sealed record OutOfRange : YearResult;
}
