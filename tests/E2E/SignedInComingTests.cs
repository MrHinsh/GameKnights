using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// UX-0002 (FR-055d): a signed-in member never sees "No account needed. Add your name"; once coming, they see
/// only their own status: "You're coming ✓" with Change (the withdraw sheet) and "Pick your games →". A browser with no name still gets the copy.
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

        var box = page.Locator(".np-hero");
        await Assertions.Expect(box).Not.ToContainTextAsync("No account needed");
        await Assertions.Expect(page.GetByRole(AriaRole.Combobox, new() { Name = "Your name" })).ToHaveCountAsync(0);

        // Voting is open, so signing up is picking (T200): "I'm coming" in the hero (board 1c) opens the picks page, whose Save signs up.
        Assert.Equal(0, await box.GetByRole(AriaRole.Button, new() { Name = "I'm coming" }).CountAsync());
        var pick = box.GetByRole(AriaRole.Link, new() { Name = "I'm coming" });
        if (await pick.CountAsync() > 0)
        {
            await SignUpByPickingAsync(page, pick);
        }

        await Assertions.Expect(box).ToContainTextAsync("You're coming ✓");

        // An account holder's row has a drawn padlock with a text alternative, not an emoji (T210).
        var me = page.Locator(width < 768 ? ".np-person.np-me" : "tr.np-me td").First;
        await Assertions.Expect(me.Locator("svg.has-account")).ToHaveCountAsync(1);
        await Assertions.Expect(me).ToContainTextAsync("(has an account)");
        await Assertions.Expect(me).Not.ToContainTextAsync("🔒");
        await Assertions.Expect(box.GetByRole(AriaRole.Link, new() { Name = "Pick your games →" })).ToHaveAttributeAsync("href", new System.Text.RegularExpressions.Regex("/picks/"));
        await Assertions.Expect(box.GetByRole(AriaRole.Button, new() { Name = "Change" })).ToBeVisibleAsync();
        await Assertions.Expect(box).Not.ToContainTextAsync("No account needed");

        // Withdrawing in the Change sheet takes the name off; "I'm coming" and Save put it back (and leave the club as it was).
        await box.GetByRole(AriaRole.Button, new() { Name = "Change" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Can't come? Withdraw from this night" }).ClickAsync();
        await Assertions.Expect(box.GetByRole(AriaRole.Link, new() { Name = "I'm coming" })).ToBeVisibleAsync();
        await SignUpByPickingAsync(page, box.GetByRole(AriaRole.Link, new() { Name = "I'm coming" }));
        await Assertions.Expect(box).ToContainTextAsync("You're coming ✓");
    }

    /// <summary>Opens the picks page from the night and saves (with no picks, Save just signs the person up), back on the night.</summary>
    private static async Task SignUpByPickingAsync(IPage page, ILocator pick)
    {
        await pick.ClickAsync();
        await page.WaitForURLAsync(new System.Text.RegularExpressions.Regex("/picks/"));
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        // By keyboard: with no picks the button can sit under the phone's tab bar, which a person scrolls past.
        await page.GetByRole(AriaRole.Button, new() { Name = "Save picks" }).FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        await page.WaitForURLAsync(new System.Text.RegularExpressions.Regex("/nights/[0-9a-f-]+(\\?|$)"));
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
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
            // Wait for the night's own page, not the list it came from, before looking for the box.
            await page.WaitForURLAsync(new System.Text.RegularExpressions.Regex("/nights/[0-9a-f-]+(\\?|$)"));
            await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        }

        await page.Locator(".np-hero").GetByRole(AriaRole.Button, new() { Name = "I'm coming" }).ClickAsync(new() { Timeout = 15000 });
        await Assertions.Expect(page.GetByRole(AriaRole.Dialog, new() { Name = "Join name" })).ToContainTextAsync("No account needed");
    }
}
