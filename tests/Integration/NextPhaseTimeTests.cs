using GameKnights.Screens;
using Microsoft.Extensions.Time.Testing;

namespace GameKnights.Tests.Integration;

/// <summary>An open page reads its night again when a phase's scheduled time comes (#113).</summary>
public class NextPhaseTimeTests
{
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 25, 12, 0, 0, TimeSpan.Zero));

    [Fact]
    public void A_time_that_came_while_the_answer_was_on_its_way_is_told_once()
    {
        var told = 0;
        using var next = new NextPhaseTime(_clock, () => told++);
        var asked = _clock.GetUtcNow();
        var closes = asked.AddSeconds(1);
        _clock.Advance(TimeSpan.FromSeconds(2));

        next.Watch([closes], asked);
        _clock.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(1, told);

        // Read again: that time is behind it now.
        next.Watch([closes], _clock.GetUtcNow());
        _clock.Advance(TimeSpan.FromDays(2));
        Assert.Equal(1, told);
    }

    [Fact]
    public void A_time_still_to_come_is_told_when_it_comes()
    {
        var told = 0;
        using var next = new NextPhaseTime(_clock, () => told++);
        next.Watch([null, _clock.GetUtcNow().AddSeconds(5)], _clock.GetUtcNow());
        _clock.Advance(TimeSpan.FromSeconds(4));
        Assert.Equal(0, told);
        _clock.Advance(TimeSpan.FromSeconds(2));
        Assert.Equal(1, told);
    }
}
