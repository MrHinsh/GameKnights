using System.Net;
using System.Reflection;
using GameKnights.Api.Client.Screens;
using GameKnights.GameNights.Contracts;
using GameKnights.Library.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.Selection.Mcp;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;
using GameKnights.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.Tests.Api;

/// <summary>
/// Finding a game over HTTP and through the assistant, signed in and through the club link: at once from the club's own games
/// alone, or with BGG's others too; and an expansion is never offered as a game by any route.
/// </summary>
public sealed class GameSearchClubGamesOnlyTests : IAsyncLifetime
{
    private const string LinkToAddOn = "That link is for an expansion or accessory, so it can't be offered as a game. Offer the main game, then add the expansion to it.";
    private const string NotAGame = "That's an expansion or accessory, so it can't be offered as a game. Offer the main game, then add the expansion to it.";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private readonly FakeGameReference _bgg = new();
    private readonly NightReads _nightReads = new();
    private readonly ApiApp _app;

    public GameSearchClubGamesOnlyTests() => _app = new ApiApp
    {
        Configure = services =>
        {
            services.AddSingleton<IGameReference>(_bgg);
            var nights = services.Last(d => d.ServiceType == typeof(IGameNightQueries));
            services.Add(new ServiceDescriptor(typeof(IGameNightQueries), sp => Counted.Around(
                (IGameNightQueries)(nights.ImplementationFactory?.Invoke(sp) ?? ActivatorUtilities.CreateInstance(sp, nights.ImplementationType!)), _nightReads), nights.Lifetime));
        },
    };

    public sealed class NightReads
    {
        public int Count { get; set; }
    }

    /// <summary>GameNights' queries, counting each call.</summary>
    public class Counted : DispatchProxy
    {
        private IGameNightQueries _inner = null!;
        private NightReads _reads = null!;

