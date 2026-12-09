using GameKnights.Selection.Contracts;
using GameKnights.Selection.VoteScoring.Borda;
using GameKnights.Selection.VoteScoring.Stv;
using GameKnights.SharedKernel;
using FsCheck.Xunit;

namespace GameKnights.Tests.Property;

/// <summary>FR-020: scoring gives the same result whatever order ballots arrive in.</summary>
public class ScoringProperties
{
    private static readonly GameId[] Games = Enumerable.Range(1, 6).Select(n => new GameId(Guid.Parse($"00000000-0000-0000-0000-{n:D12}"))).ToArray();

    /// <summary>Random but repeatable offered games and ballots from a seed.</summary>
    private static (ScoringGame[] Games, ScoringBallot[] Ballots) Night(int seed)
    {
        var random = new Random(seed);
        var games = Games.Select(g => new ScoringGame(g, random.Next(1, 5))).ToArray();
        var ballots = Enumerable.Range(0, random.Next(0, 40)).Select(_ =>
        {
            var shuffled = Games.OrderBy(_ => random.Next()).ToArray();
            var ranked = random.Next(0, 4);
            var ok = random.Next(0, 3);
            return new ScoringBallot(PersonId.New(), shuffled.Take(ranked).ToArray(), shuffled.Skip(ranked).Take(ok).ToArray());
        }).ToArray();
        return (games, ballots);
    }

    private static T[] Shuffle<T>(T[] items, int seed)
    {
        var random = new Random(seed);
        return items.OrderBy(_ => random.Next()).ToArray();
    }

    private static string Text(ScoreSheet s) =>
        string.Join("|", s.Games.Select(g => $"{g.GameId}:{g.Score}:{g.Supporters}:{g.Elected}:{g.ElectedInRound}"));

    [Property(MaxTest = 300)]
    public bool Borda_ignores_ballot_order(int seed, int order)
    {
        var (games, ballots) = Night(seed);
        return Text(BordaScoring.Default.Score(games, ballots)) == Text(BordaScoring.Default.Score(games, Shuffle(ballots, order)));
    }

    [Property(MaxTest = 300)]
    public bool Stv_ignores_ballot_order(int seed, int order, int tables)
    {
        var (games, ballots) = Night(seed);
        var stv = new StvScoring(Math.Abs(tables % 5) + 1);
        return Text(stv.Score(games, ballots)) == Text(stv.Score(games, Shuffle(ballots, order)));
    }

    [Property(MaxTest = 300)]
    public bool Scoring_ignores_the_order_games_were_offered(int seed, int order)
    {
        var (games, ballots) = Night(seed);
        var shuffled = Shuffle(games, order);
        return Text(BordaScoring.Default.Score(games, ballots)) == Text(BordaScoring.Default.Score(shuffled, ballots))
            && Text(new StvScoring().Score(games, ballots)) == Text(new StvScoring().Score(shuffled, ballots));
    }
}
