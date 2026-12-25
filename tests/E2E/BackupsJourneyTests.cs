using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// J23, board 29 (T195, T213): a system admin sees the schedule and the backups, takes one now, and restores it by
/// typing the club's name; the site as it was is backed up first, so nothing is lost. On a desktop and a phone, on its
/// own club so the restore touches no other test. Another organiser is refused (AdminBoardsTests). Set ORG_SHOTS to a
/// folder to keep screenshots.
/// </summary>
public class BackupsJourneyTests(OwnClubApp app) : IClassFixture<OwnClubApp>
{
    [Theory]
    [InlineData(1280, 900)]
    [InlineData(375, 812)]
    public async Task A_system_admin_takes_a_backup_and_restores_it_keeping_a_backup_of_the_site_as_it_was(int width, int height)
    {
        var page = await app.OrganiserAtAsync("/admin/backups", "/admin/backups");
        await page.SetViewportSizeAsync(width, height);

        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Backups");
        await Assertions.Expect(page.Locator(".crumb")).ToHaveTextAsync("Admin › Backups");
        var schedule = page.GetByRole(AriaRole.Region, new() { Name = "Schedule" });
        await Assertions.Expect(schedule.GetByLabel("How often")).ToBeVisibleAsync();
        await Assertions.Expect(schedule.GetByLabel("Keep for (days)")).ToBeVisibleAsync();
        await Assertions.Expect(schedule).ToContainTextAsync(new Regex(@"Next backup: \w+day \d+ \w+, \d\d:\d\d\. Backups older than \d+ days are removed\."));
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true })).ToHaveCountAsync(0);

        var list = page.GetByRole(AriaRole.Region, new() { Name = "Backups", Exact = true });
        var taken = list.GetByRole(AriaRole.Row).Filter(new() { HasText = "Taken by Alex Organiser" });
        var before = await taken.CountAsync();
        await list.GetByRole(AriaRole.Button, new() { Name = "Take a backup now" }).ClickAsync();
        // A copy of the whole database can take a while on a busy machine.
        await Assertions.Expect(page.Locator(".sr-status")).ToHaveTextAsync("Backup taken.", new() { Timeout = 30_000 });
        await Assertions.Expect(taken).ToHaveCountAsync(before + 1);

        // Restore the newest backup taken by Alex: confirmed only by the club's name.
        var row = taken.First;
        var when = (await row.GetByRole(AriaRole.Rowheader).InnerTextAsync()).Trim();
        await row.GetByRole(AriaRole.Button, new() { Name = "Restore the backup of " + when }).ClickAsync();
        var restore = page.GetByRole(AriaRole.Region, new() { Name = $"Restore the backup of {when}?" });
        await Assertions.Expect(restore).ToContainTextAsync("A backup of the site as it is now is taken first, so you can undo this.");
        var name = restore.GetByLabel(new Regex("^Type the club's name to confirm: "));
        var club = Regex.Match(await restore.Locator("label[for=bk-name]").InnerTextAsync(), "confirm: (.+)$").Groups[1].Value.Trim();
        // A wrong name is refused on the click; the button is never left disabled waiting for the field to blur
        // (retest of 0.0.357).
        await name.FillAsync(club[..^2]);
        await restore.GetByRole(AriaRole.Button, new() { Name = "Restore", Exact = true }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Alert)).ToContainTextAsync("Type the club's name");

        await NoSidewaysScrollAsync(page);
        await Shot(page, $"admin-backups-{width}.png");

        var beforeRestore = list.GetByRole(AriaRole.Row).Filter(new() { HasText = "Before a restore by Alex Organiser" });
        var kept = await beforeRestore.CountAsync();
        // Typed key by key and clicked straight away, as a person does, without leaving the field first.
        await name.FillAsync("");
        await name.PressSequentiallyAsync(club);
        await restore.GetByRole(AriaRole.Button, new() { Name = "Restore", Exact = true }).ClickAsync();

        await Assertions.Expect(page.Locator(".sr-status")).ToContainTextAsync($"Restored the backup of {when}.");
        await Assertions.Expect(restore).ToHaveCountAsync(0);
        // Nothing is lost: the site as it was before the restore is now a backup of its own.
        await Assertions.Expect(beforeRestore).ToHaveCountAsync(kept + 1);

        // The site still works after the restore: the page loads afresh.
        await page.ReloadAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Backups");
        await Assertions.Expect(beforeRestore).ToHaveCountAsync(kept + 1);
    }

    [Theory]
    [InlineData(1280, 900)]
    public async Task Take_a_backup_now_can_be_seen_and_no_admin_class_looks_like_an_advert(int width, int height)
    {
        var page = await app.OrganiserAtAsync("/admin/backups", "/admin/backups");
        await page.SetViewportSizeAsync(width, height);
        await Assertions.Expect(page.GetByRole(AriaRole.Region, new() { Name = "Backups", Exact = true })
            .GetByRole(AriaRole.Button, new() { Name = "Take a backup now" })).ToBeVisibleAsync();

        // Ad blockers hide elements whose class starts "ad-" (".ad-head", ".ad-banner"): the live site's
        // "Take a backup now" sat in div.ad-actions.ad-head and was display:none in a browser with one.
        foreach (var path in new[] { "/admin/backups", "/admin/theme", "/admin/email", "/admin/import", "/admin/export", "/admin/people" })
        {
            await page.GotoAsync(app.BaseUrl + path);
            await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
            var advertLike = await page.EvaluateAsync<string[]>("() => [...document.querySelectorAll('[class]')].flatMap(e => [...e.classList]).filter(c => /^ad[-_]/.test(c))");
            Assert.True(advertLike.Length == 0, $"{path} has classes an ad blocker hides: {string.Join(", ", advertLike.Distinct())}");
        }
    }

    [Fact]
    public async Task The_schedule_is_changed_and_saved()
    {
        var page = await app.OrganiserAtAsync("/admin/backups", "/admin/backups");
        var schedule = page.GetByRole(AriaRole.Region, new() { Name = "Schedule" });

        await schedule.GetByLabel("How often").SelectOptionAsync("Weekly");
        await schedule.Locator("#bk-day").SelectOptionAsync("Thursday");
        await schedule.Locator("#bk-keep").FillAsync("21");
        await page.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).ClickAsync();

        await Assertions.Expect(page.Locator(".sr-status")).ToHaveTextAsync("Schedule saved.");
        await Assertions.Expect(schedule).ToContainTextAsync(new Regex(@"Next backup: Thursday \d+ \w+, \d\d:\d\d"));
        await page.ReloadAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Region, new() { Name = "Schedule" }).GetByLabel("How often")).ToHaveValueAsync("Weekly");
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
