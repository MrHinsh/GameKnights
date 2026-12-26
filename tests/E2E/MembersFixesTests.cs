using System.Diagnostics;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// Members, from the hand test of 445c13e: the page loads promptly, "Mark new" and "Not new" change the member's
/// row at once, and a name-only member is offered no "Make organiser" (they can't be one). On its own club.
/// </summary>
public class MembersFixesTests(OwnClubApp app) : IClassFixture<OwnClubApp>
{
    [Fact]
    public async Task Members_loads_promptly_and_not_new_changes_the_row()
    {
        // Times the page itself: signing in and the club's first start (shared with the other tests) come first.
        var page = await app.OrganiserAtAsync("/organiser/members", "/organiser/members");
        var watch = Stopwatch.StartNew();
        await page.ReloadAsync();
        var accounts = page.GetByRole(AriaRole.List, new() { Name = "Account holders" });
        await Assertions.Expect(accounts).ToBeVisibleAsync(new() { Timeout = 3000 });
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(8), $"Members took {watch.Elapsed.TotalSeconds:0.0}s to show.");
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();

        var row = accounts.GetByRole(AriaRole.Listitem).First;
        var mark = row.GetByRole(AriaRole.Button, new() { NameRegex = new System.Text.RegularExpressions.Regex("^Mark new: .+$") });
        // The page is live while the members are still being read: look for the button only once the row has come.
        await Assertions.Expect(row.GetByRole(AriaRole.Button, new() { NameRegex = new System.Text.RegularExpressions.Regex("^(Mark|Not) new: ") })).ToBeVisibleAsync();
        if (await mark.CountAsync() == 1)
        {
            await mark.ClickAsync();
        }

        await Assertions.Expect(row.Locator(".badge")).ToHaveTextAsync("New", new() { Timeout = 10000 });
        await row.GetByRole(AriaRole.Button, new() { NameRegex = new System.Text.RegularExpressions.Regex("^Not new: ") }).ClickAsync();
        await Assertions.Expect(row.Locator(".badge")).ToHaveCountAsync(0, new() { Timeout = 10000 });
        await Assertions.Expect(mark).ToBeVisibleAsync();
    }

    [Fact]
    public async Task A_name_only_member_is_not_offered_make_organiser()
    {
        var page = await app.OrganiserAtAsync("/organiser/members", "/organiser/members");
        await page.GetByLabel("Add a name-only member").FillAsync("Nameonlyorg");
        await page.GetByRole(AriaRole.Button, new() { Name = "Add", Exact = true }).ClickAsync();
        var row = page.GetByRole(AriaRole.List, new() { Name = "Name-only members" }).GetByRole(AriaRole.Listitem).Filter(new() { HasText = "Nameonlyorg" });
        await Assertions.Expect(row).ToBeVisibleAsync();
        await Assertions.Expect(row.GetByRole(AriaRole.Button, new() { Name = "Make organiser: Nameonlyorg" })).ToHaveCountAsync(0);
    }
}
