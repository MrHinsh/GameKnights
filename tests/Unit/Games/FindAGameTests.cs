using GameKnights.Library.Application;
using GameKnights.Library.Contracts;
using GameKnights.Library.Domain;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;
using GameKnights.Tests.Fakes;

namespace GameKnights.Tests.Unit.Games;

/// <summary>"Find a game" shows each hit as a game card: details come from one batched BGG call and the cache.</summary>
public class FindAGameTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    internal sealed class Games : IGameRepository
    {
        public List<Game> All { get; } = [];
        public ListOutbox Events { get; } = new();
        public IOutbox Outbox => Events;
        public int Saves { get; private set; }

        public Task<Game?> GetAsync(GameId id, CancellationToken ct) => Task.FromResult(All.FirstOrDefault(g => g.Id == id));
        public Task<Game?> FindByBggIdAsync(int bggId, CancellationToken ct) => Task.FromResult(All.FirstOrDefault(g => g.BggId == bggId));
        public Task<IReadOnlyList<Game>> GetManyAsync(IReadOnlyCollection<GameId> ids, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<Game>>(All.Where(g => ids.Contains(g.Id)).ToList());
        public Task<IReadOnlyDictionary<GameId, decimal>> GetWeightsAsync(IReadOnlyCollection<GameId> ids, CancellationToken ct) =>
            Task.FromResult<IReadOnlyDictionary<GameId, decimal>>(All.Where(g => ids.Contains(g.Id)).ToDictionary(g => g.Id, g => g.Weight));
        public Task<IReadOnlyDictionary<GameId, string>> GetNamesAsync(IReadOnlyCollection<GameId> ids, CancellationToken ct) =>
            Task.FromResult<IReadOnlyDictionary<GameId, string>>(All.Where(g => ids.Contains(g.Id)).ToDictionary(g => g.Id, g => g.Name));
        public Task<IReadOnlyList<Game>> SearchByNameAsync(string text, int take, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<Game>>(All.Where(g => g.Name.Contains(text, StringComparison.OrdinalIgnoreCase)).Take(take).ToList());
        public Task<IReadOnlyList<Game>> GetStaleAsync(DateTimeOffset now, int take, CancellationToken ct) => Task.FromResult<IReadOnlyList<Game>>([]);
        public Task<IReadOnlyList<Game>> GetByBggIdsAsync(IReadOnlyCollection<int> bggIds, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<Game>>(All.Where(g => g.BggId is { } id && bggIds.Contains(id)).ToList());
        public Task<IReadOnlyList<Game>> GetNotOnBggAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<Game>>(All.Where(g => g.BggId is null).ToList());
        public Task<IReadOnlyList<Game>> GetAllAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<Game>>(All.ToList());
        public Task<int> CountGamesAsync(CancellationToken ct) => Task.FromResult(All.Select(g => g.BggId).OfType<int>().Distinct().Count());
        public void Add(Game game) => All.Add(game);
        public Task SaveAsync(CancellationToken ct)
        {
            Saves++;
            return Task.CompletedTask;
        }
    }

    private static GameReferenceData Data(int id, string name) => new(id, name, $"https://img/{id}.jpg", 2, 4, 3, 45, 2.1m, 7.5m);

    [Fact]
    public async Task Expansions_and_promos_are_never_offered_as_games_cached_or_not()
    {
        var games = new Games();
        games.Add(Game.FromReference(Data(385318, "Cascadia: Landmarks"), DateTimeOffset.UnixEpoch)); // cached before the fix
        var bgg = new FakeGameReference
        {
            SearchHits = [new(295947, "Cascadia", 2021), new(385318, "Cascadia: Landmarks", 2022, AddOn: true), new(343277, "Cascadia: Kickstarter Promo Cards", 2021)],
        };
        bgg.Games[295947] = Data(295947, "Cascadia");
        bgg.Games[343277] = Data(343277, "Cascadia: Kickstarter Promo Cards") with { AddOn = true }; // only its details say so

        var hits = (await new FindAGame(games, bgg, TimeProvider.System).SearchAsync("cascadia", Ct)).Value!;

        Assert.Equal(["Cascadia"], hits.Select(h => h.Name));
        Assert.DoesNotContain(games.All, g => g.BggId == 343277);
    }

    [Fact]
    public async Task Uncached_hits_get_their_details_in_one_batched_call_and_are_cached()
    {
        var games = new Games();
        games.Add(Game.FromReference(Data(1, "Azul"), DateTimeOffset.UnixEpoch));
        var bgg = new FakeGameReference();
        foreach (var d in new[] { Data(1, "Azul"), Data(2, "Azul: Summer Pavilion"), Data(3, "Azul: Stained Glass") })
        {
            bgg.Games[d.BggId] = d;
        }

        var hits = (await new FindAGame(games, bgg, TimeProvider.System).SearchAsync("azul", Ct)).Value!;

        Assert.Equal([1, 2, 3], hits.Select(h => h.BggId));
        Assert.All(hits, h => Assert.NotNull(h.Game));
        Assert.Equal([[2, 3]], bgg.ManyCalls.Select(c => c.ToArray()));
        Assert.Equal(3, games.All.Count);
        Assert.Equal(1, games.Saves);

        var view = GameSearchHitView.From(hits[1]);
        Assert.Equal(("https://img/2.jpg", 2, 4, 3, 45, 2.1m, 7.5m),
            (view.Game!.ImageUrl, view.Game.MinPlayers, view.Game.MaxPlayers, view.Game.BestPlayers, view.Game.PlayingTimeMinutes, view.Game.Weight, view.Game.BggRating));
    }

    [Fact]
    public async Task At_most_ten_hits_come_back()
    {
        var bgg = new FakeGameReference();
        for (var i = 1; i <= 15; i++)
        {
            bgg.Games[i] = Data(i, $"Pandemic {i}");
        }

        var hits = (await new FindAGame(new Games(), bgg, TimeProvider.System).SearchAsync("pandemic", Ct)).Value!;

        Assert.Equal(GameSearchHitView.MaxHits, hits.Count);
        Assert.Equal(GameSearchHitView.MaxHits, Assert.Single(bgg.ManyCalls).Count);
    }

    [Fact]
    public async Task A_hit_BGG_matched_by_an_alternate_name_shows_the_games_own_name()
    {
        // BGG's search for "Azul" answers <name type="alternate" value="5211: Azul"/> for game 271512.
        var bgg = new FakeGameReference { SearchHits = [new ReferenceSearchHit(271512, "5211: Azul", 2019)] };
        bgg.Games[271512] = Data(271512, "Primary Name");

        var hit = Assert.Single((await new FindAGame(new Games(), bgg, TimeProvider.System).SearchAsync("azul", Ct)).Value!);

        Assert.Equal("Primary Name", hit.Name);
        Assert.Equal("Primary Name", GameSearchHitView.From(hit).Game!.Name);
    }

    [Fact]
    public async Task When_BGG_cannot_give_details_the_hits_still_come_back_by_name()
    {
        var bgg = new FakeGameReference { SearchHits = [new ReferenceSearchHit(9, "Wingspan", 2019)] };

        var hit = Assert.Single((await new FindAGame(new Games(), bgg, TimeProvider.System).SearchAsync("wing", Ct)).Value!);

        Assert.Equal("Wingspan", hit.Name);
        Assert.Null(hit.Game);
    }

    [Fact]
    public async Task A_game_not_on_BGG_is_saved_with_no_BGG_id_found_by_name_and_changed_only_by_its_host()
    {
        var games = new Games();
        var find = new FindAGame(games, new FakeGameReference(), TimeProvider.System);
        var host = PersonId.New();

        var added = await find.AddNotOnBggAsync(new OwnGameInput("Homebrew Quest", 2, 5, 45), host, Ct);
        Assert.True(added.IsSuccess);
        Assert.Null(added.Value!.BggId);
        Assert.Equal(0m, added.Value.Weight); // no weight: rules that use weight don't apply
        Assert.False(games.All[0].IsStale(DateTimeOffset.MaxValue)); // the BGG refresh skips it

        var hits = await find.SearchAsync("Homebrew", Ct);
        Assert.Contains(hits.Value!, h => h.BggId is null && h.CachedId == added.Value.Id);

        Assert.False((await find.EditNotOnBggAsync(added.Value.Id, new OwnGameInput("Hijack", 1, 2, 10), PersonId.New(), Ct)).IsSuccess);
        var changed = await find.EditNotOnBggAsync(added.Value.Id, new OwnGameInput("Homebrew Quest", 2, 6, 45, 2.5m), host, Ct);
        Assert.Equal(6, changed.Value!.MaxPlayers);
        Assert.Equal(2.5m, changed.Value.Weight);
        Assert.False((await find.AddNotOnBggAsync(new OwnGameInput(" ", 2, 5, 45), host, Ct)).IsSuccess);
    }

    [Fact]
    public async Task A_tutorial_link_is_kept_on_the_game_and_an_empty_one_clears_it()
    {
        var games = new Games();
        games.Add(Game.FromReference(Data(1, "Azul"), DateTimeOffset.UnixEpoch));
        var find = new FindAGame(games, new FakeGameReference(), TimeProvider.System);
        var id = games.All[0].Id;
        Assert.Null(games.All[0].TutorialLink);

        Assert.Equal("https://example.test/azul", (await find.SetTutorialLinkAsync(id, "https://example.test/azul", Ct)).Value!.TutorialLink);
        Assert.Null((await find.SetTutorialLinkAsync(id, "", Ct)).Value!.TutorialLink);
    }}
