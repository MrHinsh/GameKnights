using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// The Admin pages as drawn (boards 25 to 30; T191 to T195, T227), on a desktop and a phone, for a system admin
/// (Alex ran first run); another organiser (Blair) is refused each of them. Set ORG_SHOTS to a folder to keep
/// screenshots.
/// </summary>
public class AdminBoardsTests(OwnClubApp app) : IClassFixture<OwnClubApp>
{
    [Theory]
    [InlineData(1280, 900)]
    [InlineData(375, 812)]
    public async Task Theme_shows_each_theme_with_its_preview_and_Save_theme(int width, int height)
    {
        var page = await AdminAtAsync("/admin/theme", width, height);

        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Theme");
        await Assertions.Expect(page.Locator(".crumb")).ToHaveTextAsync("Admin › Theme");
        var pick = page.GetByRole(AriaRole.Region, new() { Name = "Club theme" });
        await Assertions.Expect(pick.Locator(".ad-theme")).ToHaveCountAsync(2);
        await Assertions.Expect(pick.Locator(".ad-preview")).ToHaveCountAsync(2);
        await Assertions.Expect(pick.Locator(".ad-pill-current")).ToHaveCountAsync(1);
        await Assertions.Expect(pick.GetByRole(AriaRole.Button, new() { Name = "Save theme" })).ToBeDisabledAsync();

        await pick.Locator(".ad-theme:not(:has(.ad-pill-current)) input").CheckAsync();
        await Assertions.Expect(pick.GetByRole(AriaRole.Button, new() { Name = "Save theme" })).ToBeEnabledAsync();
        await pick.GetByRole(AriaRole.Button, new() { Name = "Cancel" }).ClickAsync();
        await Assertions.Expect(pick.GetByRole(AriaRole.Button, new() { Name = "Save theme" })).ToBeDisabledAsync();

        await NoSidewaysScrollAsync(page);
        await Shot(page, $"admin-theme-{width}.png");
    }

    [Theory]
    [InlineData("/admin/theme")]
    public async Task Another_organiser_is_refused(string path)
    {
        var page = await (await app.Browser.NewContextAsync()).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + path);
        await page.GetByRole(AriaRole.Button, new() { Name = "Blair Organiser" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Not for you" })).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator(".ad-page")).ToHaveCountAsync(0);
    }

    private async Task<IPage> AdminAtAsync(string path, int width, int height)
    {
        var page = await app.OrganiserAtAsync(path, path);
        await page.SetViewportSizeAsync(width, height);
        return page;
    }

    private static async Task NoSidewaysScrollAsync(IPage page) =>
        Assert.True(await page.EvaluateAsync<bool>("document.documentElement.scrollWidth <= innerWidth"), "The page scrolls sideways.");

    private static async Task Shot(IPage page, string name)
    {
        if (Environment.GetEnvironmentVariable("ORG_SHOTS") is { Length: > 0 } folder)
        {
            Directory.CreateDirectory(folder);
            await page.ScreenshotAsync(new() { Path = Path.Combine(folder, name), FullPage = true });
        }
    }
}
