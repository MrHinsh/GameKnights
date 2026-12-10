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

    [Theory]
    [InlineData(1280, 900)]
    [InlineData(375, 812)]
    public async Task Club_defaults_shows_the_three_cards_as_drawn(int width, int height)
    {
        var page = await app.OrganiserAtAsync("/organiser/club", "/organiser/club");
        await page.SetViewportSizeAsync(width, height);

        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Club defaults");
        foreach (var card in new[] { "The club", "Phase schedule", "How games are chosen" })
        {
            await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = card, Level = 2 })).ToBeVisibleAsync();
        }

        // Table and attendee limits are in "How games are chosen", as drawn; there is no Limits card.
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Limits" })).ToHaveCountAsync(0);
        var chosen = page.GetByRole(AriaRole.Region, new() { Name = "How games are chosen" });
        await Assertions.Expect(chosen.GetByLabel("Table limit")).ToBeVisibleAsync();
        await Assertions.Expect(chosen.GetByLabel("Attendee limit")).ToBeVisibleAsync();
        await Assertions.Expect(chosen.GetByLabel("4th and lower")).ToHaveValueAsync("0");
        await Assertions.Expect(chosen.GetByLabel("4th and lower")).Not.ToBeEditableAsync();

        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Save defaults" })).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Link, new() { Name = "Cancel" })).ToHaveAttributeAsync("href", "/organiser");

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
