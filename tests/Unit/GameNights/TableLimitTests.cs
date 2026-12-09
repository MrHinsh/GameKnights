using GameKnights.GameNights.Domain;
using GameKnights.Membership.Domain;

namespace GameKnights.Tests.Unit.GameNights;

/// <summary>The table limit caps the games that run on a night; by default there is none.</summary>
public class TableLimitTests
{
    [Fact]
    public void A_new_club_has_no_table_limit() => Assert.Null(new ClubSettings().Tables);

    [Fact]
    public void A_night_scheduled_without_a_table_limit_has_none()
    {
        var night = GameNight.Schedule(new DateOnly(2026, 12, 14), new TimeOnly(19, 0), new TimeOnly(23, 0), "The Hall", null, null);

        Assert.Null(night.Tables);
    }

    [Fact]
    public void Zero_clears_a_nights_table_limit_and_empty_keeps_it()
    {
        var night = GameNight.Schedule(new DateOnly(2026, 12, 14), new TimeOnly(19, 0), new TimeOnly(23, 0), "The Hall", 6, null);
        Assert.Equal(6, night.Tables);

        night.Edit(null, null, null, null, null);
        Assert.Equal(6, night.Tables);

        night.Edit(null, null, null, 0, null);
        Assert.Null(night.Tables);
    }
}