using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// Boards 12 to 15, Nights and series (organiser): the series list and editor, the one-off night form, and
/// night control, on a desktop and on a phone, where night control picks the night from a list box.
/// </summary>
[Collection(AppCollection.Name)]
public class NightsAndSeriesBoardTests(RunningApp app)
{
    [Theory]
    [InlineData(1280, 900, "series-1280.png")]
    [InlineData(375, 812, "series-375.png")]
    public async Task Series_page_shows_the_board_layout(int width, int height, string shot)
    {
        var page = await OrganiserAsync("/organiser/series", width, height);

        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Your series" })).ToBeVisibleAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "New series" }).ClickAsync();
        var repeats = page.GetByLabel("Repeats");
        await Assertions.Expect(repeats.Locator("option")).ToHaveTextAsync(["Every week", "Every other week"]);
        await Assertions.Expect(page.GetByLabel("Attendee limit")).ToHaveCountAsync(0);
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Phase schedule" })).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByLabel(new System.Text.RegularExpressions.Regex("^Use the club defaults"))).ToBeCheckedAsync();

        await ShotAsync(page, shot);
    }

    [Theory]
    [InlineData(1280, 900, "oneoff-1280.png")]
    [InlineData(375, 812, "oneoff-375.png")]
    public async Task One_off_night_page_shows_the_board_layout(int width, int height, string shot)
    {
        var page = await OrganiserAsync("/organiser/nights/new", width, height);

        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "The night" })).ToBeVisibleAsync();
        foreach (var label in new[] { "Name", "Date", "Starts", "Ends", "Venue" })
        {
            await Assertions.Expect(page.GetByLabel(label, new() { Exact = true })).ToBeVisibleAsync();
        }

        await Assertions.Expect(page.GetByLabel("Attendee limit")).ToHaveCountAsync(0);
        await Assertions.Expect(page.GetByRole(AriaRole.Link, new() { Name = "Cancel" })).ToHaveAttributeAsync("href", "/organiser/series");

        await ShotAsync(page, shot);
    }

    [Theory]
    [InlineData(1280, 900, "nightcontrol-1280.png")]
    [InlineData(375, 812, "nightcontrol-375.png")]
    public async Task Night_control_shows_the_board_layout(int width, int height, string shot)
    {
        var page = await OrganiserAsync("/organiser/nights", width, height);
        await SeriesJourneyTests.PhasesSetUpAsync(page);

        var phone = width < 640;
        await Assertions.Expect(page.GetByRole(AriaRole.Navigation, new() { Name = "Upcoming nights" })).ToBeVisibleAsync(new() { Visible = !phone });
        await Assertions.Expect(page.GetByLabel("Night", new() { Exact = true })).ToBeVisibleAsync(new() { Visible = phone });
        await Assertions.Expect(page.Locator(".phase-row[aria-label='Host call']")).ToBeVisibleAsync();

        // Moving asks for the date only once "Move" is chosen.
        await Assertions.Expect(page.GetByLabel("Move to")).ToHaveCountAsync(0);
        await page.GetByRole(AriaRole.Button, new() { Name = phone ? "Move night" : "Move to another date" }).ClickAsync();
        await Assertions.Expect(page.GetByLabel("Move to")).ToBeVisibleAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Keep the date" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = phone ? "Cancel night" : "Cancel this night" })).ToBeVisibleAsync();

        await ShotAsync(page, shot);
    }

    private async Task<IPage> OrganiserAsync(string path, int width, int height)
    {
        var options = width < 640
            ? new BrowserNewContextOptions { ViewportSize = new() { Width = width, Height = height }, HasTouch = true, IsMobile = true }
            : new BrowserNewContextOptions { ViewportSize = new() { Width = width, Height = height } };
        var page = await (await app.Browser.NewContextAsync(options)).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + path);
        await page.GetByRole(AriaRole.Button, new() { Name = "Alex Organiser" }).ClickAsync();
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        return page;
    }

    private static async Task ShotAsync(IPage page, string shot)
    {
        // Nothing spills sideways on a phone.
        Assert.True(await page.EvaluateAsync<bool>("document.documentElement.scrollWidth <= window.innerWidth + 1"));

        if (Environment.GetEnvironmentVariable("ORG_SHOTS") is { Length: > 0 } folder)
        {
            Directory.CreateDirectory(folder);
            await page.ScreenshotAsync(new() { Path = Path.Combine(folder, shot), FullPage = true });
        }
    }
}
