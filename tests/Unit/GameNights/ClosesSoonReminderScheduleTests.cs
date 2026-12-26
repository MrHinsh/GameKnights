using GameKnights.GameNights.Contracts;
using GameKnights.GameNights.Domain;

namespace GameKnights.Tests.Unit.GameNights;

/// <summary>
/// FR-056 (T220, NM-13): up to 3 "closes soon" reminders per phase, each its own lead time before a
/// scheduled close, set in the schedule the club, a series or a night carries. None unless set.
/// </summary>
[Trait("Category", "Unit")]
public sealed class ClosesSoonReminderScheduleTests
{
    private static readonly WeekTimeDto Wednesday = new(DayOfWeek.Wednesday, new TimeOnly(23, 59));

    [Fact]
    public void Reminders_are_stored_with_the_schedule_and_read_back()
    {
        var text = PhaseRules.Format([new PhaseRuleDto("Voting", null, Wednesday, [1440, 180, 30])]);

        Assert.Equal("Voting=/Wed 23:59/1440,180,30", text);
        Assert.Equal([1440, 180, 30], PhaseRules.Parse(text).Single().RemindMinutesBefore!);
    }

    [Fact]
    public void A_schedule_written_before_reminders_has_none()
    {
        var rule = PhaseRules.Parse("HostCall=Tue 09:00/Wed 00:00").Single();

        Assert.Null(rule.RemindMinutesBefore);
        Assert.Equal("HostCall=Tue 09:00/Wed 00:00", PhaseRules.Format([rule]));
    }

    [Fact]
    public void Each_night_gets_its_phases_reminders()
    {
        var schedule = PhaseSchedule.Parse("Voting=/Sun 23:59/180");

        var times = schedule.For(new DateOnly(2026, 12, 14), new TimeOnly(18, 30), TimeZoneInfo.Utc).Single();

        Assert.Equal([180], times.RemindMinutesBefore!);
        Assert.Equal(new DateTimeOffset(2026, 12, 13, 23, 59, 0, TimeSpan.Zero), times.ClosesAt);
    }

    [Theory]
    [InlineData(new[] { 180, 60, 30, 10 }, "up to 3")]
    [InlineData(new[] { 60, 60 }, "different")]
    [InlineData(new[] { 0 }, "different")]
    [InlineData(new[] { 20000 }, "a week")]
    public void A_schedule_with_bad_reminders_is_refused(int[] minutes, string says)
    {
        var problem = PhaseSchedule.Problem([new PhaseRuleDto("Voting", null, Wednesday, minutes)], ["HostCall", "Voting"]);

        Assert.Contains(says, problem, StringComparison.Ordinal);
    }

    [Fact]
    public void Reminders_need_a_scheduled_close()
    {
        Assert.Contains("closes by hand", PhaseSchedule.Problem([new PhaseRuleDto("Voting", null, null, [60])], ["HostCall", "Voting"]), StringComparison.Ordinal);
        Assert.Null(PhaseSchedule.Problem([new PhaseRuleDto("Voting", null, Wednesday, [1440, 180, 30])], ["HostCall", "Voting"]));
    }
}
