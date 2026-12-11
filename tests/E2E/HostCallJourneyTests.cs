using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>Story 3 (quickstart 4): a signed-in host finds a game, nominates it, and can't pass the limit.</summary>
[Collection(AppCollection.Name)]
public class HostCallJourneyTests(RunningApp app)
{
    [Fact]
    public async Task A_host_nominates_up_to_the_limit_and_sees_BGG_details()
    {
        var page = await (await app.Browser.NewContextAsync()).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + "/host-call");
        await page.GetByRole(AriaRole.Button, new() { Name = "Alex Organiser" }).ClickAsync();
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        await ClaimStep.AnswerNoneAsync(page, app.BaseUrl);

        // Alex already offers Wingspan and Azul; the club allows 3.
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Your games (2 of 3)" })).ToBeVisibleAsync();

        await page.GetByLabel("Game name or BoardGameGeek link").FillAsync("https://boardgamegeek.com/boardgame/9209/ticket-to-ride");
        await page.GetByRole(AriaRole.Button, new() { Name = "Search", Exact = true }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Nominate Ticket to Ride" }).ClickAsync();

        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Your games (3 of 3)" })).ToBeVisibleAsync();
        var ticket = page.GetByRole(AriaRole.List, new() { Name = "Your nominations" }).GetByRole(AriaRole.Listitem).Filter(new() { HasText = "Ticket to Ride" });
        await Assertions.Expect(ticket).ToContainTextAsync("2–5 players");
        await Assertions.Expect(ticket).ToContainTextAsync("60 min");

        // A fourth is refused: the button is off.
        await page.GetByLabel("Game name or BoardGameGeek link").FillAsync("Carcassonne");
        await page.GetByRole(AriaRole.Button, new() { Name = "Search", Exact = true }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Nominate Carcassonne" })).ToBeDisabledAsync();
    }

    [Fact]
    public async Task A_search_shows_each_hit_as_a_game_card()
    {
        var page = await (await app.Browser.NewContextAsync()).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + "/host-call");
        await page.GetByRole(AriaRole.Button, new() { Name = "Alex Organiser" }).ClickAsync();
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        await ClaimStep.AnswerNoneAsync(page, app.BaseUrl);

        await page.GetByLabel("Game name or BoardGameGeek link").FillAsync("Splendor");
        await page.GetByRole(AriaRole.Button, new() { Name = "Search", Exact = true }).ClickAsync();

        var card = page.GetByRole(AriaRole.List, new() { Name = "Search results" }).GetByRole(AriaRole.Listitem).Filter(new() { HasText = "Splendor" });
        await Assertions.Expect(card.Locator("article.card img")).ToHaveAttributeAsync("src", new System.Text.RegularExpressions.Regex("geekdo-images"));
        await Assertions.Expect(card).ToContainTextAsync("2–4 players (best 3)");
        await Assertions.Expect(card).ToContainTextAsync("weight 1.8");
        await Assertions.Expect(card.GetByRole(AriaRole.Button, new() { Name = "Nominate Splendor" })).ToBeVisibleAsync();
    }
}
