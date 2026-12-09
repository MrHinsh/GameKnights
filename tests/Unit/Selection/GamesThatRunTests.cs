using GameKnights.Selection.Contracts;
using GameKnights.Selection.Domain.VoteScoring;
using GameKnights.SharedKernel;

namespace GameKnights.Tests.Unit.Selection;

/// <summary>FR-021: one game per host, the preferred one wins, only games that can reach their minimum.</summary>
public class GamesThatRunTests
{
    private static readonly GameId A = Id(1), B = Id(2), C = Id(3);
    private static readonly PersonId Host1 = new(Guid.Parse("10000000-0000-0000-0000-000000000001"));
    private static readonly PersonId Host2 = new(Guid.Parse("10000000-0000-0000-0000-000000000002"));
    private static readonly PersonId Host3 = new(Guid.Parse("10000000-0000-0000-0000-000000000003"));

    private static GameId Id(int n) => new(Guid.Parse($"00000000-0000-0000-0000-{n:D12}"));

    /// <summary>A Borda sheet, best first: (game, score, supporters).</summary>
    private static ScoreSheet Borda(params (GameId Game, decimal Score, int Supporters)[] games) =>
        new("Borda", games.Select(g => new GameScore(g.Game, g.Score, g.Supporters, false, null)).ToList());

    private static HostOffer Offer(PersonId host, GameId game, int min = 2, int max = 4, bool preferred = false) =>
        new(host, game, min, max, preferred);

    [Fact]
    public void A_host_runs_only_their_preferred_game_when_both_qualify()
    {
        var running = GamesThatRunRule.Choose(
            Borda((A, 10, 5), (B, 8, 5)),
            [Offer(Host1, A), Offer(Host1, B, preferred: true)],
            tables: 4);

        Assert.Equal([B], running.Select(r => r.GameId));
    }

    [Fact]
    public void With_no_preference_the_higher_scoring_game_runs()
    {
        var running = GamesThatRunRule.Choose(Borda((A, 10, 5), (B, 8, 5)), [Offer(Host1, B), Offer(Host1, A)], tables: 4);

        Assert.Equal([A], running.Select(r => r.GameId));
    }

    [Fact]
    public void A_game_that_cannot_reach_its_minimum_does_not_run()
    {
        // C needs 4 players: its host plus 2 supporters is only 3.
        var running = GamesThatRunRule.Choose(Borda((A, 10, 3), (C, 9, 2)), [Offer(Host1, A), Offer(Host2, C, min: 4)], tables: 4);

        Assert.Equal([A], running.Select(r => r.GameId));
    }

    [Fact]
    public void When_the_preferred_game_cannot_run_the_hosts_other_game_runs()
    {
        var running = GamesThatRunRule.Choose(Borda((A, 10, 5), (B, 1, 0)), [Offer(Host1, A), Offer(Host1, B, preferred: true)], tables: 4);

        Assert.Equal([A], running.Select(r => r.GameId));
    }

    [Fact]
    public void A_game_nobody_voted_for_does_not_run() =>
        Assert.Empty(GamesThatRunRule.Choose(Borda((A, 0, 0)), [Offer(Host1, A, min: 1)], tables: 4));

    [Fact]
    public void No_more_games_than_tables_best_scored_first()
    {
        var running = GamesThatRunRule.Choose(
            Borda((A, 10, 5), (B, 8, 5), (C, 6, 5)),
            [Offer(Host3, C), Offer(Host2, B), Offer(Host1, A)],
            tables: 2);

        Assert.Equal([A, B], running.Select(r => r.GameId));
    }

    [Fact]
    public void Two_hosts_of_the_same_game_both_run_when_support_covers_both_tables()
    {
        // Each table needs 1 supporter besides its host: 2 supporters cover both.
        var running = GamesThatRunRule.Choose(Borda((A, 10, 2)), [Offer(Host1, A), Offer(Host2, A)], tables: 4);

        Assert.Equal([Host1, Host2], running.Select(r => r.Host).OrderBy(p => p.Value));
    }

    [Fact]
    public void Two_hosts_of_the_same_game_without_support_for_both_the_other_runs_their_next_game()
    {
        // A's 3 supporters cover one 4-player table, not two. Host2 runs B instead.
        var running = GamesThatRunRule.Choose(
            Borda((A, 10, 3), (B, 5, 3)),
            [Offer(Host1, A, min: 4, preferred: true), Offer(Host2, A, min: 4, preferred: true), Offer(Host2, B)],
            tables: 4);

        Assert.Contains(running, r => r.GameId == A && r.Host == Host1);
        Assert.Contains(running, r => r.GameId == B && r.Host == Host2);
        Assert.Equal(2, running.Count);
    }

    [Fact]
    public void Under_STV_only_elected_games_run()
    {
        var sheet = new ScoreSheet("STV", [new GameScore(A, 3, 3, true, 1), new GameScore(B, 2, 3, false, null)], ElectedOnly: true);

        var running = GamesThatRunRule.Choose(sheet, [Offer(Host1, A), Offer(Host2, B)], tables: 4);

        Assert.Equal([A], running.Select(r => r.GameId));
    }

    [Fact]
    public void A_running_game_carries_its_host_and_limits()
    {
        var running = Assert.Single(GamesThatRunRule.Choose(Borda((A, 10, 5)), [Offer(Host1, A, min: 3, max: 5)], tables: 4));

        Assert.Equal(new RunningGame(A, Host1, 3, 5), running);
    }
}
