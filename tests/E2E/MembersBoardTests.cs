using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// Board 10, Members (organiser): the club link card, the name-only members' grid with merge, and the dark
/// account holders card, on a desktop and on a phone.
/// </summary>
[Collection(AppCollection.Name)]
public class MembersBoardTests(RunningApp app)
{
    [Theory]
    [InlineData(1280, 900, "members-1280.png")]
    [InlineData(375, 812, "members-375.png")]
    public async Task Members_page_shows_the_board_layout(int width, int height, string shot)
    {
        var page = await (await app.Browser.NewContextAsync(new() { ViewportSize = new() { Width = width, Height = height } })).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + "/organiser/members");
        await page.GetByRole(AriaRole.Button, new() { Name = "Alex Organiser" }).ClickAsync();
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();

        await Assertions.Expect(page.Locator("section.mb-link")).ToContainTextAsync("Club link");
        await Assertions.Expect(page.GetByRole(AriaRole.Textbox, new() { Name = "Club link", Exact = true })).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("ul.mb-names[aria-label='Name-only members']")).ToBeVisibleAsync();
        var accounts = page.Locator("section.mb-accounts");
        await Assertions.Expect(accounts.GetByRole(AriaRole.List, new() { Name = "Account holders" })).ToContainTextAsync("Alex Organiser");
        await Assertions.Expect(page.GetByLabel("Add a name-only member")).ToBeVisibleAsync();

        // Mark new stays on Members (the Policies page's "Mark new" lands here).
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Mark Alex Organiser new to the club" }).Or(
            page.GetByRole(AriaRole.Button, new() { Name = "Alex Organiser is no longer new" }))).ToBeVisibleAsync();

        // Organisers can't open a member's settings (T243): no Settings link beside anyone.
        await Assertions.Expect(page.GetByRole(AriaRole.Link, new() { Name = "Settings", Exact = true })).ToHaveCountAsync(0);
        await Assertions.Expect(page.Locator("a[href*='/settings']")).ToHaveCountAsync(0);

        // Nothing spills sideways on a phone.
        Assert.True(await page.EvaluateAsync<bool>("document.documentElement.scrollWidth <= window.innerWidth + 1"));

        if ((Environment.GetEnvironmentVariable("ORG_SHOTS") ?? Environment.GetEnvironmentVariable("MB_SHOTS")) is { Length: > 0 } folder)
        {
            Directory.CreateDirectory(folder);
            await page.ScreenshotAsync(new() { Path = Path.Combine(folder, shot), FullPage = true });
        }

        // The old page and its operations are gone.
        var someone = Guid.NewGuid();
        var old = await page.GotoAsync(app.BaseUrl + $"/organiser/members/{someone}/settings");
        Assert.Contains(old!.Status, new[] { 403, 404 });
        var api = app.BaseUrl + $"/api/members/{someone}/";
        Assert.Contains((await page.APIRequest.GetAsync(api + "settings")).Status, new[] { 403, 404, 405 });
        Assert.Contains((await page.APIRequest.PutAsync(api + "name", new() { DataObject = new { name = "X" } })).Status, new[] { 403, 404, 405 });
        Assert.Contains((await page.APIRequest.PutAsync(api + "emails", new() { DataObject = new { kind = "VotingOpen", on = false } })).Status, new[] { 403, 404, 405 });
    }
}
