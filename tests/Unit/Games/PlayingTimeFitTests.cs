using BoardGameClub.Games.Domain;

namespace BoardGameClub.Tests.Unit.Games;

/// <summary>FR-014: warn when playing time plus teaching won't fit before closing.</summary>
public class PlayingTimeFitTests
{
    private static readonly TimeOnly Seven = new(19, 0), Eleven = new(23, 0);

    [Theory]
    [InlineData(60, 30, true)]    // 90 of 240 minutes
    [InlineData(210, 30, true)]   // exactly 240
    [InlineData(211, 30, false)]  // one minute over
    [InlineData(240, 0, true)]
    public void Fits_when_playing_time_and_teaching_fit_before_closing(int playing, int teach, bool fits) =>
        Assert.Equal(fits, PlayingTimeFit.Fits(playing, teach, Seven, Eleven));

    [Fact]
    public void A_night_that_closes_after_midnight_counts_through_midnight()
    {
        // 19:00 to 01:00 is 360 minutes.
        Assert.True(PlayingTimeFit.Fits(330, 30, Seven, new TimeOnly(1, 0)));
        Assert.False(PlayingTimeFit.Fits(331, 30, Seven, new TimeOnly(1, 0)));
    }

    [Fact]
    public void A_game_with_no_playing_time_always_fits() =>
        Assert.True(PlayingTimeFit.Fits(0, 30, Seven, Eleven));
}
