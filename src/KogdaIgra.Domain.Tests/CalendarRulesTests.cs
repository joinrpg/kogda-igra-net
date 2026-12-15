using KogdaIgra.Domain.Calendar;
using KogdaIgra.Domain.Games;
using KogdaIgra.Domain.Geography;

namespace KogdaIgra.Domain.Tests;

public class CalendarRulesTests
{
    // get_current_year(): date("m") > 10 → следующий год.
    [Test]
    [Arguments(2026, 1, 1, 2026)]
    [Arguments(2026, 10, 31, 2026)]
    [Arguments(2026, 11, 1, 2027)]
    [Arguments(2026, 12, 31, 2027)]
    public async Task CurrentYearSwitchesInNovember(int year, int month, int day, int expected)
        => await Assert.That(CalendarClock.GetCalendarYear(new DateOnly(year, month, day))).IsEqualTo(expected);

    [Test]
    public async Task CurrentYearUsesMoscowTime()
    {
        // 31 октября 22:00 UTC — в Москве уже 1 ноября.
        var clock = new CalendarClock(new FixedTimeProvider(new DateTimeOffset(2026, 10, 31, 22, 0, 0, TimeSpan.Zero)));
        await Assert.That(clock.CurrentYear).IsEqualTo(2027);
    }

    // ki_game_date.time считается с единицы (GameDate::__construct: days = time - 1).
    [Test]
    public async Task DurationIsCountedFromOne()
    {
        var date = DateRange.FromDuration(new DateOnly(2026, 7, 15), 3);
        await Assert.That(date.End).IsEqualTo(new DateOnly(2026, 7, 17));
    }

    // Очередь passed ((begin + time) < NOW()). Расхождение (joinrpg/kogda-igra#158): календарь PHP
    // (GameDate::is_passed) считает игру прошедшей уже с полуночи последнего дня.
    [Test]
    public async Task GameIsOverOnlyAfterItsLastDay()
    {
        var date = DateRange.FromDuration(new DateOnly(2026, 7, 15), 3);
        var lastDay = new DateOnly(2026, 7, 17);

        await Assert.That(date.HasEnded(lastDay)).IsFalse();
        await Assert.That(date.HasEnded(lastDay.AddDays(1))).IsTrue();
    }

    // get_intersections. Расхождение (joinrpg/kogda-igra#158): PHP сравнивает с begin + time —
    // днём после окончания — и считает пересекающейся игру, которая начинается назавтра.
    [Test]
    public async Task GamesOverlapOnlyOnCommonDays()
    {
        var first = DateRange.FromDuration(new DateOnly(2026, 7, 15), 3);

        await Assert.That(first.Overlaps(DateRange.FromDuration(new DateOnly(2026, 7, 17), 1))).IsTrue();
        await Assert.That(first.Overlaps(DateRange.FromDuration(new DateOnly(2026, 7, 18), 1))).IsFalse();
        await Assert.That(first.Overlaps(DateRange.FromDuration(new DateOnly(2026, 7, 14), 1))).IsFalse();
    }

    // do_movedate: длительность меньше единицы поднимается до единицы.
    [Test]
    public async Task UserInputDurationIsAtLeastOneDay()
        => await Assert.That(DateRange.FromUserInput(new DateOnly(2026, 7, 15), 0).DurationDays).IsEqualTo(1);

    // get_main_calendar: строки ki_game_date с date_part('year', begin) = $year — прежняя дата из
    // другого года в календарь этого года не попадает.
    [Test]
    public async Task CalendarShowsOnlyDatesOfRequestedYear()
    {
        var december = DateRange.FromDuration(new DateOnly(2025, 12, 20), 2);
        var january = DateRange.FromDuration(new DateOnly(2026, 1, 10), 2);
        var game = TestGames.Create() with { Schedule = GameSchedule.Single(december).Postpone(january) };
        var item = new GameListItem(
            game,
            new GameReferences(
                new GameType(new GameTypeIdentification(1), "Ролевая игра", ShowInAllRegions: false, IsRealGame: true),
                new Polygon(new PolygonIdentification(0), "Неизвестен", Region.Moskva, PolygonKind.Meta),
                new RegionInfo(Region.Moskva, "Москва", "Мск"),
                new MacroRegionInfo(MacroRegion.MoscowAndCenter, "Москва и Центр", "msk", IsExperimental: false)),
            FirstReview: null);

        await Assert.That(item.ToCalendarEntries(2026).Select(e => e.Date)).IsEquivalentTo([january]);
        await Assert.That(item.ToCalendarEntries(2025).Select(e => e.IsCurrentDate)).IsEquivalentTo([false]);
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
