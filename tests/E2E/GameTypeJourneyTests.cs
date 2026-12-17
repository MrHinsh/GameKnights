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
                .Or(list.Page.Locator(".gn-row-name", new() { HasTextRegex = new Regex($"^{Regex.Escape(name)}$") })),
        });

    private static Task ChooseType(IPage page, ILocator scope, string type) =>
        ChooseIn(Field(scope, "Game type").Locator("details.filter"), type);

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
    public async Task The_night_page_uses_the_Collections_filter_and_sort_bar_and_sorts_the_games_offered(int width, int height)
    {
        var page = await PageAsync(width);
        Assert.Equal(height, page.ViewportSize!.Height);
        await page.GotoAsync(app.BaseUrl + app.NightPath);
        await Live(page);

        // The same bar as the Collection: a search landmark with its search box, filters and sort.
        if (await JoinStep.FiltersAsync(page) is not { } filters)
        {
            // A phone with few games has the search box alone (board 1c); it still filters as typed.
            await page.Locator("#gn-search").FillAsync("Azul");
            await Assertions.Expect(page.Locator("ul.games").First.Locator(":scope > li")).ToHaveCountAsync(1);
            await MyPagesTests.NoSideScrollAsync(page);
            return;
        }

        var bar = filters.GetByRole(AriaRole.Search, new() { Name = "Filter games" }).First;
        await Assertions.Expect(bar).ToHaveClassAsync(new Regex(@"\bhi-filter\b"));
        await Assertions.Expect(bar.GetByLabel("Find a game, host or player")).ToBeVisibleAsync();
        var sort = bar.Locator("select[id$='-sort']");
        await Assertions.Expect(sort.Locator("option")).ToHaveTextAsync(["Most wanted", "By host", "A to Z"]);
        foreach (var label in new[] { "Complexity", "Game type", "Host", "BGG mechanisms" })
        {
            await Assertions.Expect(Field(bar, label).Locator("details.filter summary")).ToHaveCountAsync(1);
        }

        // A to Z puts the offered games in name order.
        var games = page.Locator("ul.games").First;
        await sort.SelectOptionAsync(new SelectOptionValue { Label = "A to Z" });
        await Assertions.Expect(games.Locator(":scope > li").Nth(1)).ToBeVisibleAsync();
        // The list is read once for its names, then the order is awaited: reading it straight after choosing the sort
        // could catch the list before the new order rendered.
        var headings = games.Locator(":scope > li").Locator(":is(h2, h3, h4, .gn-row-name):visible");
        var names = (await headings.AllTextContentsAsync()).Select(n => n.Trim()).ToList();
        Assert.True(names.Count > 1, "The sample night offers several games.");
        await Assertions.Expect(headings).ToHaveTextAsync([.. names.Order(StringComparer.OrdinalIgnoreCase)]);

        // Enter in the search box does not leave the page; the search applies as typed.
        await bar.GetByLabel("Find a game, host or player").FillAsync("Azul");
        await page.Keyboard.PressAsync("Enter");
        await Assertions.Expect(games.Locator(":scope > li")).ToHaveCountAsync(1);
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

        // Each card shows its types, BGG's subdomains (Azul is Family and Abstract in the recorded stand-in).
        var games = page.Locator("ul.games").First;
        await JoinStep.OpenCardAsync(page, "Azul");
        await JoinStep.OpenCardAsync(page, "Codenames");
        await Assertions.Expect(Card(games, "Azul").GetByRole(AriaRole.Group, new() { Name = "Game type" })).ToHaveTextAsync(new Regex("Family\\s*Abstract"));
        await Assertions.Expect(Card(games, "Codenames").Locator(".type-chip")).ToHaveTextAsync(["Party"]);

        // Game type: Party leaves Codenames, its chip highlighted; every game shown is a Party game.
        if (await JoinStep.FiltersAsync(page) is not { } filters)
        {
            // A phone with few games offers no filters on the night page (board 1c); the vote screen's is checked below.
            await GoVoteAsync(page, width);
            return;
        }

        await ChooseType(page, filters.Locator(".finder").First, "Party");
        await Assertions.Expect(Card(games, "Codenames")).ToBeVisibleAsync();
        await Assertions.Expect(Card(games, "Wingspan")).ToHaveCountAsync(0);
        await Assertions.Expect(Card(games, "Codenames").Locator(".type-chip.on")).ToHaveTextAsync("Party");
        foreach (var chips in await games.Locator(":scope > li .game-types").AllAsync())
        {
            await Assertions.Expect(chips).ToContainTextAsync("Party");
        }

        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Remove filter Party" })).ToBeVisibleAsync();
        await MyPagesTests.NoSideScrollAsync(page);
        await Shot(page, $"night-filter-{width}.png");
        await page.GetByRole(AriaRole.Button, new() { Name = "Remove filter Party" }).ClickAsync();
        await Assertions.Expect(Card(games, "Wingspan")).ToBeVisibleAsync();
        await page.Keyboard.PressAsync("Escape"); // closes the Filters sheet on a phone

        await GoVoteAsync(page, width);
    }

    /// <summary>The vote screen has the same filter: Abstract leaves Azul.</summary>
    private static async Task GoVoteAsync(IPage page, int width)
    {
        await JoinStep.AddNameAsync(page, $"Typer{width}");
        await page.WaitForURLAsync(new Regex("/picks/"));
        // Enhanced navigation changes the address before it swaps the page: until the vote screen's own list is in,
        // the night page (its live marker, search and filters) is still there.
        await Assertions.Expect(page.GetByRole(AriaRole.List, new() { Name = "Games to pick from" })).ToBeAttachedAsync();
        await Live(page);
        if (await JoinStep.FiltersAsync(page) is not { } filters)
        {
            // A phone with few games has the search box alone, as on the night page (board 1c); it still filters as typed.
            await page.Locator("#gn-search").FillAsync("Azul");
            await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Pick: Azul" })).ToBeVisibleAsync();
            await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Pick: Wingspan" })).ToHaveCountAsync(0);
            await MyPagesTests.NoSideScrollAsync(page);
            return;
        }

        await ChooseType(page, filters.Locator(".finder").First, "Abstract");
        await page.Keyboard.PressAsync("Escape"); // closes the Filters sheet on a phone
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Pick: Azul" })).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Pick: Wingspan" })).ToHaveCountAsync(0);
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
        await JoinStep.AddNameAsync(page, $"Typehost{width}");
        await page.WaitForURLAsync(new Regex("/picks/"));
        await page.GotoAsync(app.BaseUrl + path);
        await Live(page);
        await page.GetByRole(AriaRole.Button, new() { Name = "Host games" }).ClickAsync();

        // Find a game: "Codenames" finds two; Party keeps the one BGG calls a party game.
        await page.GetByLabel("Game name or BoardGameGeek link").FillAsync("Codenames");
        await page.GetByRole(AriaRole.Button, new() { Name = "Search", Exact = true }).ClickAsync();
        var hits = page.GetByRole(AriaRole.List, new() { Name = "Search results" });
        await Assertions.Expect(Card(hits, "Codenames: Critical Role Adventures").Locator(".type-chip.none")).ToHaveTextAsync("Unclassified");
        await ChooseType(page, page.Locator("section[aria-labelledby=find]"), "Party");
        await Assertions.Expect(Card(hits, "Codenames: Critical Role Adventures")).ToHaveCountAsync(0);
        await Assertions.Expect(Card(hits, "Codenames").Locator(".type-chip.on")).ToHaveTextAsync("Party");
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
        await Assertions.Expect(mine.Locator(".type-chip")).ToHaveTextAsync(["Family", "Party"]);

        await mine.GetByRole(AriaRole.Button, new() { Name = $"Change the details of {name}" }).ClickAsync();
        var edit = page.GetByRole(AriaRole.Form, new() { Name = "Change the game's details" }).GetByRole(AriaRole.Group, new() { Name = "Game type (optional)" });
        await Assertions.Expect(edit.GetByRole(AriaRole.Button, new() { Name = "Family", Exact = true })).ToHaveAttributeAsync("aria-pressed", "true");
        await edit.GetByRole(AriaRole.Button, new() { Name = "Family", Exact = true }).ClickAsync();
        await edit.GetByRole(AriaRole.Button, new() { Name = "Children's", Exact = true }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Save details" }).ClickAsync();
        await Assertions.Expect(mine.Locator(".type-chip")).ToHaveTextAsync(["Party", "Children's"]);
        await MyPagesTests.NoSideScrollAsync(page);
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
        var typeFilter = Field(page.Locator("body"), "Game type").Locator("details.filter");

        var list = page.GetByRole(AriaRole.List, new() { Name = "Games" });
        await page.Locator("#co-name").FillAsync($"game {width}");
        await page.GetByRole(AriaRole.Button, new() { Name = "Show games" }).ClickAsync();
        await Assertions.Expect(Card(list, party).Locator(".type-chip")).ToHaveTextAsync(["Party"]);
        await Assertions.Expect(Card(list, plain).Locator(".type-chip.none")).ToHaveTextAsync("Unclassified");

        // Party: the party game only, its chip highlighted.
        await ChooseIn(typeFilter, "Party");
        await page.GetByRole(AriaRole.Button, new() { Name = "Show games" }).ClickAsync();
        await Assertions.Expect(page.Locator(".sr-status")).ToContainTextAsync("Party");
        await Assertions.Expect(Card(list, plain)).ToHaveCountAsync(0);
        await Assertions.Expect(Card(list, party).Locator(".type-chip.on")).ToHaveTextAsync("Party");
        await MyPagesTests.NoSideScrollAsync(page);
        await Shot(page, $"collection-filter-{width}.png");

        // Unclassified can be chosen like any type.
        await ChooseIn(typeFilter, "Party");
        await ChooseIn(typeFilter, "Unclassified");
        await page.GetByRole(AriaRole.Button, new() { Name = "Show games" }).ClickAsync();
        await Assertions.Expect(page.Locator(".sr-status")).ToContainTextAsync("Unclassified");
        await Assertions.Expect(Card(list, plain)).ToBeVisibleAsync();
        await Assertions.Expect(Card(list, party)).ToHaveCountAsync(0);
    }
}
