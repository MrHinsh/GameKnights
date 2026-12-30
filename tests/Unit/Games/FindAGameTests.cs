using GameKnights.Library.Application;
using GameKnights.Library.Contracts;
using GameKnights.Library.Data;
using GameKnights.Library.Domain;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;
using GameKnights.Tests.Fakes;

namespace GameKnights.Tests.Unit.Games;

/// <summary>"Find a game": the club's own games at once, BGG asked as little as possible, and expansions never offered.</summary>
public class FindAGameTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    internal sealed class Games : IGameRepository
    {
        public List<Game> All { get; } = [];
        public ListOutbox Events { get; } = new();
        public IOutbox Outbox => Events;
        public int Saves { get; private set; }

        /// <summary>How many times the club's games were read by name or for a search.</summary>
        public int SearchReads { get; private set; }

        public Task<Game?> GetAsync(GameId id, CancellationToken ct) => Task.FromResult(All.FirstOrDefault(g => g.Id == id));
        public Task<Game?> FindByBggIdAsync(int bggId, CancellationToken ct) => Task.FromResult(All.FirstOrDefault(g => g.BggId == bggId));
        public Task<IReadOnlyList<Game>> GetManyAsync(IReadOnlyCollection<GameId> ids, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<Game>>(All.Where(g => ids.Contains(g.Id)).ToList());
        public Task<IReadOnlyDictionary<GameId, decimal>> GetWeightsAsync(IReadOnlyCollection<GameId> ids, CancellationToken ct) =>
            Task.FromResult<IReadOnlyDictionary<GameId, decimal>>(All.Where(g => ids.Contains(g.Id)).ToDictionary(g => g.Id, g => g.Weight));
        public Task<IReadOnlyDictionary<GameId, string>> GetNamesAsync(IReadOnlyCollection<GameId> ids, CancellationToken ct) =>
            Task.FromResult<IReadOnlyDictionary<GameId, string>>(All.Where(g => ids.Contains(g.Id)).ToDictionary(g => g.Id, g => g.Name));

        // The store's queries in memory; the SQL ones are tested against SQLite in Integration (GameSearchStorageTests).
        public Task<IReadOnlyList<GameDto>> SearchByNameAsync(string text, int take, CancellationToken ct)
        {
            SearchReads++;
            return Task.FromResult<IReadOnlyList<GameDto>>([.. All.Where(g => !g.AddOn && g.Name.Contains(text, StringComparison.OrdinalIgnoreCase))
                .OrderBy(g => g.Name, StringComparer.Ordinal).Take(take).Select(Read)]);
        }

        public async Task<IReadOnlyList<int?>> GetBggIdsByNameAsync(string text, int take, CancellationToken ct) =>
            [.. (await SearchByNameAsync(text, take, ct)).Select(g => g.BggId)];

        public Task<IReadOnlyList<GameDto>> GetWithoutExpansionListAsync(IReadOnlyCollection<int> bggIds, CancellationToken ct)
        {
            SearchReads++;
            return Task.FromResult<IReadOnlyList<GameDto>>([.. All.Where(g => g.BggId is { } id && bggIds.Contains(id)).Select(Read)]);
        }

        public Task<bool?> FindAddOnMarkAsync(int bggId, CancellationToken ct) => Task.FromResult(All.FirstOrDefault(g => g.BggId == bggId)?.AddOn);

        public Task<(string Name, int MaxPlayers)?> FindNameAndMaxPlayersAsync(int bggId, CancellationToken ct) =>
            Task.FromResult(All.FirstOrDefault(g => g.BggId == bggId) is { } g ? (g.Name, g.MaxPlayers) : ((string, int)?)null);

        private static GameDto Read(Game g) => new(g.Id, g.BggId, g.Name, g.ImageUrl, g.MinPlayers, g.MaxPlayers, g.BestPlayers, g.PlayingTimeMinutes,
            g.Weight, g.BggRating, null, g.Mechanisms, g.Description, g.Link, g.AddedBy, g.TutorialLink, g.GameTypes, g.AddOn);

        public Task MarkAddOnsAsync(IReadOnlyCollection<int> bggIds, CancellationToken ct)
        {
            All.Where(g => g.BggId is { } id && bggIds.Contains(id)).ToList().ForEach(g => g.MarkAddOn());
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<int>> GetNotLoadedAsync(int afterBggId, int take, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<int>>([.. All.Where(g => g.BggId > afterBggId && g.BggAnsweredAt is null).OrderBy(g => g.BggId).Take(take).Select(g => g.BggId!.Value)]);
        public Task<IReadOnlyList<Game>> GetByBggIdsAsync(IReadOnlyCollection<int> bggIds, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<Game>>(All.Where(g => g.BggId is { } id && bggIds.Contains(id)).ToList());
        public Task<IReadOnlyList<Game>> GetNotOnBggAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<Game>>(All.Where(g => g.BggId is null).ToList());
        public Task<IReadOnlyList<Game>> GetAllAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<Game>>(All.ToList());
        public Task<int> CountGamesAsync(CancellationToken ct) => Task.FromResult(All.Select(g => g.BggId).OfType<int>().Distinct().Count());
        public void Add(Game game) => All.Add(game);

        private readonly Lock _turns = new();
        private Task _turn = Task.CompletedTask;

        /// <summary>One turn after another, as the store gives them.</summary>
        public Task<T> InTurnAsync<T>(Func<Task<T>> change, CancellationToken ct)
        {
            lock (_turns)
            {
                var mine = After(_turn, change);
                _turn = mine;
                return mine;
            }

            static async Task<T> After(Task before, Func<Task<T>> change)
            {
                await before.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
                return await change();
            }
        }

        public Task SaveAsync(CancellationToken ct)
        {
            Saves++;
            return Task.CompletedTask;
        }
    }

    internal static GameReferenceData Data(int id, string name) => new(id, name, $"https://img/{id}.jpg", 2, 4, 3, 45, 2.1m, 7.5m);

    /// <summary>A club, a BGG that counts its calls, and the search between them.</summary>
    private sealed class World
    {
        public Games Club { get; } = new();
        public FakeGameReference Bgg { get; } = new();
        public Microsoft.Extensions.Time.Testing.FakeTimeProvider Clock { get; } = new(DateTimeOffset.UnixEpoch);
        public FindAGame Find { get; }

        public World(IRememberedBggSearches? remembered = null) => Find = new(Club, Bgg, remembered ?? new MemoryRememberedBggSearches(), Clock);

        public World OnBgg(params GameReferenceData[] games)
        {
            foreach (var g in games)
            {
                Bgg.Games[g.BggId] = g;
            }

            return this;
        }

        public World Saved(params GameReferenceData[] games)
        {
            foreach (var g in games)
            {
                var game = Game.FromReference(g, Clock.GetUtcNow());
                if (g.AddOn)
                {
                    game.MarkAddOn();
                }

                Club.All.Add(game);
            }

            return this;
        }

        public async Task<IReadOnlyList<GameSearchHit>> SearchAsync(string text, bool clubGamesOnly = false, bool otherBggGamesOnly = false) =>
            (await Find.SearchAsync(text, clubGamesOnly, otherBggGamesOnly, Ct)).Value!;
        public async Task<Refusal> RefusedAsync(string text, bool clubGamesOnly = false, bool otherBggGamesOnly = false) =>
            (await Find.SearchAsync(text, clubGamesOnly, otherBggGamesOnly, Ct)).Refusal!;
    }

    // Two adapters of the remembered searches: the same tests pass with either (FR-016).
    public static TheoryData<string> Remembering => ["memory", "fake"];

    private static World With(string remembering) => new(remembering == "fake" ? new FakeRememberedBggSearches() : new MemoryRememberedBggSearches());

    [Fact]
    public async Task The_clubs_games_answer_at_once_while_BGG_is_held_up_and_ask_it_nothing()
    {
        var w = new World().Saved(Data(1, "Azul"), Data(2, "Catan")).OnBgg(Data(3, "Azul: Summer Pavilion"));
        var gate = w.Bgg.Hold();
        var everything = w.Find.SearchAsync("azul", false, false, Ct);

        var club = await w.Find.SearchAsync("AZUL", true, false, Ct).WaitAsync(TimeSpan.FromSeconds(10), Ct);

        Assert.Equal(["Azul"], club.Value!.Select(h => h.Name));
        Assert.False(everything.IsCompleted);
        Assert.Empty(w.Bgg.ManyCalls);
        gate.SetResult();
        Assert.Equal(["Azul", "Azul: Summer Pavilion"], (await everything).Value!.Select(h => h.Name));
        Assert.Single(w.Bgg.SearchCalls);
    }

    [Fact]
    public async Task Expansions_and_promos_are_never_offered_as_games_saved_or_not()
    {
        var w = new World().Saved(Data(385318, "Cascadia: Landmarks")) // saved before games carried the mark
            .OnBgg(Data(295947, "Cascadia"), Data(343277, "Cascadia: Kickstarter Promo Cards") with { AddOn = true }); // only its details say so
        w.Bgg.SearchHits = [new(295947, "Cascadia", 2021), new(385318, "Cascadia: Landmarks", 2022, AddOn: true), new(343277, "Cascadia: Kickstarter Promo Cards", 2021)];

        Assert.Equal(["Cascadia"], (await w.SearchAsync("cascadia")).Select(h => h.Name));

        Assert.DoesNotContain(w.Club.All, g => g.BggId == 343277);
        Assert.True(w.Club.All.Single(g => g.BggId == 385318).AddOn);
        Assert.Equal(["Cascadia"], (await w.SearchAsync("cascadia", clubGamesOnly: true)).Select(h => h.Name));
    }

    [Fact]
    public async Task A_saved_expansion_is_left_out_even_where_BGG_does_not_call_it_one_and_its_place_is_not_filled()
    {
        var w = new World().Saved(Data(1, "Pandemic 01") with { AddOn = true });
        w.OnBgg([.. Enumerable.Range(1, 15).Select(i => Data(i, $"Pandemic {i:D2}"))]);

        var hits = await w.SearchAsync("pandemic");

        Assert.Equal(Enumerable.Range(2, 9), hits.Select(h => h.BggId!.Value));
        Assert.Equal(Enumerable.Range(2, 9), Assert.Single(w.Bgg.ManyCalls));
    }

    [Fact]
    public async Task Games_the_club_lacks_get_their_details_in_one_batched_call_and_are_saved()
    {
        var w = new World().Saved(Data(1, "Azul")).OnBgg(Data(1, "Azul"), Data(2, "Azul: Summer Pavilion"), Data(3, "Azul: Stained Glass"));

        var hits = await w.SearchAsync("azul");

        Assert.Equal([1, 2, 3], hits.Select(h => h.BggId));
        Assert.All(hits, h => Assert.NotNull(h.Game));
        Assert.Equal([[2, 3]], w.Bgg.ManyCalls.Select(c => c.ToArray()));
        Assert.Equal(3, w.Club.All.Count);
        Assert.Equal(1, w.Club.Saves);

        var view = GameSearchHitView.From(hits[1]);
        Assert.Equal(("https://img/2.jpg", 2, 4, 3, 45, 2.1m, 7.5m),
            (view.Game!.ImageUrl, view.Game.MinPlayers, view.Game.MaxPlayers, view.Game.BestPlayers, view.Game.PlayingTimeMinutes, view.Game.Weight, view.Game.BggRating));
    }

    [Fact]
    public async Task A_saved_game_BGG_matches_by_another_name_is_found_by_its_id_with_no_call_for_details()
    {
        var w = new World().Saved(Data(271512, "Primary Name"));
        w.Bgg.SearchHits = [new(271512, "5211: Azul", 2019)];

        var hit = Assert.Single(await w.SearchAsync("azul"));

        Assert.Equal(("Primary Name", 2019), (hit.Name, hit.Year));
        Assert.Empty(w.Bgg.ManyCalls);
    }

    [Fact]
    public async Task At_most_ten_hits_come_back()
    {
        var w = new World().OnBgg([.. Enumerable.Range(1, 15).Select(i => Data(i, $"Pandemic {i}"))]);

        var hits = await w.SearchAsync("pandemic");

        Assert.Equal(GameSearchHitView.MaxHits, hits.Count);
        Assert.Equal(GameSearchHitView.MaxHits, Assert.Single(w.Bgg.ManyCalls).Count);
    }

    [Fact]
    public async Task A_hit_BGG_matched_by_an_alternate_name_shows_the_games_own_name()
    {
        // BGG's search for "Azul" answers <name type="alternate" value="5211: Azul"/> for game 271512.
        var w = new World().OnBgg(Data(271512, "Primary Name"));
        w.Bgg.SearchHits = [new ReferenceSearchHit(271512, "5211: Azul", 2019)];

        var hit = Assert.Single(await w.SearchAsync("azul"));

        Assert.Equal("Primary Name", hit.Name);
        Assert.Equal("Primary Name", GameSearchHitView.From(hit).Game!.Name);
    }

    [Theory]
    [MemberData(nameof(Remembering))]
    public async Task When_BGG_gives_no_details_the_names_come_back_and_only_the_details_are_asked_for_next_time(string remembering)
    {
        var w = With(remembering).OnBgg(Data(9, "Wingspan"));
        w.Bgg.DetailsDown = true;

        var hit = Assert.Single(await w.SearchAsync("wing"));
        Assert.Equal(("Wingspan", null), (hit.Name, hit.Game));

        w.Bgg.DetailsDown = false;
        Assert.NotNull(Assert.Single(await w.SearchAsync("wing")).Game);
        Assert.Equal((1, 2), (w.Bgg.SearchCalls.Count, w.Bgg.ManyCalls.Count));
    }

    [Theory]
    [MemberData(nameof(Remembering))]
    public async Task The_same_search_again_in_any_letter_case_asks_BGG_nothing(string remembering)
    {
        var w = With(remembering).OnBgg(Data(1, "Azul"), Data(2, "Azul: Promo") with { AddOn = true });
        w.Bgg.SearchHits = [new(1, "Azul", 2017), new(2, "Azul: Promo", 2018), new(3, "Azul: unknown", null)];

        var first = await w.SearchAsync("azul");
        Assert.Equal([1, 3], first.Select(h => h.BggId!.Value));

        foreach (var again in new[] { "azul", " AZUL " })
        {
            Assert.Equal(first.Select(h => h.BggId), (await w.SearchAsync(again)).Select(h => h.BggId));
        }

        // Neither the promo its details showed nor the id BGG gave no details for is asked for again.
        Assert.Equal((1, 1), (w.Bgg.SearchCalls.Count, w.Bgg.ManyCalls.Count));
    }

    [Theory]
    [MemberData(nameof(Remembering))]
    public async Task A_remembered_search_shows_what_was_saved_or_marked_since(string remembering)
    {
        var w = With(remembering).OnBgg(Data(1, "Azul"), Data(2, "Azul: Duel"));
        await w.SearchAsync("azul");

        w.Club.All.Single(g => g.BggId == 2).MarkAddOn();
        w.Saved(Data(50, "Azul of the club"));

        Assert.Equal(["Azul", "Azul of the club"], (await w.SearchAsync("azul")).Select(h => h.Name));
        Assert.Single(w.Bgg.SearchCalls);
    }

    [Theory]
    [MemberData(nameof(Remembering))]
    public async Task A_search_BGG_did_not_answer_is_refused_reads_no_club_games_and_is_asked_again(string remembering)
    {
        var w = With(remembering).Saved(Data(1, "Azul")).OnBgg(Data(2, "Azul: Duel"));
        w.Bgg.Down = true;

        var refusal = await w.RefusedAsync("azul");

        Assert.Equal(("bgg-unavailable", "BoardGameGeek isn't answering right now. Try again in a minute. The club's own games can still be searched."),
            (refusal.Code, refusal.Message));
        Assert.Equal(0, w.Club.SearchReads);
        Assert.Equal(["Azul"], (await w.SearchAsync("azul", clubGamesOnly: true)).Select(h => h.Name));

        w.Bgg.Down = false;
        Assert.Equal(["Azul", "Azul: Duel"], (await w.SearchAsync("azul")).Select(h => h.Name));
    }

    [Fact]
    public async Task Someone_leaving_is_not_BGG_failing()
    {
        var w = new World();
        w.Bgg.Hold();
        using var leaving = new CancellationTokenSource();
        var search = w.Find.SearchAsync("azul", false, false, leaving.Token);

        await leaving.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => search);
    }

    [Fact]
    public async Task Two_searches_at_once_ask_BGG_once_and_save_each_game_once_and_one_leaving_does_not_stop_the_other()
    {
        var w = new World().OnBgg(Data(1, "Azul"), Data(2, "Azul: Duel"));
        var gate = w.Bgg.Hold();
        using var leaving = new CancellationTokenSource();
        var left = w.Find.SearchAsync("azul", false, false, leaving.Token);
        var stayed = w.Find.SearchAsync("Azul", false, false, Ct);
        var other = w.Find.SearchAsync("azul", false, false, Ct);

        await leaving.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => left);
        gate.SetResult();

        Assert.Equal([1, 2], (await stayed).Value!.Select(h => h.BggId));
        Assert.Equal([1, 2], (await other).Value!.Select(h => h.BggId));
        Assert.Single(w.Bgg.SearchCalls);
        Assert.Equal([1, 2], w.Club.All.Select(g => g.BggId!.Value));
    }

    [Fact]
    public async Task A_game_loaded_once_is_never_asked_for_again_however_old()
    {
        var w = new World().OnBgg(Data(1, "Azul"));
        await w.SearchAsync("azul");
        w.Clock.Advance(TimeSpan.FromDays(366));

        // Another search for it, so the remembered one plays no part.
        Assert.NotNull(Assert.Single(await w.SearchAsync("azu")).Game);
        Assert.True((await w.Find.GetOrFetchAsync(1, Ct)).IsSuccess);
        Assert.Equal((1, 0), (w.Bgg.ManyCalls.Count, w.Bgg.GetCalls.Count));
    }

    [Theory]
    [InlineData("https://boardgamegeek.com/boardgame/7/azul")]
    [InlineData("BoardGameGeek.com/boardgameexpansion/7")]
    [InlineData("https://boardgamegeek.com/boardgameaccessory/7/azul-tiles")]
    public async Task A_link_to_an_expansion_or_accessory_is_refused_and_nothing_is_saved(string link)
    {
        const string Words = "That link is for an expansion or accessory, so it can't be offered as a game. Offer the main game, then add the expansion to it.";
        var w = new World().OnBgg(Data(7, "Azul: Tiles") with { AddOn = true });

        var refusal = await w.RefusedAsync(link);
        Assert.Equal(("game-not-found", Words), (refusal.Code, refusal.Message));
        Assert.Equal((1, 0), (w.Bgg.Calls, w.Club.All.Count));
        Assert.Empty(await w.SearchAsync(link, clubGamesOnly: true));

        // Saved with its mark: refused with no call, whichever answer is asked for.
        w.Saved(Data(7, "Azul: Tiles") with { AddOn = true });
        Assert.Equal(Words, (await w.RefusedAsync(link)).Message);
        Assert.Equal(Words, (await w.RefusedAsync(link, clubGamesOnly: true)).Message);
        Assert.Equal(1, w.Bgg.Calls);
    }

    [Fact]
    public async Task A_link_to_a_saved_game_asks_BGG_nothing_and_one_to_a_new_game_saves_it()
    {
        const string Azul = "https://boardgamegeek.com/boardgame/1/azul", Catan = "https://boardgamegeek.com/boardgame/13/catan";
        var w = new World().Saved(Data(1, "Azul")).OnBgg(Data(13, "Catan"));

        Assert.Equal("Azul", Assert.Single(await w.SearchAsync(Azul)).Name);
        Assert.Equal("Azul", Assert.Single(await w.SearchAsync(Azul, clubGamesOnly: true)).Name);
        Assert.Empty(await w.SearchAsync(Catan, clubGamesOnly: true));
        Assert.Equal(0, w.Bgg.Calls);

        Assert.Equal("Catan", Assert.Single(await w.SearchAsync(Catan)).Name);
        Assert.NotNull(w.Club.All.Single(g => g.BggId == 13).BggAnsweredAt);
        Assert.Equal("game-not-found", (await w.RefusedAsync("boardgamegeek.com/boardgame/404")).Code);
        w.Bgg.Down = true;
        Assert.Equal("bgg-unavailable", (await w.RefusedAsync("boardgamegeek.com/boardgame/405")).Code);
    }

    [Fact]
    public async Task BGGs_other_games_alone_are_those_that_follow_the_clubs_in_the_whole_answer()
    {
        // Eight of the club's, one not on BGG: two places are left for BGG's others.
        var w = new World().Saved([.. Enumerable.Range(1, 7).Select(i => Data(i, $"Pandemic {i:D2}"))])
            .OnBgg([.. Enumerable.Range(1, 15).Select(i => Data(i, $"Pandemic {i:D2}"))]);
        Assert.True((await w.Find.AddNotOnBggAsync(new OwnGameInput("Pandemic at home", 2, 5, 45), PersonId.New(), Ct)).IsSuccess);

        var others = await w.SearchAsync("pandemic", otherBggGamesOnly: true);

        Assert.Equal([8, 9], others.Select(h => h.BggId!.Value));
        Assert.All(others, h => Assert.NotNull(h.Game));
        Assert.Equal([8, 9], Assert.Single(w.Bgg.ManyCalls));
    }

    [Fact]
    public async Task BGGs_other_games_and_the_clubs_make_the_whole_answer()
    {
        static World Club()
        {
            var club = new World().Saved(Data(1, "Azul"), Data(2, "Primary Name")).OnBgg(Data(1, "Azul"), Data(3, "Azul: Duel"));
            club.Bgg.SearchHits = [new(1, "Azul", 2017), new(2, "5211: Azul", 2019), new(3, "Azul: Duel", 2023)];
            return club;
        }

        // Each in a club of its own: a search saves what it finds, which is then one of the club's.
        var w = Club();

        var club = await w.SearchAsync("azul", clubGamesOnly: true);
        var others = await w.SearchAsync("azul", otherBggGamesOnly: true);

        Assert.Equal([2, 3], others.Select(h => h.BggId!.Value));
        Assert.Equal((await Club().SearchAsync("azul")).Select(h => h.Name), club.Concat(others).Select(h => h.Name));
    }

    [Fact]
    public async Task A_game_someone_else_saves_while_BGGs_other_games_are_waited_for_is_still_one_of_them()
    {
        var w = new World().Saved(Data(1, "Azul")).OnBgg(Data(1, "Azul"), Data(2, "Azul: Duel"));
        var bgg = w.Bgg.Hold();
        var others = w.Find.SearchAsync("azul", false, true, Ct);

        w.Saved(Data(2, "Azul: Duel"));
        bgg.SetResult();

        Assert.Equal("Azul: Duel", Assert.Single((await others).Value!).Name);
        Assert.Empty(w.Bgg.ManyCalls);
    }

    [Fact]
    public async Task A_link_gives_BGGs_other_games_only_when_the_club_does_not_know_the_game()
    {
        const string Azul = "https://boardgamegeek.com/boardgame/1/azul", Catan = "https://boardgamegeek.com/boardgame/13/catan";
        var w = new World().Saved(Data(1, "Azul")).OnBgg(Data(13, "Catan"));

        Assert.Empty(await w.SearchAsync(Azul, otherBggGamesOnly: true));
        Assert.Equal(0, w.Bgg.Calls);
        Assert.Equal("Catan", Assert.Single(await w.SearchAsync(Catan, otherBggGamesOnly: true)).Name);
    }

    [Theory]
    [InlineData("azul")]
    [InlineData("a")]
    [InlineData("https://boardgamegeek.com/boardgame/1/azul")]
    public async Task Asking_for_the_clubs_games_alone_and_BGGs_others_alone_is_refused_before_anything_is_read(string text)
    {
        var w = new World().Saved(Data(1, "Azul"));

        Assert.Equal("invalid-filter", (await w.RefusedAsync(text, clubGamesOnly: true, otherBggGamesOnly: true)).Code);

        Assert.Equal((0, 0), (w.Club.SearchReads, w.Bgg.Calls));
    }

    [Theory]
    [InlineData("https://boardgamegeek.com/boardgame/7/azul", 7)]
    [InlineData("see BoardGameGeek.com/boardgameexpansion/8 please", 8)]
    [InlineData("https://boardgamegeek.com/boardgameaccessory/9", 9)]
    [InlineData("https://boardgamegeek.com/boardgamedesigner/7/someone", null)]
    [InlineData("https://boardgamegeek.com/thread/7", null)]
    [InlineData("https://boardgamegeek.com/boardgame/99999999999", null)]
    [InlineData("Azul", null)]
    [InlineData(null, null)]
    public void Only_a_link_to_a_game_expansion_or_accessory_holds_a_BGG_id(string? text, int? bggId) => Assert.Equal(bggId, BggLink.FindBggId(text));

    [Fact]
    public async Task An_expansion_chosen_by_its_id_is_saved_with_its_mark()
    {
        var w = new World().OnBgg(Data(7, "Azul: Tiles") with { AddOn = true });

        Assert.True((await w.Find.GetOrFetchAsync(7, Ct)).Value!.AddOn);
        Assert.True(Assert.Single(w.Club.All).AddOn);
    }

    [Theory]
    [InlineData(0, null)]
    [InlineData(1, null)] // saved as 1 either way, and 1 raises no maximum
    [InlineData(6, 6)]
    public async Task An_expansion_the_club_has_saved_is_answered_without_BGG(int most, int? answered)
    {
        var w = new World().Saved(Data(7, "Azul: Tiles") with { AddOn = true, MinPlayers = 0, MaxPlayers = most }).OnBgg(Data(8, "Azul: Joker") with { MaxPlayers = 0 });

        var saved = (await w.Find.GetExpansionAsync(7, Ct)).Value!;
        Assert.Equal(("Azul: Tiles", answered), (saved.Name, saved.MaxPlayers));
        Assert.Equal(0, w.Bgg.Calls);

        Assert.Null((await w.Find.GetExpansionAsync(8, Ct)).Value!.MaxPlayers);
        Assert.Equal([8], w.Bgg.GetCalls);
    }

    [Fact]
    public async Task A_game_not_on_BGG_is_saved_with_no_BGG_id_found_by_name_and_changed_only_by_its_host()
    {
        var w = new World();
        var host = PersonId.New();

        var added = await w.Find.AddNotOnBggAsync(new OwnGameInput("Homebrew Quest", 2, 5, 45), host, Ct);
        Assert.True(added.IsSuccess);
        Assert.Null(added.Value!.BggId);
        Assert.Equal(0m, added.Value.Weight); // no weight: rules that use weight don't apply
        Assert.Null(w.Club.All[0].BggAnsweredAt);

        Assert.Contains(await w.SearchAsync("Homebrew"), h => h.BggId is null && h.Game!.Id == added.Value.Id);

        Assert.False((await w.Find.EditNotOnBggAsync(added.Value.Id, new OwnGameInput("Hijack", 1, 2, 10), PersonId.New(), Ct)).IsSuccess);
        var changed = await w.Find.EditNotOnBggAsync(added.Value.Id, new OwnGameInput("Homebrew Quest", 2, 6, 45, 2.5m), host, Ct);
        Assert.Equal(6, changed.Value!.MaxPlayers);
        Assert.Equal(2.5m, changed.Value.Weight);
        Assert.False((await w.Find.AddNotOnBggAsync(new OwnGameInput(" ", 2, 5, 45), host, Ct)).IsSuccess);
    }

    [Fact]
    public async Task A_tutorial_link_is_kept_on_the_game_and_an_empty_one_clears_it()
    {
        var w = new World().Saved(Data(1, "Azul"));
        var id = w.Club.All[0].Id;
        Assert.Null(w.Club.All[0].TutorialLink);

        Assert.Equal("https://example.test/azul", (await w.Find.SetTutorialLinkAsync(id, "https://example.test/azul", Ct)).Value!.TutorialLink);
        Assert.Null((await w.Find.SetTutorialLinkAsync(id, "", Ct)).Value!.TutorialLink);
    }
}
