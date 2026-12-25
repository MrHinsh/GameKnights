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
        // The one Help card, closed, with the board's own words (NightPage.html; data.js nightPage).
        var help = page.Locator(".np-main details.help-card");
        await Assertions.Expect(help.Locator("summary")).ToHaveTextAsync("Help · Night page");
        await Assertions.Expect(page.GetByRole(AriaRole.Note)).ToHaveCountAsync(0);
        await help.Locator("summary").ClickAsync();
        await Assertions.Expect(help.GetByRole(AriaRole.Note)).ToHaveTextAsync("Help: This is the club's page for this night. Tap I'm coming and give your name once; this browser remembers you. Pick your 1st, 2nd and 3rd games, offer to host one if you like, and come back when the tables are published to see where you're sitting. You don't need an account.");

        // Search, filters and BGG details are on My picks (the Night page's games list is the board's summary).
        await JoinStep.AddNameAndPickAsync(page, "Searcher");
        await page.WaitForURLAsync(new System.Text.RegularExpressions.Regex("/picks/"));
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { NameRegex = new System.Text.RegularExpressions.Regex("^Pick: ") }).First).ToBeVisibleAsync();
        await WaitUntilLive(page);
        var games = page.Locator("li.np-game");
        // Wait for the offered games to render before counting them.
        await Assertions.Expect(games.Nth(1)).ToBeVisibleAsync();
        var total = await games.CountAsync();
        Assert.True(total > 1, "The sample night offers several games.");

        // Search by game or host (FR-018a, MyPicks.html "Find a game or host").
        var search = page.GetByLabel("Find a game or host");
        await search.FillAsync("Wingspan");
        await Assertions.Expect(games).ToHaveCountAsync(1);
        await search.FillAsync("no such game at all");
        await Assertions.Expect(games).ToHaveCountAsync(0);
        await search.FillAsync("");
        await Assertions.Expect(games).ToHaveCountAsync(total);

        // Filter by BGG mechanism, as on the Night page; Clear takes it off.
        var mechanisms = await JoinStep.FiltersAsync(page, "Mechanisms");
        await JoinStep.ChooseAsync(mechanisms, "Cooperative Game");
        await JoinStep.DoneAsync(mechanisms);
        await Assertions.Expect(games).ToHaveCountAsync(1);
        mechanisms = await JoinStep.FiltersAsync(page, "Mechanisms");
        await mechanisms.GetByRole(AriaRole.Button, new() { Name = "Clear" }).ClickAsync();
        await JoinStep.DoneAsync(mechanisms);
        await Assertions.Expect(games).ToHaveCountAsync(total);

        // BGG's mechanism and type on the game's name, dotted, on hover, focus or tap (FR-013, MyPicks.html), and its types (T248).
        var wingspan = games.Filter(new() { HasText = "Wingspan" });
        await Assertions.Expect(wingspan.Locator(".mp-name")).ToHaveAttributeAsync("title", new System.Text.RegularExpressions.Regex("^BGG: .*Engine Building.*Strategy.* game\\."));
        await wingspan.Locator(".mp-name").ClickAsync();
        await Assertions.Expect(wingspan.Locator(".mp-about")).ToContainTextAsync("Engine Building");
        await Assertions.Expect(wingspan.Locator(".np-meta")).ToContainTextAsync("Strategy");
    }

    [Fact]
    public async Task An_attendee_picks_on_the_vote_screen_and_finds_themselves_first()
    {
        var page = await (await app.Browser.NewContextAsync()).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + app.NightPath);
        await WaitUntilLive(page);
        await JoinStep.AddNameAndPickAsync(page, "Sky");

        // The vote screen: 1st, 2nd and 3rd buttons per game, OK and Not for me, and button reordering (FR-016, FR-033).
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1, NameRegex = new System.Text.RegularExpressions.Regex("^My picks") })).ToBeVisibleAsync();
        await WaitUntilLive(page);
        await page.GetByRole(AriaRole.Button, new() { Name = "Pick: Wingspan" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Pick: Azul" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Move Azul up" }).ClickAsync();
        var ranked = page.GetByRole(AriaRole.List, new() { Name = "Your ranked picks" });
        await Assertions.Expect(ranked.GetByRole(AriaRole.Listitem).First).ToContainTextAsync("Azul");
        await page.GetByRole(AriaRole.Button, new() { Name = "Not for me: Pandemic" }).ClickAsync();
        // A Not for me game is hidden until "Show Not for me (1)" (MyPicks.html).
        await page.GetByRole(AriaRole.Button, new() { Name = "Show Not for me (1)" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Not for me: Pandemic" })).ToHaveAttributeAsync("aria-pressed", "true");
        await JoinStep.SavedAndBackAsync(page);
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
