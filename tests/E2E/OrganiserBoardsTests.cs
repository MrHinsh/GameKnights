using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// The organiser dashboard (board 8) and Club defaults (board 11) as drawn, on a desktop and a phone: the dashboard's
/// stage cards, the three counts and the WhatsApp reminder with Copy text, Seating and Members; Club defaults' three
/// cards (the club, phase schedule, how games are chosen) with the points row ending in "4th and lower", and Save
/// defaults with Cancel. Set ORG_SHOTS to a folder to keep screenshots.
/// </summary>
public class OrganiserBoardsTests(OwnClubApp app) : IClassFixture<OwnClubApp>
{
    [Theory]
    [InlineData(1280, 900)]
    [InlineData(375, 812)]
    public async Task The_dashboard_shows_the_stages_counts_and_reminder_as_drawn(int width, int height)
    {
        var page = await app.OrganiserAtAsync("/organiser", "/organiser");
        await page.SetViewportSizeAsync(width, height);

        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToContainTextAsync(",");
        var stages = page.GetByRole(AriaRole.List, new() { Name = "Where the night stands" });
        await Assertions.Expect(stages.Locator(".dash-stage").Last).ToContainTextAsync("Tables announced");
        await Assertions.Expect(stages.Locator(".dash-stage-state").First).ToHaveTextAsync(new Regex("^(Closed|Open now|Not open yet)$"));
        // R03: tonight's actions open Night control and Build tables on this same night.
        var actions = page.GetByRole(AriaRole.Navigation, new() { Name = "Tonight's actions" });
        await Assertions.Expect(actions.GetByRole(AriaRole.Link, new() { Name = "Night control" })).ToHaveAttributeAsync("href", new Regex(@"^/organiser/nights\?night=[0-9a-f-]{36}$"));
        await Assertions.Expect(actions.GetByRole(AriaRole.Link, new() { Name = "Build tables" })).ToHaveAttributeAsync("href", new Regex(@"^/organiser/build-tables\?night=[0-9a-f-]{36}$"));

        await Assertions.Expect(page.Locator(".dash-stat")).ToHaveCountAsync(3);
        await Assertions.Expect(page.Locator(".dash-stat.lead dt")).ToHaveTextAsync("Registered");
        await Assertions.Expect(page.Locator(".dash-stat").Nth(1)).ToContainTextAsync(new Regex(@"from \d+ hosts?"));
        await Assertions.Expect(page.Locator(".dash-stat").Nth(2)).ToContainTextAsync(new Regex(@"of \d+ have picked"));

        var reminder = page.GetByRole(AriaRole.Region, new() { Name = "WhatsApp reminder" });
        await Assertions.Expect(reminder.GetByLabel("Reminder text")).Not.ToBeEmptyAsync();
        await Assertions.Expect(reminder.GetByRole(AriaRole.Button, new() { Name = "Copy text" })).ToBeVisibleAsync();
        await Assertions.Expect(reminder.GetByRole(AriaRole.Link, new() { Name = "Seating" })).ToHaveAttributeAsync("href", "/organiser/seating");
        await Assertions.Expect(reminder.GetByRole(AriaRole.Link, new() { Name = "Members" })).ToHaveAttributeAsync("href", "/organiser/members");

        await NoSidewaysScrollAsync(page);
        await Shot(page, $"dashboard-{width}.png");
    }

    /// <summary>Board S3, B-09: on a phone the next action and Copy reminder come first; desktop is unchanged.</summary>
    [Theory]
    [InlineData(1280, 900)]
    [InlineData(390, 844)]
    [InlineData(320, 700)]
    public async Task On_a_phone_the_dashboard_shows_the_next_action_and_Copy_reminder_first(int width, int height)
    {
        var page = await app.OrganiserAtAsync("/organiser", "/organiser");
        await page.SetViewportSizeAsync(width, height);
        var next = page.GetByRole(AriaRole.Region, new() { Name = "Next action" });
        if (width >= 768)
        {
            await Assertions.Expect(next).ToBeHiddenAsync();
            return;
        }

        await Assertions.Expect(next).ToBeVisibleAsync();
        await Assertions.Expect(next.Locator(".org-next-line")).ToContainTextAsync(new Regex(@"^Next: \w{3} \d{1,2} \w{3}"));
        await Assertions.Expect(next.GetByRole(AriaRole.Link, new() { Name = "Build tables" })).ToHaveAttributeAsync("href", new Regex(@"^/organiser/build-tables\?night=[0-9a-f-]{36}$"));
        // First on the page after the title: above the stages.
        var tops = await page.EvaluateAsync<double[]>("() => ['.org-next', '.dash-stages'].map(s => document.querySelector(s).getBoundingClientRect().top)");
        Assert.True(tops[0] < tops[1]);

        await page.Context.GrantPermissionsAsync(["clipboard-read", "clipboard-write"]);
        await next.GetByRole(AriaRole.Button, new() { Name = "Copy reminder for WhatsApp" }).ClickAsync();
        await Assertions.Expect(next).ToContainTextAsync("Copied. Paste it into WhatsApp.");
        await NoSidewaysScrollAsync(page);
        await Shot(page, $"dashboard-next-{width}.png");
    }

