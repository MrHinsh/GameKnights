using System.Text.RegularExpressions;
using GameKnights.GameNights.Contracts;
using GameKnights.Library.Contracts;
using GameKnights.People.Contracts;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// Game type (T248, boards 32 and 32b) at 1280x900 and 375x812, with BGG's types from the recorded stand-in (never the
/// live BGG): each card's type chips, the shared finder's "Game type" filter on the night's page, the vote screen,
/// Collection and the host's "Find a game", and the types a host gives a game not on BGG. Screenshots go to
/// GAMETYPE_SHOTS when it is set.
/// </summary>
[Collection(AppCollection.Name)]
public class GameTypeJourneyTests(RunningApp app)
{
    public static TheoryData<int, int> Sizes => new() { { 1280, 900 }, { 375, 812 } };

    private async Task<IPage> PageAsync(int width) =>
        await (await app.Browser.NewContextAsync(MyPagesTests.Size(width < 768))).NewPageAsync();

    private static Task Live(IPage page) => Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();

    private static async Task Shot(IPage page, string name)
    {
        if (Environment.GetEnvironmentVariable("GAMETYPE_SHOTS") is { Length: > 0 } folder)
        {
            Directory.CreateDirectory(folder);
            await page.ScreenshotAsync(new() { Path = Path.Combine(folder, name), FullPage = true });
        }
    }

    private static ILocator Card(ILocator list, string name) =>
        // On a phone the night page shows a game as one row, its card behind "who" (board 1c): the row names it.
        list.GetByRole(AriaRole.Listitem).Filter(new()
        {
            Has = list.Page.GetByRole(AriaRole.Heading, new() { Name = name, Exact = true })
                .Or(list.Page.Locator(".gn-row-name, strong", new() { HasTextRegex = new Regex($"^{Regex.Escape(name)}$") })),
        });

    /// <summary>One of the shared bar's filters, by its label.</summary>
    internal static ILocator Field(ILocator scope, string label) =>
        scope.Locator(".co-choice").Filter(new() { Has = scope.Page.Locator("span", new() { HasTextRegex = new Regex($"^{Regex.Escape(label)}$") }) });

    internal static async Task ChooseIn(ILocator filter, string type)
    {
        var choice = filter.GetByRole(AriaRole.Button).Filter(new() { HasTextRegex = new Regex($"^\\s*{Regex.Escape(type)}(\\s+\\d+)?\\s*$") });
        for (var i = 0; i < 5 && !await choice.IsVisibleAsync(); i++)
        {
            await filter.Locator("summary").ClickAsync();
            await Task.Delay(200);
        }

        await choice.ClickAsync();
        await filter.Locator("summary").ClickAsync(); // closed again, so it covers nothing
    }

