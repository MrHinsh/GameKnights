using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// FR-042: an organiser makes a member an organiser from the Members screen, and the promoted person can
/// then open the organiser dashboard on their next request; stepping down is refused below two organisers.
/// The test puts the sample club back as it found it (Alex and Blair organisers, Ellis a member).
/// </summary>
[Collection(AppCollection.Name)]
public class OrganiserRoleJourneyTests(RunningApp app)
{
    [Fact]
    public async Task An_organiser_makes_a_member_an_organiser_who_can_then_open_the_dashboard()
    {
        // Ellis, a member, signs in: the dashboard is for organisers only.
        var ellis = await (await app.Browser.NewContextAsync()).NewPageAsync();
        await ellis.GotoAsync(app.BaseUrl + "/organiser");
        await ellis.GetByRole(AriaRole.Button, new() { Name = "Ellis Player" }).ClickAsync();
        await Assertions.Expect(ellis.Locator("[data-refused=role]")).ToContainTextAsync("organisers only");

        var organiser = await (await app.Browser.NewContextAsync()).NewPageAsync();
        await organiser.GotoAsync(app.BaseUrl + "/organiser/members");
        await organiser.GetByRole(AriaRole.Button, new() { Name = "Alex Organiser" }).ClickAsync();
        await Assertions.Expect(organiser.Locator("[data-live=true]")).ToBeAttachedAsync();
        var accounts = organiser.GetByRole(AriaRole.List, new() { Name = "Account holders" });

        // Name-only members can't be organisers: they are offered no button, and the note says why.
        await Assertions.Expect(organiser.GetByRole(AriaRole.Button, new() { Name = "Make Frankie organiser" })).ToHaveCountAsync(0);
        await Assertions.Expect(organiser.GetByText("Name-only members can't be organisers")).ToBeVisibleAsync();

        await organiser.GetByRole(AriaRole.Button, new() { Name = "Make Ellis Player organiser" }).ClickAsync();
        await Assertions.Expect(Role(accounts, "Ellis Player")).ToHaveTextAsync("Organiser");

        // Everyone is new for their first nights, organisers included (FR-022b): the role does not change it.
        await Assertions.Expect(Row(accounts, "Ellis Player").Locator(".badge")).ToHaveTextAsync("New");
        await Assertions.Expect(Row(accounts, "Alex Organiser").Locator(".badge")).ToHaveTextAsync("New");

        // Ellis's next request carries the new role: the dashboard opens, and home shows the organiser pages.
        await ellis.GotoAsync(app.BaseUrl + "/organiser");
        await Assertions.Expect(ellis.GetByRole(AriaRole.List, new() { Name = "Where the night stands" })).ToBeVisibleAsync();
        await ellis.GotoAsync(app.BaseUrl + "/");
        await Assertions.Expect(ellis.Locator("a.tile[href='/organiser/members']")).ToBeVisibleAsync();

        // Three organisers: Ellis steps down. Two left: neither may step down.
        await organiser.GetByRole(AriaRole.Button, new() { Name = "Step Ellis Player down to member" }).ClickAsync();
        await Assertions.Expect(Role(accounts, "Ellis Player")).ToHaveTextAsync("Member");
        await organiser.GetByRole(AriaRole.Button, new() { Name = "Step Blair Organiser down to member" }).ClickAsync();
        await Assertions.Expect(organiser.GetByRole(AriaRole.Alert)).ToContainTextAsync("at least two organisers");
        await Assertions.Expect(Role(accounts, "Blair Organiser")).ToHaveTextAsync("Organiser");
    }

    private static ILocator Row(ILocator list, string name) =>
        list.GetByRole(AriaRole.Listitem).Filter(new() { HasTextRegex = new System.Text.RegularExpressions.Regex("^\\s*" + System.Text.RegularExpressions.Regex.Escape(name)) });

    private static ILocator Role(ILocator list, string name) => Row(list, name).Locator(".meta");
}
