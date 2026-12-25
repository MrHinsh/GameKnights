using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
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
        // Board S3, B-12: on a phone the Admin page selector names the page in place of the crumb.
        await (width >= 768
            ? Assertions.Expect(page.Locator(".crumb")).ToHaveTextAsync("Admin › Theme")
            : Assertions.Expect(page.GetByRole(AriaRole.Combobox, new() { Name = "Admin", Exact = true })).ToHaveValueAsync("/admin/theme"));
        var pick = page.GetByRole(AriaRole.Region, new() { Name = "Club theme" });
        await Assertions.Expect(pick.Locator(".adm-theme")).ToHaveCountAsync(2);
        await Assertions.Expect(pick.Locator(".adm-preview")).ToHaveCountAsync(2);
        await Assertions.Expect(pick.Locator(".adm-pill-current")).ToHaveCountAsync(1);
        // Board S1: Save theme is on the save bar, shown only once another theme is chosen.
        var bar = page.GetByRole(AriaRole.Region, new() { Name = "Unsaved changes" });
        await Assertions.Expect(bar).ToBeHiddenAsync();

        await pick.Locator(".adm-theme:not(:has(.adm-pill-current)) input").CheckAsync();
        await Assertions.Expect(bar.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true })).ToBeEnabledAsync();
        await Assertions.Expect(pick.Locator(".changed-mark")).ToHaveCountAsync(1);
        await bar.GetByRole(AriaRole.Button, new() { Name = "Cancel" }).ClickAsync();
        await Assertions.Expect(bar).ToBeHiddenAsync();

        await NoSidewaysScrollAsync(page);
        await Shot(page, $"admin-theme-{width}.png");
    }

    /// <summary>Board S3, B-12 (T049): under 768px the Admin side menu is an "Admin" selector (the board's label) that opens the page on change.</summary>
    [Theory]
    [InlineData(1280, 900)]
    [InlineData(768, 900)]
    [InlineData(700, 900)]
    [InlineData(390, 844)]
    [InlineData(320, 700)]
    public async Task On_a_phone_the_Admin_side_menu_is_an_Admin_page_selector(int width, int height)
    {
        var page = await AdminAtAsync("/admin/theme", width, height);
        var pick = page.GetByRole(AriaRole.Combobox, new() { Name = "Admin", Exact = true });
        if (width >= 768)
        {
            await Assertions.Expect(pick).ToBeHiddenAsync();
            await Assertions.Expect(page.GetByRole(AriaRole.Navigation, new() { Name = "Admin" })).ToBeVisibleAsync();
            return;
        }

        await Assertions.Expect(page.GetByRole(AriaRole.Navigation, new() { Name = "Admin" })).ToBeHiddenAsync();
        await Assertions.Expect(page.Locator(".crumb")).ToBeHiddenAsync();
        await Assertions.Expect(pick).ToBeVisibleAsync();
        await Assertions.Expect(pick.Locator("option")).ToHaveTextAsync(["Theme", "Email", "Import", "Export", "Backups", "System admins"]);
        await Assertions.Expect(pick).ToHaveValueAsync("/admin/theme");
        // T049: the selector shows under 768px; the tab bar only at phone width (40rem).
        if (width <= 640)
        {
            await Assertions.Expect(page.GetByRole(AriaRole.Navigation, new() { Name = "Tabs" }).GetByRole(AriaRole.Button, new() { Name = "Me" })).ToHaveClassAsync("active");
        }

        await NoSidewaysScrollAsync(page);
        await Shot(page, $"admin-pick-{width}.png");

        await pick.SelectOptionAsync(new SelectOptionValue { Label = "Backups" });
        await page.WaitForURLAsync(new Regex("/admin/backups$"));
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Backups");
        await Assertions.Expect(page.GetByRole(AriaRole.Combobox, new() { Name = "Admin", Exact = true })).ToHaveValueAsync("/admin/backups");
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
        // Board S1: the save bar is the only Save, hidden until something changes.
        await Assertions.Expect(page.GetByRole(AriaRole.Region, new() { Name = "Unsaved changes" })).ToBeHiddenAsync();
        await account.GetByLabel("Port", new() { Exact = false }).FillAsync("2525");
        await Assertions.Expect(page.GetByRole(AriaRole.Region, new() { Name = "Unsaved changes" }).GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true })).ToBeVisibleAsync();
        await page.GetByRole(AriaRole.Region, new() { Name = "Unsaved changes" }).GetByRole(AriaRole.Button, new() { Name = "Cancel" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Region, new() { Name = "Unsaved changes" })).ToBeHiddenAsync();

        await NoSidewaysScrollAsync(page);
        await Shot(page, $"admin-email-{width}.png");
    }

    /// <summary>The save bar slides in, but Save is there from the moment something changes: it doesn't wait for a slow browser to draw the slide.</summary>
    [Fact]
    public async Task Save_is_there_as_soon_as_something_changes_however_slowly_the_bar_slides_in()
    {
        var page = await AdminAtAsync("/admin/email", 1280, 900);
        var port = page.GetByRole(AriaRole.Region, new() { Name = "Mail account" }).GetByLabel("Port", new() { Exact = false });
        await Assertions.Expect(port).ToBeVisibleAsync();
        // A browser too busy to draw: animations stand still.
        var browser = await page.Context.NewCDPSessionAsync(page);
        await browser.SendAsync("Animation.enable");
        await browser.SendAsync("Animation.setPlaybackRate", new() { ["playbackRate"] = 0 });

        await port.FillAsync("2525");

        await Assertions.Expect(page.GetByText("Port Changed")).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Region, new() { Name = "Unsaved changes" }).GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true })).ToBeVisibleAsync();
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
        await Assertions.Expect(page.Locator(".adm-drop")).ToContainTextAsync("import-small.json");

        await NoSidewaysScrollAsync(page);
        await Shot(page, $"admin-import-{width}.png");

        await page.GetByRole(AriaRole.Button, new() { Name = "Cancel" }).ClickAsync();
        await Assertions.Expect(check).ToHaveCountAsync(0);
    }

    [Theory]
    [InlineData(1280, 900)]
    [InlineData(375, 812)]
    public async Task Export_shows_what_the_file_holds_and_downloads_it(int width, int height)
    {
        var page = await AdminAtAsync("/admin/export", width, height);

        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Export");
        var ex = page.GetByRole(AriaRole.Region, new() { Name = "Export the club's data" });
        await Assertions.Expect(ex.Locator(".facts span")).ToHaveCountAsync(4);
        await Assertions.Expect(ex.Locator(".facts span").First).ToHaveTextAsync(new Regex(@"^\d+ (person|people)$"));
        await Assertions.Expect(ex).ToContainTextAsync(new Regex(@"Saved as [a-z0-9-]+-\d{4}-\d{2}-\d{2}-\d{6}Z\.json"));

        await NoSidewaysScrollAsync(page);
        await Shot(page, $"admin-export-{width}.png");

        // The file is in the club import's shape, so the import can read it.
        var download = await page.RunAndWaitForDownloadAsync(() => ex.GetByRole(AriaRole.Link, new() { Name = "Download export" }).ClickAsync());
        Assert.EndsWith(".json", download.SuggestedFilename);
        using var json = System.Text.Json.JsonDocument.Parse(await File.ReadAllTextAsync((await download.PathAsync())!, TestContext.Current.CancellationToken));
        Assert.False(string.IsNullOrEmpty(json.RootElement.GetProperty("club").GetProperty("name").GetString()));
        Assert.Contains("Alex Organiser", json.RootElement.GetProperty("members").EnumerateArray().Select(m => m.GetString()));
    }

    [Theory]
    [InlineData(1280, 900)]
    [InlineData(375, 812)]
    public async Task System_admins_lists_them_adds_one_and_removes_one(int width, int height)
    {
        // R02 (approved 2026-12-14): one card per system admin, named confirmation to add or remove.
        var page = await AdminAtAsync("/admin/people", width, height);

        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("System admins");
        // Board S3, B-12: on a phone the Admin page selector names the page in place of the crumb.
        await (width >= 768
            ? Assertions.Expect(page.Locator(".crumb")).ToHaveTextAsync("Admin › System admins")
            : Assertions.Expect(page.GetByRole(AriaRole.Combobox, new() { Name = "Admin", Exact = true })).ToHaveValueAsync("/admin/people"));
        var now = page.Locator("section[aria-labelledby=now]");
        var cards = now.Locator("li.adm-person");
        await Assertions.Expect(cards.Filter(new() { HasText = "Alex Organiser" })).ToContainTextAsync("You");
        var before = await cards.CountAsync();
        await Assertions.Expect(now.GetByRole(AriaRole.Heading, new() { Level = 2 })).ToHaveTextAsync($"System admins ({before})");

        // An email reads on one line at phone width: not wrapped letter by letter.
        var email = cards.First.Locator(".adm-email");
        var box = await email.BoundingBoxAsync();
        Assert.True(box is { Width: > 150 }, $"the email is {box?.Width}px wide at {width}px");

        var add = page.GetByRole(AriaRole.Region, new() { Name = "Add a system admin" });
        await add.GetByLabel("Club member with an account").SelectOptionAsync(new SelectOptionValue { Label = "Dana Player" });
        await add.GetByRole(AriaRole.Button, new() { Name = "Review addition" }).ClickAsync();
        await add.GetByRole(AriaRole.Group, new() { Name = "Confirm addition" }).GetByRole(AriaRole.Button, new() { Name = "Add Dana Player as system admin" }).ClickAsync();
        await Assertions.Expect(now.GetByRole(AriaRole.Heading, new() { Level = 2 })).ToHaveTextAsync($"System admins ({before + 1})");
        await Assertions.Expect(now.GetByRole(AriaRole.Button, new() { Name = "Remove: Alex Organiser" })).ToBeEnabledAsync();
        // Name-only members can't be picked.
        await Assertions.Expect(add.GetByLabel("Club member with an account").Locator("option", new() { HasText = "Harper" })).ToHaveCountAsync(0);

        await Shot(page, $"admin-system-admins-{width}.png");

        await now.GetByRole(AriaRole.Button, new() { Name = "Remove: Dana Player" }).ClickAsync();
        await now.GetByRole(AriaRole.Group, new() { Name = "Confirm removal" }).GetByRole(AriaRole.Button, new() { Name = "Remove Dana Player as system admin" }).ClickAsync();
        await Assertions.Expect(now.GetByRole(AriaRole.Heading, new() { Level = 2 })).ToHaveTextAsync($"System admins ({before})");
        await NoSidewaysScrollAsync(page);
    }

    [Fact]
    public async Task The_last_system_admin_cannot_be_removed()
    {
        // Remove every other system admin, then the last one's Remove is off, says why, and is refused.
        var page = await AdminAtAsync("/admin/people", 1280, 900);
        var now = page.Locator("section[aria-labelledby=now]");
        var cards = now.Locator("li.adm-person");
        await Assertions.Expect(cards.Filter(new() { HasText = "Alex Organiser" })).ToBeVisibleAsync();
        for (var left = await cards.CountAsync(); left > 1; left--)
        {
            await cards.Filter(new() { HasNotText = "Alex Organiser" }).First.GetByRole(AriaRole.Button).ClickAsync();
            await now.GetByRole(AriaRole.Group, new() { Name = "Confirm removal" }).GetByRole(AriaRole.Button).First.ClickAsync();
            await Assertions.Expect(cards).ToHaveCountAsync(left - 1);
        }

        await Assertions.Expect(now.GetByRole(AriaRole.Heading, new() { Level = 2 })).ToHaveTextAsync("System admins (1)");
        await Assertions.Expect(now.GetByRole(AriaRole.Button, new() { Name = "Remove: Alex Organiser" })).ToBeDisabledAsync();
        await Assertions.Expect(now).ToContainTextAsync("Add another system admin before removing yourself.");

        Guid alex;
        using (var scope = app.Services.CreateScope())
        {
            alex = (await scope.ServiceProvider.GetRequiredService<GameKnights.People.Contracts.IPeopleQueries>().GetAccountsAsync(TestContext.Current.CancellationToken))
                .Single(p => p.DisplayName == "Alex Organiser").Id.Value;
        }
        var refused = await page.APIRequest.DeleteAsync(app.BaseUrl + "/api/admin/system-admins/" + alex);
        Assert.Equal(409, refused.Status);
    }

    [Theory]
    [InlineData("/admin/theme")]
    [InlineData("/admin/email")]
    [InlineData("/admin/import")]
    [InlineData("/admin/export")]
    [InlineData("/admin/backups")]
    [InlineData("/admin/people")]
    public async Task Another_organiser_is_refused(string path)
    {
        var page = await (await app.Browser.NewContextAsync()).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + path);
        await page.GetByRole(AriaRole.Button, new() { Name = "Blair Organiser" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Not for you" })).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator(".adm-page")).ToHaveCountAsync(0);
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
