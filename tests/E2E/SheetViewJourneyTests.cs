using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// Sheet view (#113, quickstart S1-S5) to the board SheetView.dc.html, on a phone (390x844) and a desktop (1280x800):
/// four columns in order, seven-row cards, "Participant" on screen, a popup only from your own cells, no free text on
/// the sheet, and no sideways scroll of the page: only the sheet scrolls.
/// </summary>
[Collection(AppCollection.Name)]
public class SheetViewJourneyTests(RunningApp app)
{
    public static TheoryData<int, int> Sizes => new() { { 390, 844 }, { 1280, 800 } };

    private async Task<IPage> PageAsync(int width, int height) =>
        await (await app.Browser.NewContextAsync(width < 768
            ? new BrowserNewContextOptions { ViewportSize = new() { Width = width, Height = height }, IsMobile = true, HasTouch = true }
            : new BrowserNewContextOptions { ViewportSize = new() { Width = width, Height = height } })).NewPageAsync();

    private string SheetPath => app.NightPath + "?view=SheetView";

    private async Task OpenAsync(IPage page)
    {
        await page.GotoAsync(app.BaseUrl + SheetPath);
        await Assertions.Expect(page.Locator("[data-sheet]")).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("[data-sheet-live=true]")).ToBeAttachedAsync();
    }

    [Theory]
    [MemberData(nameof(Sizes))]
    public async Task The_sheet_has_four_columns_in_order_seven_row_cards_and_no_sideways_page_scroll(int width, int height)
    {
        var page = await PageAsync(width, height);
        await OpenAsync(page);

        var headings = await page.Locator("[data-sheet] h2.sv-hd").EvaluateAllAsync<string[]>("hs => hs.map(h => h.firstChild.textContent.trim())");
        Assert.Equal(["Nominations", "Voting", "Tables", "Useful links"], headings);

        // Every card is seven rows, in every column.
        var rows = await page.Locator("[data-card]").EvaluateAllAsync<int[]>(
            "cs => cs.map(c => getComputedStyle(c).gridTemplateRows.split(' ').length)");
        Assert.NotEmpty(rows);
        Assert.All(rows, r => Assert.Equal(7, r));

        // "Participant" is the screen's word; the help note is there; the Useful links are text only.
        await Assertions.Expect(page.Locator("[data-card=participant]").First).ToContainTextAsync("Participant 01");
        await Assertions.Expect(page.Locator("p.help[role=note]")).ToContainTextAsync("sign-up sheet");
        Assert.Equal(0, await page.Locator(".sv-links a").CountAsync());

        // The page never scrolls sideways; the sheet does.
        var pageWider = await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth > document.documentElement.clientWidth");
        Assert.False(pageWider);
        var sheetScrolls = await page.Locator("[data-sheet]").EvaluateAsync<bool>("s => s.scrollWidth > s.clientWidth");
        Assert.True(sheetScrolls);

        // No free-text input on the sheet itself.
        Assert.Equal(0, await page.Locator("[data-sheet] input, [data-sheet] textarea").CountAsync());
    }

    [Theory]
    [MemberData(nameof(Sizes))]
    public async Task A_visitor_opens_no_popup_from_other_peoples_cards(int width, int height)
    {
        var page = await PageAsync(width, height);
        await OpenAsync(page);

        // With no name on this browser no card is yours: nothing on a card is a button.
        Assert.Equal(0, await page.Locator("[data-card] button").CountAsync());
        Assert.Equal(0, await page.Locator("[data-mine=true]").CountAsync());
        await page.Locator("[data-card=participant]").First.ClickAsync();
        Assert.Equal(0, await page.Locator("[role=dialog]").CountAsync());
    }

    [Fact]
    public async Task A_host_nominates_from_the_game_finder_in_Host_games_and_their_card_shows_the_game()
    {
        // The second night has its host call open (sample club).
        GameKnights.SharedKernel.GameNightId next;
        using (var scope = Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.CreateScope(app.Services))
        {
            var nights = Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetRequiredService<GameKnights.GameNights.Contracts.IGameNightQueries>(scope.ServiceProvider);
            next = (await nights.GetUpcomingAsync(TestContext.Current.CancellationToken)).Select(n => n.Id).First(id => id != app.CurrentNight);
        }

        var page = await PageAsync(1280, 800);
        await page.GotoAsync(app.BaseUrl + app.ClubLinkPath + "/nights/" + next.Value + "?view=SheetView");
        await Assertions.Expect(page.Locator("[data-sheet-live=true]")).ToBeAttachedAsync();

        // No name yet: Host games asks for it first, then opens the shared game finder.
        await page.GetByRole(AriaRole.Button, new() { Name = "Host games" }).ClickAsync();
        var join = page.GetByRole(AriaRole.Dialog, new() { Name = "Join name" });
        var name = "Host" + Guid.NewGuid().ToString("N")[..6];
        await join.GetByLabel("Your name").FillAsync(name);
        await join.GetByRole(AriaRole.Button, new() { Name = "I'm new" }).ClickAsync();
        await Assertions.Expect(page.Locator("[data-mine=true]")).ToContainTextAsync(name);

        await page.GetByRole(AriaRole.Button, new() { Name = "Host games" }).ClickAsync();
        var host = page.GetByRole(AriaRole.Dialog, new() { Name = "Host games" });
        await host.GetByLabel("Game name or BoardGameGeek link").FillAsync("Carcassonne");
        await host.GetByRole(AriaRole.Button, new() { Name = "Search", Exact = true }).ClickAsync();
        await host.GetByRole(AriaRole.Button, new() { Name = "Nominate Carcassonne" }).ClickAsync();
        // The count heading is the Night page's own since #101's Host games board; the shared finder lists the host's games.
        await Assertions.Expect(host.GetByRole(AriaRole.List, new() { Name = "Your nominations" })).ToContainTextAsync("Carcassonne");
        await host.GetByRole(AriaRole.Button, new() { Name = "Close" }).ClickAsync();

        var mine = page.Locator(".sv-host .sv-mine");
        await Assertions.Expect(mine).ToContainTextAsync(name);
        await Assertions.Expect(mine).ToContainTextAsync("Carcassonne");
    }

    [Fact]
    public async Task Joining_by_name_makes_your_card_and_one_tap_plus_one_choice_saves_a_pick()
    {
        var page = await PageAsync(390, 844);
        await OpenAsync(page);

        await page.GetByRole(AriaRole.Button, new() { Name = "+ Attending this week" }).ClickAsync();
        var join = page.GetByRole(AriaRole.Dialog, new() { Name = "Join name" });
        await Assertions.Expect(join).ToBeVisibleAsync();
        var name = "Sheet" + Guid.NewGuid().ToString("N")[..6];
        await join.GetByLabel("Your name").FillAsync(name);
        await join.GetByRole(AriaRole.Button, new() { Name = "I'm new" }).ClickAsync();

        var mine = page.Locator("[data-mine=true]");
        await Assertions.Expect(mine).ToContainTextAsync(name);

        // One tap on your own 1st Choice, one tap on a game: saved.
        await mine.GetByRole(AriaRole.Button, new() { NameRegex = new System.Text.RegularExpressions.Regex("^1st Choice") }).ClickAsync();
        var choice = page.GetByRole(AriaRole.Dialog, new() { Name = "Your 1st choice" });
        await Assertions.Expect(choice).ToBeVisibleAsync();
        await choice.GetByRole(AriaRole.Button, new() { NameRegex = new System.Text.RegularExpressions.Regex("^Choose .+ as your 1st choice$") }).First.ClickAsync();
        await Assertions.Expect(choice.GetByRole(AriaRole.Button, new() { Name = "1st ✓" })).ToBeVisibleAsync();
        await choice.GetByRole(AriaRole.Button, new() { Name = "Close" }).ClickAsync();
        await Assertions.Expect(mine.Locator(".sv-r").Nth(1)).Not.ToContainTextAsync("Choose…");
    }
}
