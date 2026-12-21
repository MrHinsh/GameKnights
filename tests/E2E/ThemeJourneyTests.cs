using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>T099: the organiser chooses the club's theme on its own settings screen, every theme passing AA contrast (FR-033, FR-038).</summary>
[Collection(AppCollection.Name)]
public class ThemeJourneyTests(RunningApp app)
{
    [Fact]
    public async Task An_organiser_chooses_the_theme_on_its_own_screen()
    {
        var page = await (await app.Browser.NewContextAsync()).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + "/admin/theme");
        await page.GetByRole(AriaRole.Button, new() { Name = "Alex Organiser" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Club theme" })).ToBeVisibleAsync();
        await WaitUntilLive(page);
        await Assertions.Expect(page.GetByRole(AriaRole.Region, new() { Name = "Club theme" })).ToContainTextAsync("contrast");

        // Every theme passes WCAG AA (a unit test checks them), so the page shows no contrast table.
        await page.GetByLabel("SSBG (dark)", new() { Exact = false }).CheckAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true })).ToBeEnabledAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Table)).ToHaveCountAsync(0);

        // The dashboard has no Club look section: the theme is chosen here (System admin area, decided 2026-12-09).
        await page.GotoAsync(app.BaseUrl + "/organiser");
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Club look" })).ToHaveCountAsync(0);
        await Assertions.Expect(page.GetByLabel("Theme")).ToHaveCountAsync(0);
    }

    private static Task WaitUntilLive(IPage page) =>
        Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
}
