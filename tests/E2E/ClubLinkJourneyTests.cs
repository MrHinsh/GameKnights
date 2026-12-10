using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// FR-001: an organiser sees the club's one link on the Members page, and resets it (after confirming)
/// when it leaks; the old link then stops working and the new one works.
/// </summary>
[Collection(AppCollection.Name)]
public class ClubLinkJourneyTests(RunningApp app)
{
    [Fact]
    public async Task An_organiser_sees_the_club_link_and_resets_it()
    {
        var organiser = await (await app.Browser.NewContextAsync()).NewPageAsync();
        await organiser.GotoAsync(app.BaseUrl + "/organiser/members");
        await organiser.GetByRole(AriaRole.Button, new() { Name = "Alex Organiser" }).ClickAsync();
        await Assertions.Expect(organiser.Locator("[data-live=true]")).ToBeAttachedAsync();

        var box = organiser.GetByRole(AriaRole.Textbox, new() { Name = "Club link", Exact = true });
        var old = await box.InputValueAsync();
        Assert.True(app.IsCurrentClubLink(old), old);
        await Assertions.Expect(organiser.GetByRole(AriaRole.Button, new() { Name = "Copy" })).ToBeVisibleAsync();

        // Reset asks first; cancelling changes nothing.
        await organiser.GetByRole(AriaRole.Button, new() { Name = "Reset link" }).ClickAsync();
        await Assertions.Expect(organiser.GetByRole(AriaRole.Group, new() { Name = "Confirm reset" })).ToContainTextAsync("The old link stops working");
        await organiser.GetByRole(AriaRole.Button, new() { Name = "Cancel" }).ClickAsync();
        await Assertions.Expect(box).ToHaveValueAsync(old);

        await organiser.GetByRole(AriaRole.Button, new() { Name = "Reset link" }).ClickAsync();
        await organiser.GetByRole(AriaRole.Button, new() { Name = "Yes, reset" }).ClickAsync();
        await Assertions.Expect(box).Not.ToHaveValueAsync(old);
        var fresh = await box.InputValueAsync();
        Assert.True(app.IsCurrentClubLink(fresh), fresh);
        Assert.False(app.IsCurrentClubLink(old), old);

        var member = await (await app.Browser.NewContextAsync()).NewPageAsync();
        await member.GotoAsync(old);
        await Assertions.Expect(member.GetByRole(AriaRole.Alert)).ToContainTextAsync("isn't valid");
        await member.GotoAsync(fresh);
        await Assertions.Expect(member.GetByRole(AriaRole.Heading, new() { Name = "Nights", Exact = true })).ToBeVisibleAsync();
    }
}