    [Theory]
    [InlineData(1280, 900)]
    [InlineData(375, 812)]
    public async Task Club_defaults_shows_the_three_cards_as_drawn(int width, int height)
    {
        var page = await app.OrganiserAtAsync("/organiser/club", "/organiser/club");
        await page.SetViewportSizeAsync(width, height);

        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Club settings");
        foreach (var card in new[] { "The club", "Phase schedule", "How games are chosen" })
        {
            await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = card, Level = 2 })).ToBeVisibleAsync();
        }

        // The club card has the usual night, start and end times and the club link, as drawn (Martin, 2026-12-10, overriding T206).
        var theClub = page.GetByRole(AriaRole.Region, new() { Name = "The club" });
        await Assertions.Expect(theClub.GetByLabel("Usual night")).ToBeVisibleAsync();
        await Assertions.Expect(theClub.GetByLabel("Starts")).ToBeVisibleAsync();
        await Assertions.Expect(theClub.GetByLabel("Ends")).ToBeVisibleAsync();
        var link = theClub.GetByRole(AriaRole.Group, new() { Name = "Club link" });
        await Assertions.Expect(link.Locator("code")).ToContainTextAsync("/n/");
        await Assertions.Expect(link.GetByRole(AriaRole.Button, new() { Name = "Copy link" })).ToBeVisibleAsync();
        await Assertions.Expect(link.GetByRole(AriaRole.Button, new() { Name = "Reset link" })).ToBeVisibleAsync();

        // The phase schedule says how each phase closes, as drawn.
        var schedule = page.GetByRole(AriaRole.Region, new() { Name = "Phase schedule" });
        await Assertions.Expect(schedule.GetByRole(AriaRole.Columnheader, new() { Name = "Closes by" })).ToBeVisibleAsync();
        await Assertions.Expect(schedule.Locator("td[data-closes-by]")).ToHaveCountAsync(2);

        // The usual night and start time are saved and shown again.
        await theClub.GetByLabel("Usual night").SelectOptionAsync("Monday");
        await theClub.GetByLabel("Starts").FillAsync("19:00");
        // The save bar shows only when something differs from what is saved (board S1).
        if (await page.GetByRole(AriaRole.Region, new() { Name = "Unsaved changes" }).IsVisibleAsync())
        {
            await page.GetByRole(AriaRole.Button, new() { Name = "Save club settings" }).ClickAsync();
            await Assertions.Expect(page.Locator(".sr-status")).ToHaveTextAsync("Club settings saved.");
        }
        await page.ReloadAsync();
        await Assertions.Expect(page.Locator(".sr-status[data-live=true]")).ToHaveCountAsync(1);
        await Assertions.Expect(theClub.GetByLabel("Usual night")).ToHaveValueAsync("Monday");
        await Assertions.Expect(theClub.GetByLabel("Starts")).ToHaveValueAsync("19:00");

        // Table and attendee limits are in "How games are chosen", as drawn; there is no Limits card.
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Limits" })).ToHaveCountAsync(0);
        var chosen = page.GetByRole(AriaRole.Region, new() { Name = "How games are chosen" });
        await Assertions.Expect(chosen.GetByLabel("Table limit")).ToBeVisibleAsync();
        await Assertions.Expect(chosen.GetByLabel("Attendee limit")).ToBeVisibleAsync();
        await Assertions.Expect(chosen.GetByLabel("4th and lower")).ToHaveValueAsync("0");
        await Assertions.Expect(chosen.GetByLabel("4th and lower")).Not.ToBeEditableAsync();

        // Board S1: one save bar for the defaults and the welcome page, hidden until something changes.
        await Assertions.Expect(page.GetByRole(AriaRole.Region, new() { Name = "Unsaved changes" })).ToBeHiddenAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Save defaults" })).ToHaveCountAsync(0);
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Save welcome page" })).ToHaveCountAsync(0);

        await NoSidewaysScrollAsync(page);
        await Shot(page, $"club-{width}.png");
    }

    private static async Task NoSidewaysScrollAsync(IPage page)
    {
        var wider = await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth > window.innerWidth + 1");
        Assert.False(wider, "The page scrolls sideways.");
    }

    private static async Task Shot(IPage page, string name)
    {
        if (Environment.GetEnvironmentVariable("ORG_SHOTS") is { Length: > 0 } folder)
        {
            Directory.CreateDirectory(folder);
            await page.ScreenshotAsync(new() { Path = Path.Combine(folder, name), FullPage = true });
        }
    }
}
