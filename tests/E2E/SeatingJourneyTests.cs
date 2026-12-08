using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace BoardGameClub.Tests.E2E;

/// <summary>
/// Story 2: the organiser decides the games that run, seats people by hand (buttons, not drag),
/// publishes with warnings, re-publishes telling only the moved person, and a member opens the
/// read-only tables link signed out (quickstart 6–9).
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

        // A member opens the tables link without signing in: games and first names only.
        var link = await page.GetByLabel("Read-only tables link (for WhatsApp)").InputValueAsync();
        var member = await (await app.Browser.NewContextAsync()).NewPageAsync();
        await member.GotoAsync(link);
        await Assertions.Expect(member.GetByRole(AriaRole.Heading, new() { Name = "Sample Board Game Club tables" })).ToBeVisibleAsync();
        var pandemic = member.GetByRole(AriaRole.List, new() { Name = "Tables" }).GetByRole(AriaRole.Listitem).Filter(new() { HasText = "Pandemic" }).First;
        await Assertions.Expect(pandemic).ToContainTextAsync("Gus");
        await Assertions.Expect(pandemic).ToContainTextAsync("Hosted by Blair");
        await Assertions.Expect(member.GetByText("Organiser")).ToHaveCountAsync(0);
        await Assertions.Expect(member.GetByText("Dana Player")).ToHaveCountAsync(0);
        await Assertions.Expect(member.GetByText("Dana", new() { Exact = true })).ToBeVisibleAsync();
    }

    [Fact]
    public async Task A_tampered_tables_link_shows_no_tables()
    {
        var page = await (await app.Browser.NewContextAsync()).NewPageAsync();

        await page.GotoAsync(app.BaseUrl + "/t/not-a-real-token");

        await Assertions.Expect(page.GetByRole(AriaRole.Alert)).ToContainTextAsync("not valid");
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
