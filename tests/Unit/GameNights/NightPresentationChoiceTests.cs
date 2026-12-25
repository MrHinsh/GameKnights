using GameKnights.Api.Client.Screens;
using GameKnights.People.Contracts;

namespace GameKnights.Tests.Unit.GameNights;

/// <summary>
/// #113: Sheet view and its view line belong to Democracy nights alone. A night of another selection mode opens on the
/// Night page whatever the visit, the person or the club asks for.
/// </summary>
public class NightPresentationChoiceTests
{
    [Theory]
    [InlineData("whole-night", null, NightPresentation.Guided, true)]
    [InlineData("guided", NightPresentation.WholeNight, NightPresentation.WholeNight, false)]
    [InlineData(null, NightPresentation.WholeNight, NightPresentation.Guided, true)]
    [InlineData(null, null, NightPresentation.WholeNight, true)]
    [InlineData(null, null, NightPresentation.Guided, false)]
    public void A_Democracy_night_opens_in_the_visit_then_the_remembered_then_its_own_view(string? asked, NightPresentation? remembered, NightPresentation effective, bool sheet) =>
        Assert.Equal(sheet, NightPresentationChoice.OpensWholeNight("Democracy", asked, remembered, effective));

    [Theory]
    [InlineData("whole-night")]
    [InlineData(null)]
    public void A_night_of_another_mode_never_opens_in_Sheet_view(string? asked)
    {
        Assert.False(NightPresentationChoice.OpensWholeNight("Lottery", asked, NightPresentation.WholeNight, NightPresentation.WholeNight));
        Assert.False(NightPresentationChoice.OpensWholeNight(null, asked, NightPresentation.WholeNight, NightPresentation.WholeNight));
    }

    [Fact]
    public void Only_a_Democracy_night_has_the_view_line()
    {
        Assert.True(NightPresentationChoice.IsDemocracy("Democracy"));
        Assert.False(NightPresentationChoice.IsDemocracy("Lottery"));
        Assert.False(NightPresentationChoice.IsDemocracy(null));
    }
}
