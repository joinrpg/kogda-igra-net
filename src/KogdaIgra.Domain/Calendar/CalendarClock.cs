namespace KogdaIgra.Domain.Calendar;

/// <summary>
/// Время в терминах календаря. Всё, что в PHP делалось через <c>date()</c> / <c>NOW()</c>
/// в зоне Europe/Moscow (<c>base_funcs.php</c>), идёт через этот класс.
/// </summary>
public sealed class CalendarClock(TimeProvider timeProvider)
{
    /// <summary>Зона, в которой живёт календарь. Даты игр в БД — без зоны, их «день» — московский.</summary>
    public static TimeZoneInfo CalendarTimeZone { get; } = TimeZoneInfo.FindSystemTimeZoneById("Europe/Moscow");

    /// <summary>Месяц, начиная с которого «текущим» считается следующий год.</summary>
    public const int NextYearStartsFromMonth = 11;

    public DateTimeOffset Now => TimeZoneInfo.ConvertTime(timeProvider.GetUtcNow(), CalendarTimeZone);

    public DateOnly Today => DateOnly.FromDateTime(Now.DateTime);

    /// <summary>
    /// Год, который открывается на главной (<c>get_current_year</c>): с ноября — следующий,
    /// потому что сезон уже кончился и все смотрят анонсы.
    /// </summary>
    public int CurrentYear => GetCalendarYear(Today);

    public static int GetCalendarYear(DateOnly today)
        => today.Month >= NextYearStartsFromMonth ? today.Year + 1 : today.Year;
}
