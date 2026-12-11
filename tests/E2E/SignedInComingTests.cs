using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// UX-0002 (FR-055d): a signed-in member never sees "No account needed. Add your name"; once coming, they see
/// only their own status with Change picks and Can't make it. A browser with no name still gets the copy.
/// </summary>
[Collection(AppCollection.Name)]
public class SignedInComingTests(RunningApp app)
{
    [Theory]
    [InlineData(1280, 900)]
    [InlineData(375, 812)]
    public async Task A_signed_in_member_who_is_coming_sees_only_their_own_status(int width, int height)
    {
        var page = await (await app.Browser.NewContextAsync(new() { ViewportSize = new() { Width = width, Height = height } })).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + "/sign-in");
        await page.GetByRole(AriaRole.Button, new() { Name = "Dana Player" }).ClickAsync();
        await Assertions.Expect(page.Locator("#main")).ToBeAttachedAsync();
        await page.GotoAsync(app.BaseUrl + "/");
        await page.GetByRole(AriaRole.Link, new() { Name = "See who's coming and pick games" }).ClickAsync();
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        await ClaimStep.AnswerNoneAsync(page, app.BaseUrl);

        var box = page.Locator("aside.gn-coming");
        await Assertions.Expect(box).Not.ToContainTextAsync("No account needed");
        await Assertions.Expect(box.GetByLabel("Not on the list? Type your name")).ToHaveCountAsync(0);

        var coming = box.GetByRole(AriaRole.Button, new() { Name = "I'm coming" });
        if (await coming.CountAsync() > 0)
        {
            await coming.ClickAsync();
            await page.GoBackAsync();
            await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        }

        await Assertions.Expect(box).ToContainTextAsync("You're coming.");
        await Assertions.Expect(box.GetByRole(AriaRole.Link, new() { Name = "Change picks" })).ToHaveAttributeAsync("href", new System.Text.RegularExpressions.Regex("/picks/"));
        await Assertions.Expect(box.GetByRole(AriaRole.Button, new() { Name = "Can't make it" })).ToBeVisibleAsync();
        await Assertions.Expect(box).Not.ToContainTextAsync("No account needed");

        // Can't make it takes the name off; I'm coming puts it back (and leaves the club as it was).
        await box.GetByRole(AriaRole.Button, new() { Name = "Can't make it" }).ClickAsync();
        await Assertions.Expect(box.GetByRole(AriaRole.Button, new() { Name = "I'm coming" })).ToBeVisibleAsync();
        await box.GetByRole(AriaRole.Button, new() { Name = "I'm coming" }).ClickAsync();
        await page.WaitForURLAsync(new System.Text.RegularExpressions.Regex("/picks/"));
    }

    [Fact]
    public async Task A_browser_with_no_name_is_still_asked_to_add_it()
    {
        var page = await (await app.Browser.NewContextAsync()).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + app.ClubLinkPath);
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        var night = page.Locator("a[href*='/nights/']").First;
        if (await night.CountAsync() > 0 && !page.Url.Contains("/nights/", StringComparison.Ordinal))
        {
            await night.ClickAsync();
        }

        await Assertions.Expect(page.Locator("aside.gn-coming")).ToContainTextAsync("No account needed");
    }
}
