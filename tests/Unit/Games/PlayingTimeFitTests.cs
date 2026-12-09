using GameKnights.Library.Domain;

namespace GameKnights.Tests.Unit.Games;

/// <summary>FR-014: a gentle hint when a game may run past closing; the teach allowance counts only when the host is willing to teach.</summary>
public class PlayingTimeFitTests
{
    private static readonly TimeOnly Seven = new(19, 0), Eleven = new(23, 0);

    [Theory]
    [InlineData(60, 30, true)]    // 90 of 240 minutes
    [InlineData(210, 30, true)]   // exactly 240
    [InlineData(211, 30, false)]  // one minute over
    [InlineData(240, 0, true)]
    public void With_a_host_willing_to_teach_playing_time_and_teaching_must_fit_before_closing(int playing, int teach, bool fits) =>
        Assert.Equal(fits, PlayingTimeFit.Fits(playing, teach, willingToTeach: true, Seven, Eleven));

    [Theory]
    [InlineData(240, 30, true)]   // the allowance is not added
    [InlineData(241, 30, false)]
    public void Without_a_host_willing_to_teach_only_the_playing_time_counts(int playing, int teach, bool fits) =>
        Assert.Equal(fits, PlayingTimeFit.Fits(playing, teach, willingToTeach: false, Seven, Eleven));

    [Fact]
    public void A_night_that_closes_after_midnight_counts_through_midnight()
    {
        // 19:00 to 01:00 is 360 minutes.
        Assert.True(PlayingTimeFit.Fits(330, 30, willingToTeach: true, Seven, new TimeOnly(1, 0)));
        Assert.False(PlayingTimeFit.Fits(331, 30, willingToTeach: true, Seven, new TimeOnly(1, 0)));
    }

    [Fact]
    public void A_game_with_no_playing_time_always_fits() =>
        Assert.True(PlayingTimeFit.Fits(0, 30, willingToTeach: true, Seven, Eleven));
}
