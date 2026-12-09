using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// Story 2: the organiser decides the games that run, seats people by hand (buttons, not drag),
/// publishes with warnings, re-publishes telling only the moved person, and a member sees the tables
/// through the club link signed out (quickstart 6–9).
/// </summary>
[Collection(AppCollection.Name)]
public partial class SeatingJourneyTests(RunningApp app)
{
    [Fact]
    public async Task Seat_publish_and_republish_tells_only_people_whose_seat_changed()
    {
        var page = await (await app.Browser.NewContextAsync()).NewPageAsync();

        // Organisers only: the page sends us to sign in, then back.
        await page.GotoAsync(app.BaseUrl + "/organiser/seating");
        await page.GetByRole(AriaRole.Button, new() { Name = "Alex Organiser" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { NameRegex = SeatingFor() })).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();

        await page.GetByRole(AriaRole.Button, new() { Name = "Decide the games that run" }).ClickAsync();
        await Assertions.Expect(Table(page, "CATAN")).ToContainTextAsync("Casey Host (host)");
        await Assertions.Expect(Table(page, "Pandemic")).ToContainTextAsync("Blair Organiser (host)");
        await Assertions.Expect(page.GetByText("Members can't see these tables until you publish.")).ToBeVisibleAsync();

        await Seat(page, "Dana Player", "CATAN");
        await Seat(page, "Ellis Player", "Pandemic");
        await Seat(page, "Frankie", "Pandemic");
        await Seat(page, "Gus", "CATAN");

        // Harper is left unseated: a warning, but publishing is allowed.
        var unseated = page.GetByRole(AriaRole.List, new() { Name = "Not seated yet" });
        await Assertions.Expect(unseated).ToContainTextAsync("Harper");
        await Assertions.Expect(page.Locator(".warn")).ToContainTextAsync("Harper");

        await page.GetByRole(AriaRole.Button, new() { Name = "Publish tables" }).ClickAsync();
        await Assertions.Expect(page.GetByText("Published. 7 people told")).ToBeVisibleAsync();

        // Move Gus, publish again: only Gus is told.
        await Seat(page, "Gus", "Pandemic");
        await Assertions.Expect(page.GetByText("You have changes members can't see yet.")).ToBeVisibleAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Publish tables" }).ClickAsync();
        await Assertions.Expect(page.GetByText("Published. 1 person told: Gus.")).ToBeVisibleAsync();

        // The tables are on the club link: the same link, opened on the night, without signing in.
        var link = await page.GetByLabel("Tables on the club link (for WhatsApp)").InputValueAsync();
        Assert.True(app.IsCurrentClubLink(link), link);
        Assert.Contains("/nights/" + app.CurrentNight.Value, link);
        var member = await (await app.Browser.NewContextAsync()).NewPageAsync();
        await member.GotoAsync(link);
        await Assertions.Expect(member.GetByRole(AriaRole.Heading, new() { Name = "Where you're sitting" })).ToBeVisibleAsync();
        var tables = member.GetByRole(AriaRole.List, new() { Name = "Tables", Exact = true });
        var pandemic = tables.GetByRole(AriaRole.Listitem).Filter(new() { HasText = "Pandemic" }).First;
        await Assertions.Expect(pandemic).ToContainTextAsync("Gus");
        await Assertions.Expect(pandemic).ToContainTextAsync("Hosted by Blair");
        await Assertions.Expect(tables.GetByText("Organiser")).ToHaveCountAsync(0);
        await Assertions.Expect(tables.GetByText("Dana Player")).ToHaveCountAsync(0);
        await Assertions.Expect(tables.GetByText("Dana", new() { Exact = true })).ToBeVisibleAsync();

        // The night on the club link's list offers its tables.
        await member.GotoAsync(app.BaseUrl + app.ClubLinkPath);
        await Assertions.Expect(member.GetByRole(AriaRole.Link, new() { NameRegex = new Regex("^Tables for ") })).ToBeVisibleAsync();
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

    /// <summary>Seat someone with the "Move to table…" control, the button alternative to dragging.</summary>
    private static async Task Seat(IPage page, string person, string game)
    {
        var heading = await Table(page, game).GetByRole(AriaRole.Heading).InnerTextAsync();
        var tableNo = TableNumber().Match(heading).Groups[1].Value;
        await page.GetByLabel($"Table for {person}", new() { Exact = true }).SelectOptionAsync(new SelectOptionValue { Value = tableNo });
        await page.GetByRole(AriaRole.Button, new() { Name = $"Seat {person}", Exact = true }).ClickAsync();
        await Assertions.Expect(Table(page, game)).ToContainTextAsync(person);
    }

    [GeneratedRegex(@"^Seating for")]
    private static partial Regex SeatingFor();

    [GeneratedRegex(@"Table (\d+):")]
    private static partial Regex TableNumber();
}
