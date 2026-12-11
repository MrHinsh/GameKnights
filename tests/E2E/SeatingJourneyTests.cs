using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// Story 2: on Build tables the organiser sees points and voters, ticks the games that run, seats people by hand (buttons, not drag),
/// publishes with warnings, re-publishes telling only the moved person, and a member sees the tables
/// through the club link signed out (quickstart 6–9). It runs on its own sample club: the journey reads the
/// night as the sample club sets it up, so other journeys' changes to the shared club must not reach it.
/// </summary>
public partial class SeatingJourneyTests(RunningApp app) : IClassFixture<RunningApp>
{
    [Fact]
    public async Task Build_tables_by_hand_publish_and_republish_tells_only_people_whose_seat_changed()
    {
        var page = await (await app.Browser.NewContextAsync()).NewPageAsync();

        // Organisers only: the page sends us to sign in, then back. The old seating address leads here.
        await page.GotoAsync(app.BaseUrl + "/organiser/seating");
        await page.GetByRole(AriaRole.Button, new() { Name = "Alex Organiser" }).ClickAsync();
        await page.WaitForURLAsync(new Regex("/organiser/build-tables$"));
        await Assertions.Expect(page.Locator("[role=note]")).ToContainTextAsync("Tick the games that run");
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();

        // By hand is the default; Borda and STV are offered.
        var strategy = page.GetByLabel("Strategy");
        await Assertions.Expect(strategy).ToHaveValueAsync("ByHand");
        await Assertions.Expect(strategy.Locator("option")).ToHaveTextAsync(["By hand", "Borda", "STV"]);

        // Points and voters by game, before anything runs: Dana, Ellis and Harper, and Casey's default picks as its host (FR-016a).
        await page.GetByText("Points and voters by game", new() { Exact = true }).ClickAsync();
        var points = page.GetByRole(AriaRole.Table, new() { Name = "Points and voters by game" });
        var catan = points.GetByRole(AriaRole.Row).Filter(new() { HasText = "CATAN" });
        // 3 points each for Casey (a host's default picks rank their own nomination 1st), Dana and Harper, 2 for Ellis; nobody ticked it OK.
        await Assertions.Expect(catan.Locator("td.points")).ToHaveTextAsync(new Regex(@"^\s*11\s*$"));
        await Assertions.Expect(catan).ToContainTextAsync("Casey, Dana, Harper · Ellis");
        await Assertions.Expect(page.GetByText("Tick games on the left to make tables.")).ToBeVisibleAsync();

        // The organiser decides the games that run.
        await page.GetByRole(AriaRole.Button, new() { Name = "Run CATAN", Exact = true }).ClickAsync();
        await Assertions.Expect(Table(page, "CATAN")).ToContainTextAsync("Casey Host");
        await page.GetByRole(AriaRole.Button, new() { Name = "Run Pandemic", Exact = true }).ClickAsync();
        await Assertions.Expect(Table(page, "Pandemic")).ToContainTextAsync("Blair Organiser");
        await Assertions.Expect(page.GetByText("Members can't see these tables until you publish.")).ToBeVisibleAsync();

        // Everyone registered and not seated is listed, with their picks or "Didn't vote", once "Voted for this game" is off.
        await page.GetByRole(AriaRole.Button, new() { Name = "Voted for the focused game" }).ClickAsync();
        var unseated = page.GetByRole(AriaRole.List, new() { Name = "Not seated yet" });
        await Assertions.Expect(unseated.GetByRole(AriaRole.Listitem).Filter(new() { HasText = "Gus" })).ToContainTextAsync("Didn't vote");
        await Assertions.Expect(unseated.GetByRole(AriaRole.Listitem).Filter(new() { HasText = "Harper" })).ToContainTextAsync("1st CATAN");

        // Moving people with the button alternative to dragging.
        await Seat(page, "Dana Player", "CATAN");
        await Seat(page, "Ellis Player", "Pandemic");
        await Seat(page, "Frankie", "Pandemic");
        await Seat(page, "Gus", "CATAN");
        await Assertions.Expect(Table(page, "CATAN")).ToContainTextAsync("1st");

        // Harper is left unseated: a problem in the list (T254), but publishing is allowed.
        await Assertions.Expect(unseated).ToContainTextAsync("Harper");
        await Assertions.Expect(page.GetByRole(AriaRole.List, new() { Name = "Problems" })).ToContainTextAsync("not seated");

        // Every change is already saved: there is no Save draft button promising otherwise.
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Save draft" })).ToHaveCountAsync(0);

        await page.GetByRole(AriaRole.Button, new() { Name = "Publish tables" }).First.ClickAsync();
        await page.GetByRole(AriaRole.Dialog, new() { Name = "Publish with problems" }).GetByRole(AriaRole.Button, new() { Name = "Publish anyway" }).ClickAsync();
        await Assertions.Expect(page.GetByText(PeopleTold())).ToBeVisibleAsync();

        // Move Gus, publish again: only Gus is told.
        await Seat(page, "Gus", "Pandemic");
        await Assertions.Expect(page.GetByText("You have changes members can't see yet.")).ToBeVisibleAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Publish tables" }).First.ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Publish anyway" }).ClickAsync();
        await Assertions.Expect(page.GetByText("Published. 1 person told: Gus.")).ToBeVisibleAsync();

        // The tables are on the club link: the same link, opened on the night, without signing in.
        var link = await page.GetByLabel("Tables on the club link (for WhatsApp)").InputValueAsync();
        Assert.True(app.IsCurrentClubLink(link), link);
        Assert.Contains("/nights/" + app.CurrentNight.Value, link);
        var member = await (await app.Browser.NewContextAsync()).NewPageAsync();
        await member.GotoAsync(link);
        // The night's page links to the tables page (board 4) once published.
        await Assertions.Expect(member.Locator("[data-hero-line]")).ToContainTextAsync("Tables are out.");
        // Once published, the count is the tables published, not the estimate (retest of 0.0.357), at both sizes.
        foreach (var (w, h) in new[] { (1280, 900), (375, 812) })
        {
            await member.SetViewportSizeAsync(w, h);
            await Assertions.Expect(member.Locator("[data-published-tables]")).ToHaveTextAsync("2 tables published.");
            await Assertions.Expect(member.GetByText(new Regex("tables of about"))).ToHaveCountAsync(0);
        }
        await member.SetViewportSizeAsync(1280, 900);
        await member.GetByRole(AriaRole.Link, new() { Name = "See the tables" }).ClickAsync();
        await Assertions.Expect(member.GetByRole(AriaRole.Heading, new() { Name = "Where you're sitting" })).ToBeVisibleAsync();
        var tables = member.GetByRole(AriaRole.List, new() { Name = "Tables", Exact = true });
        var pandemic = tables.GetByRole(AriaRole.Listitem).Filter(new() { HasText = "Pandemic" }).First;
        await Assertions.Expect(pandemic).ToContainTextAsync("Gus");
        await Assertions.Expect(pandemic).ToContainTextAsync("Hosted by Blair");
        await Assertions.Expect(tables.GetByText("Organiser")).ToHaveCountAsync(0);
        await Assertions.Expect(tables.GetByText("Dana Player")).ToHaveCountAsync(0);
        await Assertions.Expect(tables.GetByText("Dana", new() { Exact = true })).ToBeVisibleAsync();

        // The night on the club link's list says its tables are published.
        await member.GotoAsync(app.BaseUrl + app.ClubLinkPath);
        await Assertions.Expect(member.GetByText("Tables published").First).ToBeVisibleAsync();
    }

    [Fact]
    public async Task A_tampered_club_link_shows_no_tables()
    {
        var page = await (await app.Browser.NewContextAsync()).NewPageAsync();

        await page.GotoAsync(app.BaseUrl + "/n/not-a-real-token/nights/" + app.CurrentNight.Value);

        await Assertions.Expect(page.GetByRole(AriaRole.Alert)).ToContainTextAsync("isn't valid");
        await Assertions.Expect(page.GetByRole(AriaRole.List, new() { Name = "Tables", Exact = true })).ToHaveCountAsync(0);
    }

    private static ILocator Table(IPage page, string game) =>
        page.Locator("section.table").Filter(new() { Has = page.GetByRole(AriaRole.Heading, new() { NameRegex = new Regex($": {Regex.Escape(game)}$") }) });

    /// <summary>Seat someone with buttons, the alternative to dragging: unseat them if seated, focus the table, tap their name in the tray (filter off).</summary>
    internal static async Task Seat(IPage page, ILocator table, string person, string game)
    {
        var unseat = page.GetByRole(AriaRole.Button, new() { Name = $"Unseat {person}", Exact = true });
        if (await unseat.CountAsync() > 0)
        {
            await unseat.ClickAsync();
            await Assertions.Expect(unseat).ToHaveCountAsync(0);
        }

        await table.GetByRole(AriaRole.Button, new() { Name = $"Focus {game}" }).ClickAsync();
        var filter = page.GetByRole(AriaRole.Button, new() { Name = "Voted for the focused game" });
        if (await filter.GetAttributeAsync("aria-pressed") == "true")
        {
            await filter.ClickAsync();
        }

        await page.GetByRole(AriaRole.List, new() { Name = "Not seated yet" })
            .GetByRole(AriaRole.Button, new() { Name = $"Seat {person} at {game}", Exact = true }).ClickAsync();        await Assertions.Expect(table).ToContainTextAsync(person);
    }

    private static Task Seat(IPage page, string person, string game) => Seat(page, Table(page, game), person, game);

    [GeneratedRegex(@"Published\. \d+ people told")]
    private static partial Regex PeopleTold();
}
