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
    [InlineData(1280, 900)]
    [InlineData(375, 812)]
    public async Task Email_shows_the_mail_account_and_email_on_or_off(int width, int height)
    {
        var page = await AdminAtAsync("/admin/email", width, height);

        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Email");
        var account = page.GetByRole(AriaRole.Region, new() { Name = "Mail account" });
        foreach (var label in new[] { "Mail server", "Port", "Send from", "User name (optional)", "Password (optional)", "Use a secure connection (TLS)" })
        {
            await Assertions.Expect(account.GetByLabel(label, new() { Exact = true })).ToBeVisibleAsync();
        }

        var onOff = page.GetByRole(AriaRole.Region, new() { Name = "Email on or off" });
        await Assertions.Expect(onOff.GetByRole(AriaRole.Switch, new() { Name = "Email is on" })).ToBeVisibleAsync();
        await Assertions.Expect(onOff.GetByRole(AriaRole.Button, new() { Name = "Send a test email to me" })).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Save email setup" })).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Cancel" })).ToBeVisibleAsync();

        await NoSidewaysScrollAsync(page);
        await Shot(page, $"admin-email-{width}.png");
    }

    [Theory]
    [InlineData(1280, 900)]
    [InlineData(375, 812)]
    public async Task Import_shows_the_warning_the_file_and_what_will_be_imported(int width, int height)
    {
        var page = await AdminAtAsync("/admin/import", width, height);

        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Import");
        await Assertions.Expect(page.GetByRole(AriaRole.Note).Filter(new() { HasText = "Real names never go on this site." })).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "1. Choose the file" })).ToBeVisibleAsync();

        // A preview changes nothing: the file's nights, its people and the counts, then Import or Cancel.
        await page.GetByLabel("Club data file").SetInputFilesAsync(ImportApp.FilePath);
        var check = page.GetByRole(AriaRole.Region, new() { Name = "2. Check what will be imported" });
        await Assertions.Expect(check.GetByRole(AriaRole.Table, new() { Name = "Nights in the file" })).ToBeVisibleAsync();
        await Assertions.Expect(check).ToContainTextAsync("People in the file:");
        await Assertions.Expect(check.GetByRole(AriaRole.Table, new() { Name = "Import preview" })).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Import", Exact = true })).ToBeEnabledAsync();
        await Assertions.Expect(page.Locator(".ad-drop")).ToContainTextAsync("import-small.json");

        await NoSidewaysScrollAsync(page);
        await Shot(page, $"admin-import-{width}.png");

        await page.GetByRole(AriaRole.Button, new() { Name = "Cancel" }).ClickAsync();
        await Assertions.Expect(check).ToHaveCountAsync(0);
    }

    [Theory]
    [InlineData("/admin/theme")]
    [InlineData("/admin/email")]
    [InlineData("/admin/import")]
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
