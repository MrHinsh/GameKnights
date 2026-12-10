using GameKnights.Api.Client.Screens;
using GameKnights.Selection.Contracts;

namespace GameKnights.Tests.Unit.GameNights;

/// <summary>T230: current night first. Active from when the Host call opens until the night has happened.</summary>
public class CurrentNightTests
{
    private static readonly DateTime Now = new(2026, 12, 14, 12, 0, 0);

    private static AttendeeNightView Night(DateOnly date, string hostCall) =>
        new(Guid.NewGuid(), date, new TimeOnly(19, 0), new TimeOnly(23, 0), "Hall", null, 0,
            [new PhaseView("HostCall", new DateTimeOffset(date.AddDays(-7).ToDateTime(TimeOnly.MinValue)), null, hostCall)], []);

    [Fact]
    public void No_active_night_opens_nothing_directly()
    {
        var nights = new[] { Night(new(2026, 12, 21), "Pending"), Night(new(2026, 12, 28), "Pending") };
        Assert.Null(CurrentNight.OnlyActive(nights, Now));
        Assert.NotNull(nights[0].OpensAt);
    }

    [Fact]
    public void Exactly_one_active_night_opens_directly()
    {
        var one = Night(new(2026, 12, 14), "Closed");
        Assert.Same(one, CurrentNight.OnlyActive([one, Night(new(2026, 12, 21), "Pending")], Now));
    }

    [Fact]
    public void Two_active_nights_show_the_list()
    {
        Assert.Null(CurrentNight.OnlyActive([Night(new(2026, 12, 14), "Closed"), Night(new(2026, 12, 21), "Open")], Now));
    }

    [Fact]
    public void A_night_whose_time_has_passed_is_not_active()
    {
        var past = Night(new(2026, 12, 13), "Closed");
        Assert.False(past.IsActive(Now));
        var tonightAfterClosing = Night(new(2026, 12, 14), "Closed");
        Assert.False(tonightAfterClosing.IsActive(new DateTime(2026, 12, 14, 23, 30, 0)));
        var current = Night(new(2026, 12, 21), "Open");
        Assert.Same(current, CurrentNight.OnlyActive([past, current], Now));
    }
}
