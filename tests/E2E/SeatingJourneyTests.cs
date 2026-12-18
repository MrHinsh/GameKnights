using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// Story 2: on Build tables (v3, T280) the organiser sees points and voters, ticks the games that run, seats people by hand (Seat at…, not drag),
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
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        await page.SetViewportSizeAsync(1280, 900);

        // By hand is the default; Points (Borda) and Runoff (STV) are offered.
        var methods = page.GetByRole(AriaRole.Radiogroup, new() { Name = "Table building method" });
        await Assertions.Expect(methods.GetByRole(AriaRole.Radio, new() { Name = "By hand" })).ToHaveAttributeAsync("aria-checked", "true");
        await Assertions.Expect(methods.GetByRole(AriaRole.Radio)).ToHaveTextAsync(["By hand", "Points (Borda)", "Runoff (STV)"]);
        await Assertions.Expect(page.Locator("[data-empty]")).ToContainTextAsync("No tables yet.");

        // Points and voters by game, before anything runs: Dana, Ellis and Harper, and Casey's default picks as its host (FR-016a).
        await (await BuildTablesPage.ToolAsync(page, "☰ Games by points")).ClickAsync();
        var catan = page.Locator(".bw-gitem").Filter(new() { Has = page.GetByRole(AriaRole.Checkbox, new() { Name = "Run CATAN", Exact = true }) });
        // 3 points each for Casey (a host's default picks rank their own nomination 1st), Dana and Harper, 2 for Ellis; nobody ticked it OK.
        await Assertions.Expect(catan.Locator(".bw-pts")).ToHaveTextAsync(new Regex(@"^\s*11\s*$"));
        await catan.GetByRole(AriaRole.Button, new() { Name = "CATAN", Exact = true }).ClickAsync();
        await Assertions.Expect(catan).ToContainTextAsync(new Regex("1st: Casey Host, Dana Player, Harper"));
        await Assertions.Expect(catan).ToContainTextAsync("2nd: Ellis Player");
        await page.GetByRole(AriaRole.Button, new() { Name = "Close Games by points" }).ClickAsync();

        // The organiser decides the games that run.
        await BuildTablesPage.RunAsync(page, "CATAN");
        await Assertions.Expect(Table(page, "CATAN")).ToContainTextAsync("Casey Host");
        await BuildTablesPage.RunAsync(page, "Pandemic");
        await Assertions.Expect(Table(page, "Pandemic")).ToContainTextAsync("Blair Organiser");
        await Assertions.Expect(page.Locator("[data-stat=state]")).ToHaveTextAsync("Draft · not published");

        // Everyone registered and not seated is listed, with their first pick or "Didn't vote".
        var unseated = BuildTablesPage.NotSeated(page);
        await Assertions.Expect(unseated.GetByRole(AriaRole.Listitem).Filter(new() { HasText = "Gus" })).ToContainTextAsync("Didn't vote");
        await Assertions.Expect(unseated.GetByRole(AriaRole.Listitem).Filter(new() { HasText = "Harper" })).ToContainTextAsync("1st CATAN");

        // Moving people with "Seat at…", the alternative to dragging.
        await Seat(page, "Dana Player", "CATAN");
        await Seat(page, "Ellis Player", "Pandemic");
        await Seat(page, "Frankie", "Pandemic");
        await Seat(page, "Gus", "CATAN");
        await Assertions.Expect(Table(page, "CATAN")).ToContainTextAsync("1st");

        // Harper is left unseated: a problem in Checks (T254), but publishing is allowed.
        await Assertions.Expect(unseated).ToContainTextAsync("Harper");
        await (await BuildTablesPage.ToolAsync(page, "⚠ Checks")).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.List, new() { Name = "Problems and suggestions" })).ToContainTextAsync("not seated");

        // Every change is already saved: there is no Save draft button promising otherwise.
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Save draft" })).ToHaveCountAsync(0);

        await BuildTablesPage.PublishAsync(page);
        await Assertions.Expect(page.GetByText(PeopleTold())).ToBeVisibleAsync();

        // Move Gus, publish again: only Gus is told.
        await Seat(page, "Gus", "Pandemic");
        await Assertions.Expect(page.Locator("[data-stat=state]")).ToHaveTextAsync("Published · changes not published");
        await BuildTablesPage.PublishAsync(page);
        await Assertions.Expect(page.GetByText("Published. 1 person told: Gus.")).ToBeVisibleAsync();

        // The tables are on the club link: the same link, opened on the night, without signing in.
        var link = await page.GetByLabel("Tables on the club link").InputValueAsync();
        Assert.True(app.IsCurrentClubLink(link), link);
        Assert.Contains("/nights/" + app.CurrentNight.Value, link);        var member = await (await app.Browser.NewContextAsync()).NewPageAsync();
        await member.GotoAsync(link);
        // The night's page links to the tables page (board 4) once published.
        await Assertions.Expect(member.Locator("[data-hero-line]")).ToContainTextAsync("Tables are out.");
        // Once published, the count is the tables published, not the estimate (retest of 0.0.357), at both sizes.
        foreach (var (w, h) in new[] { (1280, 900), (375, 812) })
        {
            await member.SetViewportSizeAsync(w, h);
            // The hero's count: in the line under the venue on a phone, beside "n coming" on desktop (NightPage.html).
            await Assertions.Expect(member.Locator("[data-published-tables]:visible")).ToHaveTextAsync("2 tables published");
            await Assertions.Expect(member.GetByText(new Regex("tables of about"))).ToHaveCountAsync(0);
        }
        await member.SetViewportSizeAsync(1280, 900);
        await member.GetByRole(AriaRole.Link, new() { Name = "See the tables" }).ClickAsync();
        await Assertions.Expect(member.GetByRole(AriaRole.Heading, new() { Name = "Where you're sitting" })).ToBeVisibleAsync();
        var tables = member.GetByRole(AriaRole.List, new() { Name = "Tables", Exact = true });
        var pandemic = tables.GetByRole(AriaRole.Listitem).Filter(new() { HasText = "Pandemic" }).First;
        await Assertions.Expect(pandemic).ToContainTextAsync("Gus");
        await Assertions.Expect(pandemic).ToContainTextAsync("Hosted by Blair Organiser");
        // Each person by their "Your name" (rules.md, Your name; #42).
        await Assertions.Expect(tables.GetByText("Dana Player", new() { Exact = true })).ToBeVisibleAsync();

        // The club link's list card has only board 17c's line (venue, time, n coming): no "Tables published".
        await member.GotoAsync(app.BaseUrl + app.ClubLinkPath);
        await Assertions.Expect(member.Locator(".nl-card .meta").GetByText("Tables published")).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task A_tampered_club_link_shows_no_tables()
    {
        var page = await (await app.Browser.NewContextAsync()).NewPageAsync();

        await page.GotoAsync(app.BaseUrl + "/n/not-a-real-token/nights/" + app.CurrentNight.Value);

        await Assertions.Expect(page.GetByRole(AriaRole.Alert)).ToContainTextAsync("isn't valid");
        await Assertions.Expect(page.GetByRole(AriaRole.List, new() { Name = "Tables", Exact = true })).ToHaveCountAsync(0);
    }

    private static ILocator Table(IPage page, string game) => BuildTablesPage.Card(page, game);

    private static Task Seat(IPage page, string person, string game) => BuildTablesPage.SeatAtAsync(page, person, game);
    [GeneratedRegex(@"Published\. \d+ people told")]
    private static partial Regex PeopleTold();
}
