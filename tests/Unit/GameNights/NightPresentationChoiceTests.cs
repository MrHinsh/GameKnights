using GameKnights.Api.Client.Screens;
using GameKnights.People.Contracts;

namespace GameKnights.Tests.Unit.GameNights;

/// <summary>
/// #113: which presentation a night opens in. A mode's own view of the night and its view line belong to that mode's nights
/// alone (#115 FR-007): a night of another selection mode is given neither, so it opens on the Night page whatever is asked.
/// </summary>
public class NightPresentationChoiceTests
{
    [Theory]
    [InlineData("whole-night", null, NightPresentation.Guided, true)]
    [InlineData("guided", NightPresentation.WholeNight, NightPresentation.WholeNight, false)]
    [InlineData(null, NightPresentation.WholeNight, NightPresentation.Guided, true)]
    [InlineData(null, null, NightPresentation.WholeNight, true)]
    [InlineData(null, null, NightPresentation.Guided, false)]
    public void A_night_opens_in_the_visit_then_the_remembered_then_its_own_view(string? asked, NightPresentation? remembered, NightPresentation effective, bool sheet) =>
        Assert.Equal(sheet, NightPresentationChoice.OpensWholeNight(asked, remembered, effective));

    [Theory]
    [InlineData(ScreenAreas.NightView)]
    [InlineData(ScreenAreas.NightViewSwitch)]
    public void A_modes_own_screen_is_given_only_to_a_night_of_that_mode(string area)
    {
        var areas = new ScreenAreas().Add(area, typeof(string), "ItsMode");

        Assert.Equal(typeof(string), areas.For(area, "ItsMode"));
        Assert.Null(areas.For(area, "Lottery"));
        Assert.Null(areas.For(area, null));
        Assert.Null(areas.For(area));
    }

    [Fact]
    public void A_screen_registered_with_no_mode_is_given_to_every_night_unless_the_mode_brings_its_own()
    {
        var areas = new ScreenAreas().Add(ScreenAreas.JoinName, typeof(string)).Add(ScreenAreas.JoinName, typeof(int), "ItsMode");

        Assert.Equal(typeof(string), areas.For(ScreenAreas.JoinName));
        Assert.Equal(typeof(string), areas.For(ScreenAreas.JoinName, "Lottery"));
        Assert.Equal(typeof(string), areas.For(ScreenAreas.JoinName, null));
        Assert.Equal(typeof(int), areas.For(ScreenAreas.JoinName, "ItsMode"));
    }
}
