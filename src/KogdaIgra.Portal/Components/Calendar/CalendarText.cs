using JoinRpg.Common.PrimitiveTypes;
using KogdaIgra.Domain.Calendar;
using KogdaIgra.Domain.Games;

namespace KogdaIgra.Portal.Components.Calendar;

/// <summary>Тексты календаря: даты, дни недели, счётчики, стили статусов (<c>funcs.php</c>, <c>calendar.php</c>).</summary>
/// <remarks>Названия месяцев и дней записаны явно: от культуры и настроек ICU на сервере они не зависят.</remarks>
internal static class CalendarText
{
    private const string NonBreakingSpace = "\u00a0";

    private static readonly string[] MonthNames =
        ["Январь", "Февраль", "Март", "Апрель", "Май", "Июнь", "Июль", "Август", "Сентябрь", "Октябрь", "Ноябрь", "Декабрь"];

    private static readonly string[] MonthNamesInDate =
        ["января", "февраля", "марта", "апреля", "мая", "июня", "июля", "августа", "сентября", "октября", "ноября", "декабря"];

    private static readonly string[] MonthAnchors =
        ["jan", "feb", "mar", "apr", "may", "jun", "jul", "aug", "sep", "oct", "nov", "dec"];

    private static readonly string[] DaysOfWeek =
        ["Воскресенье", "Понедельник", "Вторник", "Среда", "Четверг", "Пятница", "Суббота"];

    public static string GetMonthName(int month) => MonthNames[month - 1];

    public static string GetMonthAnchor(int month) => MonthAnchors[month - 1];

    /// <summary><c>get_date_text</c>: «15–17 июля». У игры через Новый год год показывается всегда.</summary>
    public static string FormatDates(DateRange date, bool showYear)
    {
        var (begin, end) = (date.Begin, date.End);
        if (begin.Year != end.Year)
        {
            return $"{FormatDay(begin)}{NonBreakingSpace}{begin.Year}–{FormatDay(end)}{NonBreakingSpace}{end.Year}";
        }

        var year = showYear ? $"{NonBreakingSpace}{begin.Year}{NonBreakingSpace}г." : "";
        if (begin.Month != end.Month)
        {
            return $"{FormatDay(begin)}–{FormatDay(end)}{year}";
        }

        return begin == end ? $"{FormatDay(begin)}{year}" : $"{begin.Day}–{FormatDay(end)}{year}";
    }

    /// <summary>«Суббота — Воскресенье», у однодневной игры — один день.</summary>
    public static string FormatDaysOfWeek(DateRange date)
        => date.Begin == date.End
            ? GetDayOfWeek(date.Begin)
            : $"{GetDayOfWeek(date.Begin)} — {GetDayOfWeek(date.End)}";

    /// <summary><c>formate_single_date</c>: «5 июля 2026 года, 9:05» по Москве.</summary>
    public static string FormatMoment(DateTimeOffset moment)
    {
        var local = TimeZoneInfo.ConvertTime(moment, CalendarClock.CalendarTimeZone);
        return $"{local.Day} {MonthNamesInDate[local.Month - 1]} {local.Year} года, {local.Hour}:{local.Minute:00}";
    }

    /// <summary><c>format_by_count</c>. Как и в PHP, «21 рецензий»: форма выбирается только по числам до четырёх.</summary>
    public static string FormatCount(int count, string one, string few, string many)
        => $"{count}{NonBreakingSpace}{count switch { 1 => one, 2 or 3 or 4 => few, _ => many }}";

    /// <summary><c>status_style</c> — класс ячейки статуса из <c>default.css</c>.</summary>
    public static string GetStyle(DisplayedStatus status) => status switch
    {
        DisplayedStatus.AsIs(var gameStatus) => gameStatus switch
        {
            GameStatus.Ok => "status-ok",
            GameStatus.Passed => "status-finish",
            GameStatus.Unknown => "status-unknown",
            GameStatus.Postponed => "status-postponedd",
            GameStatus.DateUnknown => "status-date",
            GameStatus.Cancelled => "status-canceled",
            _ => throw new ArgumentOutOfRangeException(nameof(status), gameStatus, null),
        },
        DisplayedStatus.ProbablyPassed or DisplayedStatus.Rescheduled => "status-unknown",
    };

    private static string FormatDay(DateOnly day) => $"{day.Day}{NonBreakingSpace}{MonthNamesInDate[day.Month - 1]}";

    private static string GetDayOfWeek(DateOnly day) => DaysOfWeek[(int)day.DayOfWeek];
}