    [Theory]
    [MemberData(nameof(Sizes))]
    public async Task The_night_page_filters_and_sorts_the_games_offered(int width, int height)
    {
        var page = await PageAsync(width);
        Assert.Equal(height, page.ViewportSize!.Height);
        await page.GotoAsync(app.BaseUrl + app.NightPath);
        await Live(page);
        await JoinStep.ShowGamesAsync(page);

        // NightPage.html: the search, then the Filters button on a phone or the filter chips on desktop, and Most wanted.
        if (width >= 768)
        {
            foreach (var label in new[] { "Game type", "Players", "Playing time", "Complexity", "Host", "Mechanisms" })
            {
                await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = $"{label} ▾" })).ToBeVisibleAsync();
            }
        }
        else
        {
            await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Filters", Exact = true })).ToBeVisibleAsync();
        }

        // "Most wanted ▾" is a chip, not a select (NightPage.html); it opens the shared Sort sheet: Most wanted, By name, Complexity, Playing time.
        var sort = page.Locator("button.np-sort:visible");
        await Assertions.Expect(sort).ToHaveTextAsync("Most wanted ▾");
        await Assertions.Expect(page.Locator(".np-sort select")).ToHaveCountAsync(0);
        await sort.ClickAsync();
        var orders = page.GetByRole(AriaRole.Dialog, new() { Name = "Sort" });
        await Assertions.Expect(orders.GetByRole(AriaRole.Radio)).ToHaveCountAsync(4);
        await Assertions.Expect(orders.Locator("label")).ToHaveTextAsync(["Most wanted", "By name", "Complexity", "Playing time"]);

        // By name puts the offered games in name order.
        var headings = page.Locator("li.np-game strong");
        await orders.GetByRole(AriaRole.Radio, new() { Name = "By name" }).ClickAsync(); // not CheckAsync: choosing closes the sheet, so there is no radio left to read
        await Assertions.Expect(orders).ToHaveCountAsync(0);
        await Assertions.Expect(sort).ToHaveTextAsync("By name ▾");
        await Assertions.Expect(headings.Nth(1)).ToBeVisibleAsync();
        var names = (await headings.AllTextContentsAsync()).Select(n => n.Trim()).ToList();
        Assert.True(names.Count > 1, "The sample night offers several games.");
        await Assertions.Expect(headings).ToHaveTextAsync([.. names.Order(StringComparer.CurrentCulture)]);

        // Enter in the search box does not leave the page; the search applies as typed.
        await page.Locator("#gn-search").FillAsync("Azul");
        await page.Keyboard.PressAsync("Enter");
        await Assertions.Expect(page.Locator("li.np-game")).ToHaveCountAsync(1);
        await Assertions.Expect(page).ToHaveURLAsync(new Regex(Regex.Escape(app.NightPath) + "$"));
        await MyPagesTests.NoSideScrollAsync(page);
        await Shot(page, $"night-bar-{width}.png");
    }

    [Theory]
    [MemberData(nameof(Sizes))]
    public async Task The_night_page_and_the_vote_screen_show_type_chips_and_filter_by_game_type(int width, int height)
    {
        var page = await PageAsync(width);
        Assert.Equal(height, page.ViewportSize!.Height);
        await page.GotoAsync(app.BaseUrl + app.NightPath);
        await Live(page);

        // Game type: Party leaves Codenames (Party in the recorded stand-in) and not Wingspan.
        var games = page.Locator(".np-games ul.np-list");
        await JoinStep.ShowGamesAsync(page);
        var filters = await JoinStep.FiltersAsync(page, "Game type");
        await JoinStep.ChooseAsync(filters, "Party");
        await JoinStep.DoneAsync(filters);
        await Assertions.Expect(Card(games, "Codenames")).ToBeVisibleAsync();
        await Assertions.Expect(Card(games, "Wingspan")).ToHaveCountAsync(0);
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Remove Party" })).ToBeVisibleAsync();
        await MyPagesTests.NoSideScrollAsync(page);
        await Shot(page, $"night-filter-{width}.png");
        await page.GetByRole(AriaRole.Button, new() { Name = "Remove Party" }).ClickAsync();
        await Assertions.Expect(Card(games, "Wingspan")).ToBeVisibleAsync();

        // Each card on My picks shows its types, BGG's subdomains (Azul is Family and Abstract in the recorded stand-in).
        await GoVoteAsync(page, width);
    }

    /// <summary>The vote screen has the same filter: Abstract leaves Azul.</summary>
    private static async Task GoVoteAsync(IPage page, int width)
    {
        await JoinStep.AddNameAndPickAsync(page, $"Typer{width}");
        await page.WaitForURLAsync(new Regex("/picks/"));
        // Enhanced navigation changes the address before it swaps the page: until the vote screen's own list is in,
        // the night page (its live marker, search and filters) is still there.
        await Assertions.Expect(page.GetByRole(AriaRole.List, new() { Name = "Games to pick from" })).ToBeAttachedAsync();
        await Live(page);
        // My picks' Game type filter, as on the Night page: the Filters sheet on a phone, the chip's dialog on desktop.
        var filters = await JoinStep.FiltersAsync(page, "Game type");
        await JoinStep.ChooseAsync(filters, "Abstract");
        await JoinStep.DoneAsync(filters);
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Pick: Azul" })).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Pick: Wingspan" })).ToHaveCountAsync(0);
        // Each card names its types (T248).
        await Assertions.Expect(page.Locator("li.np-game").Filter(new() { HasText = "Azul" }).Locator(".np-meta")).ToContainTextAsync("Abstract");
        await MyPagesTests.NoSideScrollAsync(page);
        await Shot(page, $"vote-filter-{width}.png");
    }
    [Theory]
    [MemberData(nameof(Sizes))]
    public async Task A_host_filters_the_games_found_by_type_and_gives_a_game_not_on_BGG_its_types(int width, int height)
    {
        IReadOnlyList<GameNightDto> upcoming;
        using (var scope = app.Services.CreateScope())
        {
            upcoming = await scope.ServiceProvider.GetRequiredService<IGameNightQueries>().GetUpcomingAsync(TestContext.Current.CancellationToken);
        }

        var path = app.ClubLinkPath + "/nights/" + upcoming[1].Id.Value; // the Host call is open on the second night
        var page = await PageAsync(width);
        Assert.Equal(height, page.ViewportSize!.Height);
        await page.GotoAsync(app.BaseUrl + path);
        await Live(page);
        await JoinStep.AddNameAndPickAsync(page, $"Typehost{width}");
        await page.WaitForURLAsync(new Regex("/picks/"));
        await page.GotoAsync(app.BaseUrl + path);
        await Live(page);
        await page.GetByRole(AriaRole.Button, new() { Name = "Host games" }).ClickAsync();

        // Escape in a filter closes the filter only, and focus goes back to its button.
        var open = page.Locator("section[aria-labelledby=find]").GetByRole(AriaRole.Button, new() { NameRegex = new Regex(width < 768 ? "^Filters" : "^Game type") });
        await open.ClickAsync();
        var filter = page.Locator(".np-ov [role=dialog]");
        await Assertions.Expect(filter).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Escape");
        await Assertions.Expect(filter).ToHaveCountAsync(0);
        await Assertions.Expect(open).ToBeFocusedAsync();
        await Assertions.Expect(page.GetByLabel("Game name or BoardGameGeek link")).ToBeVisibleAsync();

        // Find a game: "Codenames" finds two; Party keeps the one BGG calls a party game.
        await page.GetByLabel("Game name or BoardGameGeek link").FillAsync("Codenames");
        await page.GetByLabel("Game name or BoardGameGeek link").PressAsync("Enter");
        var hits = page.GetByRole(AriaRole.List, new() { Name = "Search results" });
        await Assertions.Expect(Card(hits, "Codenames: Critical Role Adventures").Locator(".type-chip.none")).ToHaveTextAsync("Unclassified");
        // HostGames.html: "Game type ▾" and the other chips on desktop, the Filters sheet on a phone.
        var find = page.Locator("section[aria-labelledby=find]");
        if (width < 768)
        {
            await find.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Filters") }).ClickAsync();
            var sheet = page.GetByRole(AriaRole.Dialog, new() { Name = "Filters" });
            await sheet.Locator("fieldset").Filter(new() { Has = page.Locator("legend", new() { HasText = "Game type" }) }).GetByRole(AriaRole.Button, new() { Name = "Party", Exact = true }).ClickAsync();
            await sheet.GetByRole(AriaRole.Button, new() { NameRegex = new Regex(@"^Show \d+ games?$") }).ClickAsync();
        }
        else
        {
            foreach (var chip in new[] { "Game type", "Players", "Playing time", "Complexity", "Owner", "Mechanisms" })
            {
                await Assertions.Expect(find.GetByRole(AriaRole.Button, new() { Name = $"{chip} ▾" })).ToBeVisibleAsync();
            }

            await find.GetByRole(AriaRole.Button, new() { Name = "Game type ▾" }).ClickAsync();
            var menu = page.GetByRole(AriaRole.Dialog, new() { Name = "Game type" });
            await menu.GetByRole(AriaRole.Checkbox, new() { Name = "Party", Exact = true }).CheckAsync();
            await menu.GetByRole(AriaRole.Button, new() { Name = "Close" }).ClickAsync();
        }

        await Assertions.Expect(Card(hits, "Codenames: Critical Role Adventures")).ToHaveCountAsync(0);
        await Assertions.Expect(Card(hits, "Codenames").Locator(".type-chip.on")).ToHaveTextAsync("Party");
        if (width >= 768)
        {
            // Complexity narrows the games found from their details: Heavy leaves none of these, Clear brings them back.
            await find.GetByRole(AriaRole.Button, new() { Name = "Complexity ▾" }).ClickAsync();
            var weight = page.GetByRole(AriaRole.Dialog, new() { Name = "Complexity" });
            await weight.GetByRole(AriaRole.Checkbox, new() { Name = "Heavy (3+)" }).CheckAsync();
            await weight.GetByRole(AriaRole.Button, new() { Name = "Close" }).ClickAsync();
            await Assertions.Expect(hits).ToContainTextAsync("No games match the filters.");
            await find.GetByRole(AriaRole.Button, new() { Name = "Complexity ▾" }).ClickAsync();
            await weight.GetByRole(AriaRole.Button, new() { Name = "Clear" }).ClickAsync();
            await weight.GetByRole(AriaRole.Button, new() { Name = "Close" }).ClickAsync();
            await Assertions.Expect(Card(hits, "Codenames")).ToHaveCountAsync(1);
        }

        await MyPagesTests.NoSideScrollAsync(page);
        await Shot(page, $"find-filter-{width}.png");

        // Not on BGG: the host gives it Party and Family; its card shows them, and editing changes them.
        await page.GetByRole(AriaRole.Button, new() { Name = "Not on BGG? Add it yourself" }).ClickAsync();
        var form = page.GetByRole(AriaRole.Form, new() { Name = "A game not on BGG" });
        var name = $"Typed Homebrew {width}";
        await form.GetByLabel("Name").FillAsync(name);
        await form.GetByLabel("Playing time (minutes)").FillAsync("40");
        var types = form.GetByRole(AriaRole.Group, new() { Name = "Game type (optional)" });
        await types.GetByRole(AriaRole.Button, new() { Name = "Party", Exact = true }).ClickAsync();
        await types.GetByRole(AriaRole.Button, new() { Name = "Family", Exact = true }).ClickAsync();
        await Assertions.Expect(types.GetByRole(AriaRole.Button, new() { Name = "Party", Exact = true })).ToHaveAttributeAsync("aria-pressed", "true");
        await Shot(page, $"not-on-bgg-form-{width}.png");
        await form.GetByRole(AriaRole.Button, new() { Name = "Add and nominate" }).ClickAsync();
        var mine = page.GetByRole(AriaRole.List, new() { Name = "Your nominations" }).GetByRole(AriaRole.Listitem).Filter(new() { HasText = name });
        await Assertions.Expect(mine).ToBeVisibleAsync();

        await mine.GetByRole(AriaRole.Button, new() { Name = $"Change the details of {name}" }).ClickAsync();
        var edit = page.GetByRole(AriaRole.Form, new() { Name = "Change the game's details" }).GetByRole(AriaRole.Group, new() { Name = "Game type (optional)" });
        await Assertions.Expect(edit.GetByRole(AriaRole.Button, new() { Name = "Family", Exact = true })).ToHaveAttributeAsync("aria-pressed", "true");
        await edit.GetByRole(AriaRole.Button, new() { Name = "Family", Exact = true }).ClickAsync();
        await edit.GetByRole(AriaRole.Button, new() { Name = "Children's", Exact = true }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Save details" }).ClickAsync();
        await mine.GetByRole(AriaRole.Button, new() { Name = $"Change the details of {name}" }).ClickAsync();
        var again = page.GetByRole(AriaRole.Form, new() { Name = "Change the game's details" }).GetByRole(AriaRole.Group, new() { Name = "Game type (optional)" });
        await Assertions.Expect(again.GetByRole(AriaRole.Button, new() { Name = "Children's", Exact = true })).ToHaveAttributeAsync("aria-pressed", "true");
        await Assertions.Expect(again.GetByRole(AriaRole.Button, new() { Name = "Family", Exact = true })).ToHaveAttributeAsync("aria-pressed", "false");
        await MyPagesTests.NoSideScrollAsync(page);
    }

    /// <summary>#45: "Show n games" on Host games counts the game types ticked in the sheet, so it is how many games are then shown.</summary>
    [Fact]
    public async Task The_Host_games_filter_button_says_how_many_games_the_ticked_types_leave()
    {
        IReadOnlyList<GameNightDto> upcoming;
        using (var scope = app.Services.CreateScope())
        {
            upcoming = await scope.ServiceProvider.GetRequiredService<IGameNightQueries>().GetUpcomingAsync(TestContext.Current.CancellationToken);
        }

        var path = app.ClubLinkPath + "/nights/" + upcoming[1].Id.Value; // the Host call is open on the second night
        var page = await PageAsync(375);
        await page.GotoAsync(app.BaseUrl + path);
        await Live(page);
        await JoinStep.AddNameAndPickAsync(page, "Counthost");
        await page.GotoAsync(app.BaseUrl + path);
        await Live(page);
        await page.GetByRole(AriaRole.Button, new() { Name = "Host games" }).ClickAsync();
        var filters = page.Locator("section[aria-labelledby=find]").GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Filters") });
        var sheet = page.GetByRole(AriaRole.Dialog, new() { Name = "Filters" });
        var party = sheet.GetByRole(AriaRole.Button, new() { Name = "Party", Exact = true });
        var show = sheet.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Show ") });

        // Before a search there is nothing to count (FilterSheet.dc.html).
        await filters.ClickAsync();
        await Assertions.Expect(show).ToHaveTextAsync("Show games");
        await sheet.GetByRole(AriaRole.Button, new() { Name = "Cancel" }).ClickAsync();

        await page.GetByLabel("Game name or BoardGameGeek link").FillAsync("Codenames");
        await page.GetByLabel("Game name or BoardGameGeek link").PressAsync("Enter");
        var nominate = page.GetByRole(AriaRole.List, new() { Name = "Search results" }).GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Nominate ") });
        await Assertions.Expect(nominate).ToHaveCountAsync(2);

        // Ticked: the one party game. Shown, it is the only one.
        await filters.ClickAsync();
        await Assertions.Expect(show).ToHaveTextAsync("Show 2 games");
        await party.ClickAsync();
        await Assertions.Expect(party).ToHaveAttributeAsync("aria-pressed", "true");
        await Assertions.Expect(show).ToHaveTextAsync("Show 1 game");
        await show.ClickAsync();
        await Assertions.Expect(nominate).ToHaveCountAsync(1);

        // Unticked: both again.
        await filters.ClickAsync();
        await Assertions.Expect(show).ToHaveTextAsync("Show 1 game");
        await party.ClickAsync();
        await Assertions.Expect(show).ToHaveTextAsync("Show 2 games");
        await show.ClickAsync();
        await Assertions.Expect(nominate).ToHaveCountAsync(2);
    }

    [Theory]
    [MemberData(nameof(Sizes))]
    public async Task Collection_shows_type_chips_and_filters_by_game_type_and_Unclassified(int width, int height)
    {
        var party = $"Club party game {width}";
        var plain = $"Plain club game {width}";
        using (var scope = app.Services.CreateScope())
        {
            var alex = (await scope.ServiceProvider.GetRequiredService<IPeopleQueries>().GetAccountsAsync(TestContext.Current.CancellationToken))
                .Single(p => p.DisplayName == "Alex Organiser").Id;
            var find = scope.ServiceProvider.GetRequiredService<IFindAGame>();
            await find.AddNotOnBggAsync(new OwnGameInput(party, 3, 8, 30, GameTypes: [GameTypes.Party]), alex, TestContext.Current.CancellationToken);
            await find.AddNotOnBggAsync(new OwnGameInput(plain, 2, 4, 60), alex, TestContext.Current.CancellationToken);
        }

        var page = await PageAsync(width);
        Assert.Equal(height, page.ViewportSize!.Height);
        await page.GotoAsync(app.BaseUrl + "/collection");
        await page.GetByRole(AriaRole.Button, new() { Name = "Dana Player" }).ClickAsync();
        await Live(page);
        await ClaimStep.AnswerNoneAsync(page, app.BaseUrl);
        await page.GotoAsync(app.BaseUrl + "/collection");
        await Live(page);
        var phone = width < 768;

        var list = page.GetByRole(AriaRole.List, new() { Name = "Games" });
        await page.Locator("#co-name").FillAsync($"game {width}");
        await Assertions.Expect(Card(list, party).Locator(".type-chip")).ToHaveTextAsync(["Party"]);
        await Assertions.Expect(Card(list, plain).Locator(".type-chip.none")).ToHaveTextAsync("Unclassified");

        // Party: the party game only, its chip highlighted.
        await CollectionMultiFilterJourneyTests.ApplyFiltersAsync(page, phone, ("Game type", "Party"));
        await Assertions.Expect(page.Locator(".sr-status")).ToContainTextAsync("Party");
        await Assertions.Expect(Card(list, plain)).ToHaveCountAsync(0);
        await Assertions.Expect(Card(list, party).Locator(".type-chip.on")).ToHaveTextAsync("Party");
        await MyPagesTests.NoSideScrollAsync(page);
        await Shot(page, $"collection-filter-{width}.png");

        // Unclassified can be chosen like any type.
        await CollectionMultiFilterJourneyTests.ApplyFiltersAsync(page, phone, ("Game type", "Party"), ("Game type", "Unclassified"));
        await Assertions.Expect(page.Locator(".sr-status")).ToContainTextAsync("Unclassified");
        await Assertions.Expect(Card(list, plain)).ToBeVisibleAsync();
        await Assertions.Expect(Card(list, party)).ToHaveCountAsync(0);
    }
}
