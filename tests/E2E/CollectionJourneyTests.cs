using System.Text.Json;
using System.Text.RegularExpressions;
using GameKnights.Games.Reference.Recorded;
using GameKnights.Library.Contracts;
using GameKnights.People.Contracts;
using GameKnights.SharedKernel;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// Members' BGG collections (T236, T240, T241), with BGG's collection answers recorded (never the live BGG): a member
/// saves their BGG username, the queued sync reads it, and then Collection (board 21 v2) shows their games and owners,
/// My account (board 22 v2) their own want-to-play list, and the host's search (board 7 v2) each game's want-to-play
/// and owned counts. Games are from tests/assets/senario-democracy-01.json. Desktop 1280×900 and phone 375×812.
/// </summary>
[Collection(AppCollection.Name)]
public class CollectionJourneyTests(RunningApp app)
{
    /// <summary>Games from the scenario file that the recorded BGG stand-in knows.</summary>
    private static List<GameReferenceData> ScenarioGames()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "assets", "senario-democracy-01.json")));
        var ids = doc.RootElement.GetProperty("games").EnumerateArray().Select(g => g.GetProperty("bggId").GetInt32()).ToHashSet();
        return RecordedBggStub.Catalogue.Where(g => ids.Contains(g.BggId)).ToList();
    }

    private async Task<PersonId> PersonAsync(string name)
    {
        using var scope = app.Services.CreateScope();
        return (await scope.ServiceProvider.GetRequiredService<IPeopleQueries>().GetAccountsAsync(TestContext.Current.CancellationToken)).Single(p => p.DisplayName == name).Id;
    }

    /// <summary>Wait for the saved username to reach Library (through the outbox), then run the due syncs as the minute worker does.</summary>
    private async Task SyncAsync(PersonId person, string username)
    {
        for (var i = 0; i < 100; i++)
        {
            using var scope = app.Services.CreateScope();
            var sync = scope.ServiceProvider.GetRequiredService<ISyncMemberCollections>();
            if ((await sync.GetStatusAsync(person, TestContext.Current.CancellationToken))?.BggUsername == username)
            {
                await sync.RunDueAsync(10, TestContext.Current.CancellationToken);
                return;
            }

            await Task.Delay(100);
        }

        throw new TimeoutException($"The BGG username {username} never reached the collection sync.");
    }

    private async Task<IPage> SignInAsync(string who, string path, bool phone)
    {
        var page = await (await app.Browser.NewContextAsync(MyPagesTests.Size(phone))).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + path);
        await page.GetByRole(AriaRole.Button, new() { Name = who }).ClickAsync();
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        await ClaimStep.AnswerNoneAsync(page, app.BaseUrl);
        return page;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_member_saves_their_BGG_username_and_sees_their_games_in_Collection_and_their_want_to_play_on_My_account(bool phone)
    {
        var games = ScenarioGames();
        var (owned, wanted) = (games[0], games[1]);
        var username = phone ? "dana-phone-bgg" : "dana-desk-bgg";
        app.Services.GetRequiredService<RecordedCollections>().Record(username,
            [new CollectionItem(owned.BggId, owned.Name, true, false), new CollectionItem(wanted.BggId, wanted.Name, false, true)]);
        using (var scope = app.Services.CreateScope())
        {
            // A host's game not on BGG is listed too, with no BGG link.
            await scope.ServiceProvider.GetRequiredService<IFindAGame>().AddNotOnBggAsync(
                new OwnGameInput("Club-made game", 3, 6, 40), await PersonAsync("Alex Organiser"), TestContext.Current.CancellationToken);
        }

        var page = await SignInAsync("Dana Player", "/me", phone);
        await page.GetByLabel("BGG username").FillAsync(username);
        await page.GetByRole(AriaRole.Region, new() { Name = "Unsaved changes" }).GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).ClickAsync();
        await Assertions.Expect(page.Locator(".sr-status")).ToHaveTextAsync("Your account is saved.");
        await SyncAsync(await PersonAsync("Dana Player"), username);

        // Board 22 v2: "My want to play", read from BGG, with a link to change it there.
        await page.ReloadAsync();
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        var mine = page.GetByRole(AriaRole.Region, new() { Name = "My want to play" });
        await Assertions.Expect(mine.GetByRole(AriaRole.Listitem)).ToHaveTextAsync([wanted.Name]);
        await Assertions.Expect(mine.GetByRole(AriaRole.Link, new() { Name = "Change it on BGG" })).ToHaveAttributeAsync("href", new Regex($"collection/user/{username}\\?wanttoplay=1$"));
        await MyPagesTests.NoSideScrollAsync(page);

        // Board 21 v2: the owned game, owned by "you"; the wanted game is not in the collection (nobody owns it).
        await page.GotoAsync(app.BaseUrl + "/collection");
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Collection", Exact = true })).ToBeVisibleAsync();
        var list = page.GetByRole(AriaRole.List, new() { Name = "Games" });
        var card = list.GetByRole(AriaRole.Listitem).Filter(new() { Has = page.GetByRole(AriaRole.Heading, new() { Name = owned.Name, Exact = true }) });
        await Assertions.Expect(card.Locator(".owned")).ToContainTextAsync("Owned by");
        await Assertions.Expect(card.Locator(".owned strong")).ToHaveTextAsync("you");
        await Assertions.Expect(card.GetByRole(AriaRole.Link, new() { Name = $"View {owned.Name} on BGG" })).ToHaveTextAsync("View on BGG");
        await Assertions.Expect(card.GetByRole(AriaRole.Link, new() { Name = $"View {owned.Name} on BGG" })).ToHaveAttributeAsync("href", $"https://boardgamegeek.com/boardgame/{owned.BggId}");
        await Assertions.Expect(card.Locator("summary")).ToHaveTextAsync(new Regex(@"^Want to play: \d+$"));
        await Assertions.Expect(list.GetByRole(AriaRole.Heading, new() { Name = wanted.Name, Exact = true })).ToHaveCountAsync(0);

        var own = list.GetByRole(AriaRole.Listitem).Filter(new() { Has = page.GetByRole(AriaRole.Heading, new() { Name = "Club-made game", Exact = true }) }).First;
        await Assertions.Expect(own).ToContainTextAsync("Not on BGG");
        await Assertions.Expect(own).ToContainTextAsync("Added by host Alex Organiser");
        await Assertions.Expect(own.GetByRole(AriaRole.Link, new() { NameRegex = new Regex("on BGG$") })).ToHaveCountAsync(0);
        await MyPagesTests.NoSideScrollAsync(page);

        // Filter by owner: only this member's games.
        await CollectionMultiFilterJourneyTests.ApplyFiltersAsync(page, phone, ("Owner", "Dana Player"));
        await Assertions.Expect(page.Locator(".sr-status")).ToContainTextAsync("Dana Player");
        await Assertions.Expect(list.GetByRole(AriaRole.Heading)).ToHaveTextAsync([owned.Name]);
        await MyPagesTests.Shot(page, phone ? "collection-phone-375.png" : "collection-desktop-1280.png");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task The_Collection_lists_A_to_Z_and_a_link_carries_another_order(bool phone)
    {
        var suffix = phone ? "phone" : "desk";
        using (var scope = app.Services.CreateScope())
        {
            // Two hosts' games (not Dana's: another test lists exactly her games): by name Blair's is first, by host Alex's.
            var find = scope.ServiceProvider.GetRequiredService<IFindAGame>();
            await find.AddNotOnBggAsync(new OwnGameInput($"Sortgame Zebra {suffix}", 2, 4, 30), await PersonAsync("Alex Organiser"), TestContext.Current.CancellationToken);
            await find.AddNotOnBggAsync(new OwnGameInput($"Sortgame Aardvark {suffix}", 2, 4, 30), await PersonAsync("Blair Organiser"), TestContext.Current.CancellationToken);
        }

        var page = await SignInAsync("Dana Player", "/collection", phone);
        await page.GotoAsync(app.BaseUrl + "/collection");
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        var list = page.GetByRole(AriaRole.List, new() { Name = "Games" });
        await page.GetByLabel("Search games", new() { Exact = true }).FillAsync("Sortgame");
        var mine = list.GetByRole(AriaRole.Heading).Filter(new() { HasTextRegex = new Regex($"{suffix}$") });
        await Assertions.Expect(mine).ToHaveTextAsync([$"Sortgame Aardvark {suffix}", $"Sortgame Zebra {suffix}"]);

        // Collection.dc.html draws no sort control: the page lists A to Z.
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Sort") })).ToHaveCountAsync(0);
        await MyPagesTests.NoSideScrollAsync(page);
        await MyPagesTests.Shot(page, phone ? "collection-sort-phone-375.png" : "collection-sort-desktop-1280.png");

        // A link with an order (as the page links carry it) still opens in that order.
        await page.GotoAsync(app.BaseUrl + "/collection?name=Sortgame&sort=host");
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        await Assertions.Expect(mine).ToHaveTextAsync([$"Sortgame Zebra {suffix}", $"Sortgame Aardvark {suffix}"]);
    }

    /// <summary>FR-101-3: the Collection's filters are remembered in this browser after a reload; the search text is not.</summary>
    [Fact]
    public async Task The_collection_remembers_its_filters_in_this_browser()
    {
        var page = await SignInAsync("Dana Player", "/collection", false);
        await page.GotoAsync(app.BaseUrl + "/collection");
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Players ▾" }).ClickAsync();
        var sheet = page.GetByRole(AriaRole.Dialog, new() { Name = "Players" });
        await sheet.GetByLabel("4+").CheckAsync();
        await sheet.GetByRole(AriaRole.Button, new() { Name = "Close" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Players: 4+ ▾" })).ToBeVisibleAsync();

        await page.ReloadAsync();
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Players: 4+ ▾" })).ToBeVisibleAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Clear", Exact = true }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Players ▾" })).ToBeVisibleAsync();
        await page.ReloadAsync();
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Players ▾" })).ToBeVisibleAsync();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_host_searching_sees_how_many_members_want_to_play_each_game_and_own_it(bool phone)
    {
        var game = ScenarioGames()[2];
        var suffix = phone ? "phone" : "desk";
        var recorded = app.Services.GetRequiredService<RecordedCollections>();
        recorded.Record($"alex-{suffix}", [new CollectionItem(game.BggId, game.Name, true, true)]);
        recorded.Record($"frankie-{suffix}", [new CollectionItem(game.BggId, game.Name, false, true)]);
        var alex = await PersonAsync("Alex Organiser");
        var dana = await PersonAsync("Dana Player");
        using (var scope = app.Services.CreateScope())
        {
            var sync = scope.ServiceProvider.GetRequiredService<ISyncMemberCollections>();
            await sync.UsernameChangedAsync(alex, $"alex-{suffix}", TestContext.Current.CancellationToken);
            await sync.UsernameChangedAsync(dana, $"frankie-{suffix}", TestContext.Current.CancellationToken);
            await sync.RunDueAsync(10, TestContext.Current.CancellationToken);
        }

        var page = await SignInAsync("Alex Organiser", "/host-call", phone);
        await page.GetByLabel("Game name or BoardGameGeek link").FillAsync(game.Name);
        await page.GetByLabel("Game name or BoardGameGeek link").PressAsync("Enter");
        var card = page.GetByRole(AriaRole.List, new() { Name = "Search results" }).GetByRole(AriaRole.Listitem)
            .Filter(new() { Has = page.GetByRole(AriaRole.Heading, new() { Name = game.Name, Exact = true }) });
        await Assertions.Expect(card.Locator("summary")).ToHaveTextAsync("Want to play: 2");
        await card.Locator("summary").ClickAsync();
        await Assertions.Expect(card.Locator(".wtp li")).ToHaveTextAsync(["Alex Organiser", "Dana Player"]);
        await Assertions.Expect(card.Locator(".owned")).ToHaveTextAsync("Owned by: 1 member");
        await MyPagesTests.NoSideScrollAsync(page);

        // A member who clears their username is no longer counted.
        using (var scope = app.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<ISyncMemberCollections>().UsernameChangedAsync(dana, null, TestContext.Current.CancellationToken);
        }

        await page.GetByLabel("Game name or BoardGameGeek link").PressAsync("Enter");
        await Assertions.Expect(card.Locator("summary")).ToHaveTextAsync("Want to play: 1");
    }
}
