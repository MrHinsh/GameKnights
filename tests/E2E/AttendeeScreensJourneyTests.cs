using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// The attendee and host screens of slice 1 through the club link, no account (T094 to T098).
/// </summary>
[Collection(AppCollection.Name)]
public class AttendeeScreensJourneyTests(RunningApp app)
{
    [Fact]
    public async Task An_attendee_searches_filters_and_sees_a_games_BGG_details()
    {
        var page = await (await app.Browser.NewContextAsync()).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + app.NightPath);
        await WaitUntilLive(page);
        await Assertions.Expect(page.GetByRole(AriaRole.Note).First).ToContainTextAsync("This is the club's page for this night.");

        // Search, filters and BGG details are on My picks (the Night page's games list is the board's summary).
        await JoinStep.AddNameAsync(page, "Searcher");
        await page.WaitForURLAsync(new System.Text.RegularExpressions.Regex("/picks/"));
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { NameRegex = new System.Text.RegularExpressions.Regex("^Pick: ") }).First).ToBeVisibleAsync();
        await WaitUntilLive(page);
        var games = page.Locator("ul.games > li");
        // Wait for the offered games to render before counting them.
        await Assertions.Expect(games.Nth(1)).ToBeVisibleAsync();
        var total = await games.CountAsync();
        Assert.True(total > 1, "The sample night offers several games.");

        // Search by game (FR-018a), and a message when nothing matches.
        var search = page.GetByLabel("Find a game, host or player");
        await search.FillAsync("Wingspan");
        await Assertions.Expect(games).ToHaveCountAsync(1);
        await search.FillAsync("no such game at all");
        await Assertions.Expect(games).ToHaveCountAsync(0);
        await Assertions.Expect(page.GetByText("No games match.")).ToBeVisibleAsync();
        await search.FillAsync("");
        await Assertions.Expect(games).ToHaveCountAsync(total);

        // Filter by BGG mechanism; the chosen filter shows and can be removed.
        // The shared filter bar (the Collection's): each filter a labelled drop-down, closed again once chosen.
        var mechanismsSummary = GameTypeJourneyTests.Field(page.Locator(".finder").First, "Mechanisms").Locator("summary");
        await mechanismsSummary.ClickAsync();
        await page.GetByRole(AriaRole.Group, new() { Name = "Mechanisms" }).GetByRole(AriaRole.Button).Filter(new() { HasText = "Cooperative Game" }).ClickAsync();
        await Assertions.Expect(games).ToHaveCountAsync(1);
        await mechanismsSummary.ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Remove filter Cooperative Game" }).ClickAsync();
        await Assertions.Expect(games).ToHaveCountAsync(total);

        // Escape closes the filter drop-down and gives focus back to it (hand test of 445c13e).
        var mechanisms = GameTypeJourneyTests.Field(page.Locator(".finder").First, "Mechanisms").Locator("details.filter");
        if (await mechanisms.GetAttributeAsync("open") is null)
        {
            await mechanisms.Locator("summary").ClickAsync();
        }

        await mechanisms.GetByRole(AriaRole.Button).First.FocusAsync();
        await page.Keyboard.PressAsync("Escape");
        await Assertions.Expect(mechanisms).Not.ToHaveAttributeAsync("open", "");
        await Assertions.Expect(mechanisms.Locator("summary")).ToBeFocusedAsync();

        // BGG's mechanisms and description on keyboard focus (FR-013).
        var wingspan = games.Filter(new() { HasText = "Wingspan" });
        await wingspan.Locator(".about").FocusAsync();
        await Assertions.Expect(wingspan.GetByRole(AriaRole.Tooltip)).ToBeVisibleAsync();
        await Assertions.Expect(wingspan.GetByRole(AriaRole.Tooltip)).ToContainTextAsync("Engine Building");
    }

    [Fact]
    public async Task An_attendee_picks_on_the_vote_screen_and_finds_themselves_first()
    {
        var page = await (await app.Browser.NewContextAsync()).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + app.NightPath);
        await WaitUntilLive(page);
        await JoinStep.AddNameAsync(page, "Sky");

        // The vote screen: 1st, 2nd and 3rd buttons per game, OK and Not for me, and button reordering (FR-016, FR-033).
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Sky's picks", Exact = true })).ToBeVisibleAsync();
        await WaitUntilLive(page);
        await page.GetByRole(AriaRole.Button, new() { Name = "Pick: Wingspan" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Pick: Azul" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Move Azul up" }).ClickAsync();
        var ranked = page.GetByRole(AriaRole.List, new() { Name = "Your ranked picks" });
        await Assertions.Expect(ranked.GetByRole(AriaRole.Listitem).First).ToContainTextAsync("Azul");
        await page.GetByRole(AriaRole.Button, new() { Name = "Not for me: Pandemic" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Not for me: Pandemic" })).ToHaveAttributeAsync("aria-pressed", "true");
        await page.GetByRole(AriaRole.Button, new() { Name = "Save picks" }).ClickAsync();
        await Assertions.Expect(page.GetByText("Sky's picks saved.")).ToBeAttachedAsync();

        // Who's coming on the night's page (FR-018, board 1): the viewer's row first as "You · Sky", picks in order as rank pills, hosts marked, searchable.
        var rows = page.GetByRole(AriaRole.Table).GetByRole(AriaRole.Row);
        await Assertions.Expect(rows.Nth(1)).ToContainTextAsync(new System.Text.RegularExpressions.Regex(@"^\s*You · Sky"));
        await Assertions.Expect(rows.Nth(1)).ToContainTextAsync(new System.Text.RegularExpressions.Regex(@"1 Azul\s*2 Wingspan"));
        await Assertions.Expect(page.GetByRole(AriaRole.Table)).ToContainTextAsync("Hosting");
        await WaitUntilLive(page);
        await page.GetByLabel("Find a person or game").FillAsync("Sky");
        await Assertions.Expect(rows).ToHaveCountAsync(2);
    }

    // The page is prerendered; typing before the live connection starts is lost.
    private static Task WaitUntilLive(IPage page) =>
        Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
}
