using GameKnights.Library.Application;
using GameKnights.Library.Contracts;
using GameKnights.Library.Domain;
using GameKnights.SharedKernel;
using GameKnights.Tests.Fakes;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace GameKnights.Tests.Unit.Games;

/// <summary>The minute worker loads each game BGG has not answered for once, a call at a time, and never again.</summary>
public class LoadImportedGamesTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed class Lease(bool free) : ILease
    {
        public string? Name { get; private set; }

        public Task<bool> TryAcquireAsync(string name, TimeSpan duration, CancellationToken ct)
        {
            Name = name;
            return Task.FromResult(free);
        }
    }

    private readonly FindAGameTests.Games _club = new();
    private readonly FakeGameReference _bgg = new();
    private readonly FakeGameLoadingProgress _progress = new();
    private readonly FakeTimeProvider _clock = new(DateTimeOffset.UnixEpoch);

    /// <summary>One run of the minute worker, which has its own scope each time; only the progress is kept.</summary>
    private Task<int> RunAsync(ILease? lease = null) =>
        new LoadImportedGames(_club, _bgg, lease ?? new Lease(true), _progress, _clock, NullLogger<LoadImportedGames>.Instance).LoadNextAsync(Ct);

    private Game Imported(int bggId, bool onBgg = true)
    {
        // As a club file gives it: no types, mechanisms, description or expansions.
        var game = Game.FromReference(FindAGameTests.Data(bggId, $"Imported {bggId}"), _clock.GetUtcNow());
        _club.Add(game);
        if (onBgg)
        {
            _bgg.Games[bggId] = FindAGameTests.Data(bggId, $"On BGG {bggId}") with { Mechanisms = ["Drafting"], Description = "From BGG.", Expansions = [new(900, "More")] };
        }

        return game;
    }

    [Fact]
    public async Task An_imported_game_is_loaded_once_and_stays_the_same_game()
    {
        var game = Imported(5);
        var id = game.Id;
        game.SetTutorialLink("https://example.test/how");
        var lease = new Lease(true);

        Assert.Equal(1, await RunAsync(lease));

        Assert.Equal("bgg-refresh", lease.Name);
        Assert.Same(game, Assert.Single(_club.All));
        Assert.Equal((id, "On BGG 5", "https://example.test/how", "From BGG."), (game.Id, game.Name, game.TutorialLink, game.Description));
        Assert.Equal(["Drafting"], game.Mechanisms);
        Assert.Single(game.Expansions);
        Assert.Contains(_club.Events.Events, e => e is GameUpdated u && u.GameId == id);

        _clock.Advance(TimeSpan.FromDays(366));
        Assert.Equal(0, await RunAsync());
        Assert.Equal(1, _bgg.Calls);
    }

    [Fact]
    public async Task At_most_twenty_games_go_in_one_call_a_run_and_a_saved_expansion_is_marked()
    {
        for (var i = 1; i <= 25; i++)
        {
            Imported(i);
        }

        _bgg.Games[3] = _bgg.Games[3] with { AddOn = true };

        Assert.Equal(20, await RunAsync());
        Assert.Equal(Enumerable.Range(1, 20), Assert.Single(_bgg.ManyCalls));
        Assert.Equal([3], _club.All.Where(g => g.AddOn).Select(g => g.BggId!.Value));
        Assert.Equal(5, await RunAsync());
        Assert.Equal(0, await RunAsync());
        Assert.Equal(2, _bgg.Calls);
    }

    [Fact]
    public async Task An_id_BGG_does_not_know_keeps_its_imported_details_and_is_not_asked_for_again()
    {
        var game = Imported(5, onBgg: false);

        await RunAsync();
        await RunAsync();

        Assert.Equal("Imported 5", game.Name);
        Assert.NotNull(game.BggAnsweredAt);
        Assert.Equal(1, _bgg.Calls);
    }

    [Fact]
    public async Task A_batch_BGG_does_not_answer_for_is_tried_again_after_the_games_behind_it()
    {
        for (var i = 1; i <= 25; i++)
        {
            Imported(i);
        }

        _bgg.Down = true;
        Assert.Equal(0, await RunAsync());
        Assert.All(_club.All, g => Assert.Null(g.BggAnsweredAt));

        _bgg.Down = false;
        await RunAsync();
        Assert.Equal(Enumerable.Range(21, 5), _bgg.ManyCalls[^1]);
        await RunAsync();
        Assert.Equal(Enumerable.Range(1, 20), _bgg.ManyCalls[^1]);
        Assert.All(_club.All, g => Assert.NotNull(g.BggAnsweredAt));
    }

    [Fact]
    public async Task Nothing_is_asked_while_another_run_holds_the_lease_or_for_a_game_not_on_BGG()
    {
        Imported(5);
        Assert.Equal(0, await RunAsync(new Lease(false)));

        _club.All.Clear();
        _club.Add(Game.NotOnBgg(new OwnGameInput("Homebrew", 2, 4, 30), PersonId.New(), _clock.GetUtcNow()));
        Assert.Equal(0, await RunAsync());
        Assert.Equal(0, _bgg.Calls);
    }
}