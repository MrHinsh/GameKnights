using GameKnights.GameNights.Contracts;

namespace GameKnights.Tests.Unit.GameNights;

/// <summary>When a night is full, and when someone must wait for a place (#113).</summary>
public class NightPlaceRulesTests
{
    [Theory]
    [InlineData(null, 500, false)]
    [InlineData(10, 9, false)]
    [InlineData(10, 10, true)]
    [InlineData(10, 11, true)]
    public void A_night_is_full_only_when_its_limit_is_reached(int? limit, int registered, bool full) =>
        Assert.Equal(full, NightPlaceRules.IsFull(limit, registered));

    [Theory]
    [InlineData(null, 500, 0, false)]
    [InlineData(10, 9, 0, false)]
    [InlineData(10, 10, 0, true)]
    [InlineData(10, 11, 0, true)]
    [InlineData(10, 9, 1, true)]
    [InlineData(null, 5, 1, true)]
    public void Someone_must_wait_when_the_night_is_full_or_anyone_is_waiting(int? limit, int registered, int waiting, bool mustWait) =>
        Assert.Equal(mustWait, NightPlaceRules.MustWaitForPlace(limit, registered, waiting));
}