        public static IGameNightQueries Around(IGameNightQueries inner, NightReads reads)
        {
            var proxy = Create<IGameNightQueries, Counted>();
            (((Counted)(object)proxy)._inner, ((Counted)(object)proxy)._reads) = (inner, reads);
            return proxy;
        }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            _reads.Count++;
            return targetMethod!.Invoke(_inner, args);
        }
    }

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    private static GameReferenceData Data(int id, string name, bool addOn = false) => new(id, name, null, 2, 4, 3, 45, 2.1m, 7.5m, AddOn: addOn);

    private void OnBgg(params GameReferenceData[] games) => games.ToList().ForEach(g => _bgg.Games[g.BggId] = g);

    /// <summary>The same search by each route: signed in, through the club link with no sign-in, and the assistant's tool.</summary>
    private IEnumerable<Func<string, bool?, string?, Task<IReadOnlyList<GameSearchHitView>>>> Routes()
    {
        static string Query(string text, bool? clubOnly, string? sort) =>
            $"games/search?q={Uri.EscapeDataString(text)}{(clubOnly is { } only ? $"&clubGamesOnly={(only ? "true" : "false")}" : "")}{(sort is null ? "" : $"&sort={sort}")}";
        yield return (text, clubOnly, sort) => _app.Member.Get($"/api/{Query(text, clubOnly, sort)}").Ok<IReadOnlyList<GameSearchHitView>>();
        yield return (text, clubOnly, sort) => _app.Anonymous.Get($"/api/n/{_app.ClubLink}/{Query(text, clubOnly, sort)}").Ok<IReadOnlyList<GameSearchHitView>>();
        yield return (text, clubOnly, sort) => GameChoiceTools.SearchGames(ToolApi.For(_app.Member), text, null, sort, clubOnly, ct: Ct);
    }

    private async Task RefusedEverywhereAsync(string text, bool clubOnly, HttpStatusCode status, string code, string message)
    {
        var query = $"games/search?q={Uri.EscapeDataString(text)}{(clubOnly ? "&clubGamesOnly=true" : "")}";
        foreach (var call in new[] { () => _app.Member.Get($"/api/{query}"), () => _app.Anonymous.Get($"/api/n/{_app.ClubLink}/{query}") })
        {
            await call().Refused(status, code);
            using var again = await call();
            using var problem = System.Text.Json.JsonDocument.Parse(await again.Content.ReadAsStringAsync(Ct));
            Assert.Equal(message, problem.RootElement.GetProperty("title").GetString());
        }

        var tool = await Assert.ThrowsAnyAsync<Exception>(() => GameChoiceTools.SearchGames(ToolApi.For(_app.Member), text, clubGamesOnly: clubOnly, ct: Ct));
        Assert.Contains(code, tool.Message, StringComparison.Ordinal);
        Assert.Contains(message, tool.Message, StringComparison.Ordinal);
    }

    [Fact]
    [Covers("GET", "/api/games/search")]
    [Covers("GET", "/api/n/{link}/games/search")]
    public async Task The_clubs_games_alone_answer_while_BGG_is_held_up_and_never_ask_it()
    {
        _bgg.Hold();
        foreach (var search in Routes())
        {
            Assert.Equal("CATAN", Assert.Single(await search("catan", true, null)).Name);
            Assert.Equal("CATAN", Assert.Single(await search("https://boardgamegeek.com/boardgame/13/catan", true, null)).Name);
            Assert.Empty(await search("https://boardgamegeek.com/boardgame/999999", true, null));
            Assert.Empty(await search("Nothing the club has", true, null));
        }

        Assert.Equal(0, _bgg.Calls);
        await RefusedEverywhereAsync("c", true, HttpStatusCode.BadRequest, "query-too-short", "Type at least two letters, or paste a BGG link.");
    }

    [Fact]
    public async Task Left_out_or_false_BGGs_others_follow_the_clubs_and_asking_again_in_another_order_asks_BGG_nothing()
    {
        OnBgg(Data(13, "CATAN"), Data(500001, "A Catan nobody owns"));
        foreach (var search in Routes())
        {
            Assert.Equal(["CATAN", "A Catan nobody owns"], (await search("catan", null, null)).Select(h => h.Name).Order(StringComparer.Ordinal).Reverse());
            Assert.Equal(["A Catan nobody owns", "CATAN"], (await search("catan", false, "name")).Select(h => h.Name));
        }

        Assert.Equal((1, 1), (_bgg.SearchCalls.Count, _bgg.ManyCalls.Count));
    }

    [Fact]
    public async Task When_BGG_does_not_answer_the_full_search_is_refused_even_with_club_matches_and_the_clubs_games_still_answer()
    {
        _bgg.Down = true;

        await RefusedEverywhereAsync("catan", false, HttpStatusCode.Conflict, "bgg-unavailable",
            "BoardGameGeek isn't answering right now. Try again in a minute. The club's own games can still be searched.");
        foreach (var search in Routes())
        {
            Assert.Equal("CATAN", Assert.Single(await search("catan", true, null)).Name);
        }
    }

    [Fact]
    public async Task BGGs_other_games_alone_follow_the_clubs_by_every_route_and_asking_for_both_alone_is_refused()
    {
        // A search saves what it finds, so each route looks for a game of its own.
        OnBgg(Data(13, "CATAN"), Data(500001, "A cat"), Data(500002, "A tan"), Data(500003, "Data"));
        const string Link = "https://boardgamegeek.com/boardgame/13/catan";
        static string Query(string text, string only) => $"games/search?q={Uri.EscapeDataString(text)}{only}";
        foreach (var (typed, found, search) in new (string, string, Func<string, Task<IReadOnlyList<GameSearchHitView>>>)[]
        {
            ("cat", "A cat", text => _app.Member.Get("/api/" + Query(text, "&otherBggGamesOnly=true")).Ok<IReadOnlyList<GameSearchHitView>>()),
            ("tan", "A tan", text => _app.Anonymous.Get($"/api/n/{_app.ClubLink}/{Query(text, "&otherBggGamesOnly=true")}").Ok<IReadOnlyList<GameSearchHitView>>()),
            ("ata", "Data", text => GameChoiceTools.SearchGames(ToolApi.For(_app.Member), text, otherBggGamesOnly: true, ct: Ct)),
        })
        {
            Assert.Equal(found, Assert.Single(await search(typed)).Name);
            Assert.Empty(await search(Link));
        }

        var calls = _bgg.Calls;
        const string Both = "&clubGamesOnly=true&otherBggGamesOnly=true";
        await _app.Member.Get("/api/" + Query("catan", Both)).Refused(HttpStatusCode.BadRequest, "invalid-filter");
        await _app.Anonymous.Get($"/api/n/{_app.ClubLink}/{Query("catan", Both)}").Refused(HttpStatusCode.BadRequest, "invalid-filter");
        var tool = await Assert.ThrowsAnyAsync<Exception>(() => GameChoiceTools.SearchGames(ToolApi.For(_app.Member), "catan", clubGamesOnly: true, otherBggGamesOnly: true, ct: Ct));
        Assert.Contains("invalid-filter", tool.Message, StringComparison.Ordinal);
        Assert.Equal(calls, _bgg.Calls);

        _bgg.Down = true;
        await _app.Member.Get("/api/" + Query("another", "&otherBggGamesOnly=true")).Refused(HttpStatusCode.Conflict, "bgg-unavailable");
    }

    [Fact]
    public async Task A_search_through_the_club_link_loads_no_night()
    {
        OnBgg(Data(13, "CATAN"));
        _nightReads.Count = 0;

        await _app.Anonymous.Get($"/api/n/{_app.ClubLink}/games/search?q=catan").Ok();
        await _app.Anonymous.Get($"/api/n/{_app.ClubLink}/games/search?q=catan&clubGamesOnly=true").Ok();
        await _app.Anonymous.Get("/api/n/not-the-link/games/search?q=catan").Refused(HttpStatusCode.NotFound, "link-invalid");

        Assert.Equal(0, _nightReads.Count);
        // The count works: a night's own page reads it.
        await _app.Anonymous.Get($"/api/n/{_app.ClubLink}/nights/{_app.NextNight.Value}").Ok();
        Assert.NotEqual(0, _nightReads.Count);
    }

    private async Task<T> UseAsync<T>(Func<IServiceProvider, Task<T>> use)
    {
        using var scope = _app.Services.CreateScope();
        return await use(scope.ServiceProvider);
    }

    [Fact]
    public async Task An_expansion_is_refused_as_a_game_by_every_route_and_nothing_is_offered()
    {
        OnBgg(Data(500002, "Catan: Boats", addOn: true));
        await RefusedEverywhereAsync("https://boardgamegeek.com/boardgameexpansion/500002", false, HttpStatusCode.NotFound, "game-not-found", LinkToAddOn);

        var night = _app.NextNight.Value;
        async Task<int> Offered() => (await UseAsync(sp => sp.GetRequiredService<ISelectionQueries>().GetOfferedGamesAsync(_app.NextNight, Ct))).Count;
        var before = await Offered();

        // By its BGG id, which saves it with its mark, and then as the saved game it is.
        await _app.Member.Post($"/api/game-nights/{night}/nominations", new { bggId = 500002, preferred = false }).Refused(HttpStatusCode.NotFound, "game-not-found");
        var saved = (await UseAsync(sp => sp.GetRequiredService<IRecordGames>().FindAsync(500002, Ct)))!;
        Assert.True(saved.AddOn);
        await _app.Member.Post($"/api/game-nights/{night}/nominations", new { gameId = saved.Id.Value, preferred = false }).Refused(HttpStatusCode.NotFound, "game-not-found");
        await _app.Organiser.Post($"/api/game-nights/{night}/nominations/for/{_app.Ellis.Value}", new { bggId = 500002, preferred = false }).Refused(HttpStatusCode.NotFound, "game-not-found");
        var frankie = _app.NameOnly.First().Value;
        var browser = await _app.AttendeeAsAsync(frankie);
        await browser.Post($"/api/n/{_app.ClubLink}/nights/{night}/host-call/{frankie.Value}/nominations", new { bggId = 500002, preferred = false }).Refused(HttpStatusCode.NotFound, "game-not-found");

        foreach (var tool in new Func<Task>[]
        {
            () => GameChoiceTools.NominateGame(ToolApi.For(_app.Member), night, false, bggId: 500002, ct: Ct),
            () => NominateForMemberTools.NominateForMember(ToolApi.For(_app.Organiser), night, _app.Ellis.Value, true, bggId: 500002, ct: Ct),
        })
        {
            Assert.Contains(NotAGame, (await Assert.ThrowsAnyAsync<Exception>(tool)).Message, StringComparison.Ordinal);
        }

        Assert.Equal(before, await Offered());

        // A club file says what happened, so its nominations are kept.
        Assert.True((await UseAsync(sp => sp.GetRequiredService<INominate>().NominateAsync(
            new NominateRequest(_app.NextNight, saved.Id, false, null, null), _app.Blair, _app.Alex, Channel.Import, Ct))).IsSuccess);
        Assert.Equal(before + 1, await Offered());
    }

    [Fact]
    public async Task A_game_offered_before_it_was_marked_stays_and_its_host_can_still_change_it()
    {
        OnBgg(Data(500003, "Catan: Bridges"));
        var night = $"/api/game-nights/{_app.NextNight.Value}/nominations";
        var nid = Assert.Single((await _app.Member.Post(night, new { bggId = 500003, preferred = false }).Ok<HostCallView>()).Mine).NominationId;

        // BGG now lists it as an expansion.
        _bgg.SearchHits = [new(500003, "Catan: Bridges", null, AddOn: true)];
        Assert.DoesNotContain("Catan: Bridges", (await _app.Member.Get("/api/games/search?q=catan").Ok<IReadOnlyList<GameSearchHitView>>()).Select(h => h.Name));

        await _app.Member.Put($"{night}/{nid}/players", new { minPlayers = 2, maxPlayers = 3 }).Ok();
        await _app.Member.Post($"{night}/{nid}/expansions", new { name = "More planks" }).Ok();
        var after = await _app.Member.Put($"{night}/{nid}/tutorial", new { tutorialLink = "https://example.test/bridges" }).Ok<HostCallView>();
        Assert.Equal(nid, Assert.Single(after.Mine).NominationId);
    }
}
