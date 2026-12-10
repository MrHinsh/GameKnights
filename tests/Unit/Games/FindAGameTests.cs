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

    private sealed class Games : IGameRepository
    {
        public List<Game> All { get; } = [];
        public ListOutbox Events { get; } = new();
        public IOutbox Outbox => Events;
        public int Saves { get; private set; }

        public Task<Game?> GetAsync(GameId id, CancellationToken ct) => Task.FromResult(All.FirstOrDefault(g => g.Id == id));
        public Task<Game?> FindByBggIdAsync(int bggId, CancellationToken ct) => Task.FromResult(All.FirstOrDefault(g => g.BggId == bggId));
        public Task<IReadOnlyList<Game>> GetManyAsync(IReadOnlyCollection<GameId> ids, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<Game>>(All.Where(g => ids.Contains(g.Id)).ToList());
        public Task<IReadOnlyList<Game>> SearchByNameAsync(string text, int take, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<Game>>(All.Where(g => g.Name.Contains(text, StringComparison.OrdinalIgnoreCase)).Take(take).ToList());
        public Task<IReadOnlyList<Game>> GetStaleAsync(DateTimeOffset now, int take, CancellationToken ct) => Task.FromResult<IReadOnlyList<Game>>([]);
        public void Add(Game game) => All.Add(game);
        public Task SaveAsync(CancellationToken ct)
        {
            Saves++;
            return Task.CompletedTask;
        }
    }

    private static GameReferenceData Data(int id, string name) => new(id, name, $"https://img/{id}.jpg", 2, 4, 3, 45, 2.1m, 7.5m);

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
}
