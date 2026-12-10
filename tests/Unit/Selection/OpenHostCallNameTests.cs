using GameKnights.Selection.HostSelection.Volunteer;

namespace GameKnights.Tests.Unit.Selection;

/// <summary>Democracy's host selection strategy is shown to people as "Open host call" (T219, NM-12); its code name stays Volunteer (NM-27).</summary>
[Trait("Category", "Unit")]
public sealed class OpenHostCallNameTests
{
    [Fact]
    public void People_see_open_host_call_while_the_api_name_stays_volunteer()
    {
        var strategy = new Volunteer();
        Assert.Equal("Open host call", strategy.Description.Name);
        Assert.Equal("Volunteer", strategy.Name);
        Assert.DoesNotContain("volunteer", strategy.Description.HowItWorks, StringComparison.OrdinalIgnoreCase);
    }
}
