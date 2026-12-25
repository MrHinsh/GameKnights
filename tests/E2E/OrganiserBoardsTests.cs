using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// Organise (Organise.html) and Club defaults (board 11) as drawn, on a desktop and a phone; Club defaults' three
/// cards (the club, phase schedule, how games are chosen) with the points row 1st, 2nd, 3rd and OK, and Save
/// defaults with Cancel. Set ORG_SHOTS to a folder to keep screenshots.
/// </summary>
public class OrganiserBoardsTests(OwnClubApp app) : IClassFixture<OwnClubApp>
{
    /// <summary>
    /// Organise as game-nights/core/Organise.html draws it, the same on phone and desktop: "← Back to Home", the h1
    /// "Organise", then the next night's card: "Next: {date}", the phase pill, the counts, Build tables and Night
    /// control on this night, and the WhatsApp reminder with "Copy reminder for WhatsApp". Set AUDIT_SHOTS to keep the
    /// board beside the build (Organise-{width}.png).
    /// </summary>
    [Theory]
    [InlineData(1280, 900)]
    [InlineData(390, 844)]
    [InlineData(320, 700)]
    public async Task Organise_shows_the_next_night_card_as_drawn(int width, int height)
    {
        var page = await app.OrganiserAtAsync("/organiser", "/organiser");
        await page.SetViewportSizeAsync(width, height);

        await Assertions.Expect(page.GetByRole(AriaRole.Link, new() { Name = "← Back to Home" })).ToHaveAttributeAsync("href", "/");
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Organise");
        var next = page.GetByRole(AriaRole.Region, new() { Name = "Next night", Exact = true });
        await Assertions.Expect(next.Locator(".eyebrow")).ToHaveTextAsync(new Regex(@"^Next: \w+day \d{1,2} \w+ \d{4}$"));
        await Assertions.Expect(page.Locator(".crumb")).ToHaveCountAsync(0);
        await Assertions.Expect(next).ToContainTextAsync(new Regex(@"\d+ coming · \d+ of \d+ have picked · \d+ games offered"));
        await Assertions.Expect(next.Locator(".org-reminder")).ToHaveTextAsync(new Regex(@"^Voting is open for \w+day \d{1,2} \w+\. Open the club link to pick your games\.$"));
        await Assertions.Expect(next.GetByRole(AriaRole.Link, new() { Name = "Night control" })).ToHaveAttributeAsync("href", new Regex(@"^/organiser/nights\?night=[0-9a-f-]{36}$"));
        await Assertions.Expect(next.GetByRole(AriaRole.Link, new() { Name = "Build tables" })).ToHaveAttributeAsync("href", new Regex(@"^/organiser/build-tables\?night=[0-9a-f-]{36}$"));
        await Assertions.Expect(next.GetByRole(AriaRole.Heading, new() { Name = "WhatsApp reminder" })).ToBeVisibleAsync();
        await page.Context.GrantPermissionsAsync(["clipboard-read", "clipboard-write"]);
        await next.GetByRole(AriaRole.Button, new() { Name = "Copy reminder for WhatsApp" }).ClickAsync();
        await NoSidewaysScrollAsync(page);
        await BesideBoardAsync(page, "game-nights/core/Organise.html", width < 768 ? ".gk-phone" : ".gk-desktop", $"Organise-{width}.png");
    }

    /// <summary>Saves the board's first phone or desktop frame beside the build, when AUDIT_SHOTS names a folder.</summary>
    internal static async Task BesideBoardAsync(IPage page, string board, string frame, string name, [System.Runtime.CompilerServices.CallerFilePath] string here = "")
    {
        if (Environment.GetEnvironmentVariable("AUDIT_SHOTS") is not { Length: > 0 } folder)
        {
            return;
        }

        var dir = new DirectoryInfo(Path.GetDirectoryName(here)!);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "docs", "design-canvas")))
        {
            dir = dir.Parent;
        }

        var browser = page.Context.Browser!;
        var b = await (await browser.NewContextAsync(new() { ViewportSize = new() { Width = 1800, Height = 1100 } })).NewPageAsync();
        await b.GotoAsync(new Uri(Path.Combine(dir!.FullName, "docs", "design-canvas", board)).AbsoluteUri);
        var left = Convert.ToBase64String(await b.Locator(frame).First.ScreenshotAsync());
        var right = Convert.ToBase64String(await page.ScreenshotAsync(new() { FullPage = true }));
        var side = await (await browser.NewContextAsync(new() { ViewportSize = new() { Width = 1400, Height = 400 } })).NewPageAsync();
        await side.SetContentAsync($"<body style=\"margin:0;font:600 14px sans-serif;display:flex;gap:20px;padding:10px;align-items:flex-start\"><figure style=\"margin:0\"><figcaption>Board</figcaption><img src=\"data:image/png;base64,{left}\"></figure><figure style=\"margin:0\"><figcaption>Build {page.ViewportSize?.Width}</figcaption><img src=\"data:image/png;base64,{right}\"></figure></body>");
        Directory.CreateDirectory(folder);
        await side.ScreenshotAsync(new() { Path = Path.Combine(folder, name), FullPage = true });
        await side.Context.CloseAsync();
        await b.Context.CloseAsync();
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

        // The usual night and start time are saved and shown again. Each is set to a value other than the saved one, so
        // the save bar (board S1) always shows and Save always runs, whatever an earlier run left.
        var night = await theClub.GetByLabel("Usual night").InputValueAsync() == "Monday" ? "Tuesday" : "Monday";
        var starts = await theClub.GetByLabel("Starts").InputValueAsync() == "19:00" ? "19:30" : "19:00";
        await theClub.GetByLabel("Usual night").SelectOptionAsync(night);
        await theClub.GetByLabel("Starts").FillAsync(starts);
        var bar = page.GetByRole(AriaRole.Region, new() { Name = "Unsaved changes" });
        await Assertions.Expect(bar).ToBeVisibleAsync();
        await bar.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).ClickAsync();
        await Assertions.Expect(page.Locator(".sr-status")).ToHaveTextAsync("Club settings saved.");
        await Assertions.Expect(bar).ToBeHiddenAsync();
        await page.ReloadAsync();
        await Assertions.Expect(page.Locator(".sr-status[data-live=true]")).ToHaveCountAsync(1);
        await Assertions.Expect(theClub.GetByLabel("Usual night")).ToHaveValueAsync(night);
        await Assertions.Expect(theClub.GetByLabel("Starts")).ToHaveValueAsync(starts);

        // Table and attendee limits are in "How games are chosen", as drawn; there is no Limits card.
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Limits" })).ToHaveCountAsync(0);
        var chosen = page.GetByRole(AriaRole.Region, new() { Name = "How games are chosen" });
        await Assertions.Expect(chosen.GetByLabel("Table limit")).ToBeVisibleAsync();
        await Assertions.Expect(chosen.GetByLabel("Participant limit")).ToBeVisibleAsync();
        // The points row is 1st, 2nd, 3rd and OK, as drawn.
        await Assertions.Expect(chosen.GetByRole(AriaRole.Group, new() { Name = "Points per rank" }).Locator("label")).ToHaveTextAsync(["1st", "2nd", "3rd", "OK"]);
        await Assertions.Expect(page.GetByText("4th and lower")).ToHaveCountAsync(0);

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
