using GameKnights.Selection.Contracts;
using GameKnights.Selection.VoteScoring.Borda;
using GameKnights.SharedKernel;

namespace GameKnights.Tests.Unit.Selection;

/// <summary>FR-019: Borda weights 3, 2, 1 by rank, 0.5 for OK, 0 unmarked (the sheet's Vote Stats tab).</summary>
public class BordaTests
{
    private static readonly GameId Wingspan = new(Guid.Parse("00000000-0000-0000-0000-000000000001"));
    private static readonly GameId Azul = new(Guid.Parse("00000000-0000-0000-0000-000000000002"));
    private static readonly GameId Pandemic = new(Guid.Parse("00000000-0000-0000-0000-000000000003"));
    private static readonly GameId Catan = new(Guid.Parse("00000000-0000-0000-0000-000000000004"));
    private static readonly ScoringGame[] Games = [new(Wingspan, 2), new(Azul, 2), new(Pandemic, 2), new(Catan, 3)];

    private static ScoringBallot Ballot(GameId[] ranks, params GameId[] ok) => new(PersonId.New(), ranks, ok);

    [Fact]
    public void Ranks_score_3_2_1_and_OK_half_and_unmarked_nothing()
    {
        var points = BordaScoring.Default.Points(Games, [Ballot([Wingspan, Azul, Pandemic], Catan)]);

        Assert.Equal(3m, points[Wingspan]);
        Assert.Equal(2m, points[Azul]);
        Assert.Equal(1m, points[Pandemic]);
        Assert.Equal(0.5m, points[Catan]);
    }

    [Fact]
    public void Worked_example_from_three_ballots()
    {
        // Ann: Wingspan, Azul, Pandemic.  Ben: Azul, Wingspan; Catan OK.  Cat: Catan; Azul OK.
        var sheet = BordaScoring.Default.Score(Games,
        [
            Ballot([Wingspan, Azul, Pandemic]),
            Ballot([Azul, Wingspan], Catan),
            Ballot([Catan], Azul),
        ]);

        Assert.Equal("Borda", sheet.Method);
        Assert.Equal([Azul, Wingspan, Catan, Pandemic], sheet.Games.Select(g => g.GameId));
        Assert.Equal([5.5m, 5m, 3.5m, 1m], sheet.Games.Select(g => g.Score));
        Assert.Equal([3, 2, 2, 1], sheet.Games.Select(g => g.Supporters));
    }

    [Fact]
    public void A_game_nobody_marked_scores_zero_and_has_no_supporters()
    {
        var sheet = BordaScoring.Default.Score(Games, [Ballot([Wingspan])]);

        var catan = sheet.Games.Single(g => g.GameId == Catan);
        Assert.Equal(0m, catan.Score);
        Assert.Equal(0, catan.Supporters);
    }

    [Fact]
    public void Ranks_past_the_weights_score_nothing()
    {
        var points = BordaScoring.Default.Points(Games, [Ballot([Wingspan, Azul, Pandemic, Catan])]);

        Assert.Equal(0m, points[Catan]);
    }

    [Fact]
    public void The_club_can_change_the_weights()
    {
        var points = new BordaScoring([5m, 3m, 1m], 1m).Points(Games, [Ballot([Wingspan, Azul], Pandemic)]);

        Assert.Equal(5m, points[Wingspan]);
        Assert.Equal(3m, points[Azul]);
        Assert.Equal(1m, points[Pandemic]);
    }

    [Fact]
    public void Equal_scores_break_by_supporters_then_game_id()
    {
        // Wingspan: 3 from one voter. Azul: 2 + 1 from two voters, so Azul has more support.
        var sheet = BordaScoring.Default.Score(Games, [Ballot([Wingspan]), Ballot([Pandemic, Azul]), Ballot([Catan, Pandemic, Azul])]);

        Assert.Equal([Pandemic, Azul, Wingspan], sheet.Games.Take(3).Select(g => g.GameId));
        Assert.Equal(sheet.Games[1].Score, sheet.Games[2].Score);
    }

    [Fact]
    public void Games_no_longer_offered_are_ignored()
    {
        var points = BordaScoring.Default.Points([new ScoringGame(Azul, 2)], [Ballot([Wingspan, Azul])]);

        Assert.Equal(2m, points[Azul]);
        Assert.False(points.ContainsKey(Wingspan));
    }
}
