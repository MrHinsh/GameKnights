using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>T099: the organiser chooses the club's theme on its own settings screen, which checks contrast (FR-033, FR-038).</summary>
[Collection(AppCollection.Name)]
public class ThemeJourneyTests(RunningApp app)
{
    [Fact]
    public async Task An_organiser_chooses_the_theme_on_a_screen_that_checks_contrast()
    {
        var page = await (await app.Browser.NewContextAsync()).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + "/organiser/theme");
        await page.GetByRole(AriaRole.Button, new() { Name = "Alex Organiser" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Club theme" })).ToBeVisibleAsync();
        await WaitUntilLive(page);
        await Assertions.Expect(page.GetByRole(AriaRole.Note)).ToContainTextAsync("contrast");

        // Both themes pass WCAG AA (FR-033, FR-038); the check lists each pair of colours.
        await Assertions.Expect(page.GetByText("Passes the contrast check")).ToHaveCountAsync(2);
        await page.GetByLabel("SSBG (dark)", new() { Exact = false }).CheckAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Contrast check: SSBG" })).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Row).Filter(new() { HasText = "Errors on their panel" })).ToContainTextAsync("Passes");

        // The dashboard links here instead of choosing the theme itself.
        await page.GotoAsync(app.BaseUrl + "/organiser");
        await Assertions.Expect(page.GetByRole(AriaRole.Link, new() { Name = "Choose the club theme" })).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByLabel("Theme")).ToHaveCountAsync(0);
    }

    private static Task WaitUntilLive(IPage page) =>
        Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
}
