using GameKnights.GameNights.Domain;

namespace GameKnights.Tests.Unit.GameNights;

/// <summary>#55 WP1 (FR-004a, FR-008): an old night's empty strategy is filled once; a stored one is never changed.</summary>
public class GameNightFillTableBuildingTests
{
    private static GameNight Night(string? strategy) =>
        GameNight.Schedule(new DateOnly(2026, 12, 7), new TimeOnly(19, 0), new TimeOnly(23, 0), "Hall", 0, null, tableBuilding: strategy);

    [Fact]
    public void An_empty_strategy_is_filled()
    {
        var night = Night(null);
        night.FillTableBuilding("Borda");
        Assert.Equal("Borda", night.TableBuilding);
    }

    [Fact]
    public void A_stored_strategy_is_kept()
    {
        var night = Night("ByHand");
        night.FillTableBuilding("Borda");
        Assert.Equal("ByHand", night.TableBuilding);
    }

    [Fact]
    public void A_blank_club_value_leaves_the_night_empty()
    {
        var night = Night(null);
        night.FillTableBuilding(" ");
        Assert.Null(night.TableBuilding);
    }

    [Fact]
    public void The_clubs_value_is_stored_as_it_is()
    {
        var night = Night(null);
        night.FillTableBuilding(" Borda ");
        Assert.Equal(" Borda ", night.TableBuilding);
    }
}