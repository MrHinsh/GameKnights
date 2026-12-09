using GameKnights.Selection.Contracts;
using GameKnights.Selection.VoteScoring.Stv;
using GameKnights.SharedKernel;

namespace GameKnights.Tests.Unit.Selection;

/// <summary>Research R4: quota is each game's own minimum players; Gregory surplus; elimination ties.</summary>
public class StvTests
{
    private static readonly GameId A = Id(1), B = Id(2), C = Id(3);

    private static GameId Id(int n) => new(Guid.Parse($"00000000-0000-0000-0000-{n:D12}"));

    private static ScoringBallot Ballot(params GameId[] ranks) => new(PersonId.New(), ranks, []);

    private static ScoringBallot[] Times(int n, params GameId[] ranks) => Enumerable.Range(0, n).Select(_ => Ballot(ranks)).ToArray();

    private static GameScore For(ScoreSheet sheet, GameId game) => sheet.Games.Single(g => g.GameId == game);

    [Fact]
    public void A_game_reaching_its_own_minimum_runs_in_the_first_round()
    {
        var sheet = new StvScoring().Score([new(A, 3), new(B, 3)], [.. Times(3, A), Ballot(B)]);

        Assert.Equal("STV", sheet.Method);
        Assert.True(For(sheet, A).Elected);
        Assert.Equal(1, For(sheet, A).ElectedInRound);
        Assert.False(For(sheet, B).Elected);
    }

    [Fact]
    public void The_surplus_transfers_by_fractional_weights()
    {
        // A needs 2 of its 3 votes; the spare third of each of those three ballots moves to B,
        // which with its own first choice reaches exactly 2.
        var sheet = new StvScoring().Score([new(A, 2), new(B, 2), new(C, 3)], [.. Times(3, A, B), Ballot(B), Ballot(C)]);

        Assert.Equal(1, For(sheet, A).ElectedInRound);
        Assert.Equal(2, For(sheet, B).ElectedInRound);
        Assert.False(For(sheet, C).Elected);
        Assert.Equal([A, B, C], sheet.Games.Select(g => g.GameId));
    }

    [Fact]
    public void When_no_game_reaches_its_quota_the_weakest_is_dropped_and_its_ballots_transfer()
    {
        // Round 1: A 2, C 1, B 0 → drop B. Round 2: A 2, C 1 → drop C, its ballot moves to A.
        var sheet = new StvScoring().Score([new(A, 3), new(B, 3), new(C, 3)], [.. Times(2, A), Ballot(C, A)]);

        Assert.True(For(sheet, A).Elected);
        Assert.Equal(3, For(sheet, A).ElectedInRound);
        Assert.False(For(sheet, B).Elected);
        Assert.False(For(sheet, C).Elected);
    }

    [Fact]
    public void Equal_tallies_drop_the_game_with_the_lower_Borda_score()
    {
        // All tally 1. Borda: A 5, B 5, C 3 → C is dropped and its ballot moves to A.
        var sheet = new StvScoring().Score([new(A, 2), new(B, 2), new(C, 2)], [Ballot(A, B), Ballot(B), Ballot(C, A)]);

        Assert.True(For(sheet, A).Elected);
        Assert.Equal(2, For(sheet, A).ElectedInRound);
    }

    [Fact]
    public void Equal_tallies_and_Borda_drop_the_game_with_the_higher_id()
    {
        // A and B tally 1 and Borda 5 each; B is dropped and its ballot moves to A.
        var sheet = new StvScoring().Score([new(A, 2), new(B, 2)], [Ballot(A, B), Ballot(B, A)]);

        Assert.True(For(sheet, A).Elected);
        Assert.False(For(sheet, B).Elected);
    }

    [Fact]
    public void OK_marks_do_not_count()
    {
        var okOnly = new ScoringBallot(PersonId.New(), [B], [A]);

        var sheet = new StvScoring().Score([new(A, 1), new(B, 1)], [okOnly]);

        Assert.True(For(sheet, B).Elected);
        Assert.False(For(sheet, A).Elected);
    }

    [Fact]
    public void Stops_once_every_table_has_a_game()
    {
        var sheet = new StvScoring(maxElected: 1).Score([new(A, 1), new(B, 1)], [Ballot(A), Ballot(B)]);

        Assert.Single(sheet.Games, g => g.Elected);
    }

    [Fact]
    public void No_ballots_elects_nothing() =>
        Assert.DoesNotContain(new StvScoring().Score([new(A, 2), new(B, 2)], []).Games, g => g.Elected);
}
