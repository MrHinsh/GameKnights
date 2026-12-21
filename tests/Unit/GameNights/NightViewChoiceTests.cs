using GameKnights.Api.Client.Screens;
using GameKnights.People.Contracts;

namespace GameKnights.Tests.Unit.GameNights;

/// <summary>
/// #113: Sheet view and its view line belong to Democracy nights alone. A night of another selection mode opens on the
/// Night page whatever the visit, the person or the club asks for.
/// </summary>
public class NightViewChoiceTests
{
    [Theory]
    [InlineData("SheetView", null, DemocracyView.NightPage, true)]
    [InlineData("NightPage", DemocracyView.SheetView, DemocracyView.SheetView, false)]
    [InlineData(null, DemocracyView.SheetView, DemocracyView.NightPage, true)]
    [InlineData(null, null, DemocracyView.SheetView, true)]
    [InlineData(null, null, DemocracyView.NightPage, false)]
    public void A_Democracy_night_opens_in_the_visit_then_the_remembered_then_its_own_view(string? asked, DemocracyView? remembered, DemocracyView effective, bool sheet) =>
        Assert.Equal(sheet, NightViewChoice.OpensInSheet("Democracy", asked, remembered, effective));

    [Theory]
    [InlineData("SheetView")]
    [InlineData(null)]
    public void A_night_of_another_mode_never_opens_in_Sheet_view(string? asked)
    {
        Assert.False(NightViewChoice.OpensInSheet("Lottery", asked, DemocracyView.SheetView, DemocracyView.SheetView));
        Assert.False(NightViewChoice.OpensInSheet(null, asked, DemocracyView.SheetView, DemocracyView.SheetView));
    }

    [Fact]
    public void Only_a_Democracy_night_has_the_view_line()
    {
        Assert.True(NightViewChoice.IsDemocracy("Democracy"));
        Assert.False(NightViewChoice.IsDemocracy("Lottery"));
        Assert.False(NightViewChoice.IsDemocracy(null));
    }
}
