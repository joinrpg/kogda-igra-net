using KogdaIgra.Domain.Games;

namespace KogdaIgra.Domain.Tests;

public class GameScheduleTests
{
    private static readonly DateRange April = DateRange.FromDuration(new DateOnly(2026, 4, 3), 2);
    private static readonly DateRange May = DateRange.FromDuration(new DateOnly(2026, 5, 1), 2);
    private static readonly DateRange July = DateRange.FromDuration(new DateOnly(2026, 7, 15), 3);
    private static readonly DateRange August = DateRange.FromDuration(new DateOnly(2026, 8, 10), 1);

    // do_movedate: все order + 1, новая дата с order = 0.
    [Test]
    public async Task PostponeKeepsOldDateInHistory()
    {
        var schedule = GameSchedule.Single(May).Postpone(July);

        await Assert.That(schedule.Current).IsEqualTo(July);
        await Assert.That(schedule.Previous).IsEquivalentTo([May]);
    }

    // do_updatedate: правит order = 0 на месте.
    [Test]
    public async Task CorrectCurrentLeavesNoTrace()
    {
        var schedule = GameSchedule.Single(May).CorrectCurrent(July);

        await Assert.That(schedule.Dates).IsEquivalentTo([July]);
    }

    // do_change_date_order: поднять прежнюю дату наверх = сделать её текущей.
    [Test]
    public async Task MovingPreviousDateUpMakesItCurrent()
    {
        var schedule = GameSchedule.Single(May).Postpone(July).Move(1, DateMoveDirection.Up);

        await Assert.That(schedule.Current).IsEqualTo(May);
    }

    [Test]
    public async Task MovingBeyondEdgesDoesNothing()
    {
        var schedule = GameSchedule.Single(May).Postpone(July);

        await Assert.That(schedule.Move(0, DateMoveDirection.Up)).IsEqualTo(schedule);
        await Assert.That(schedule.Move(1, DateMoveDirection.Down)).IsEqualTo(schedule);
    }

    [Test]
    public async Task LastDateCannotBeRemoved()
        => await Assert.That(() => GameSchedule.Single(May).Remove(0)).Throws<InvalidOperationException>();

    // do_game_merge — расхождение (joinrpg/kogda-igra#154): PHP из-за $order = 1 ставит каждую дату
    // дубликата на позицию 1 и получил бы [August, April, July, May].
    [Test]
    public async Task AbsorbMergesHistoryChronologically()
    {
        var survivor = GameSchedule.Single(May).Postpone(August); // [August, May]
        var duplicate = GameSchedule.Single(April).Postpone(July); // [July, April]

        var merged = survivor.Absorb(duplicate);

        await Assert.That(merged).IsEqualTo(GameSchedule.FromOrdered([August, July, May, April]));
    }
}
