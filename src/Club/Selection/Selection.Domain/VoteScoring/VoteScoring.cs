using BoardGameClub.SharedKernel;

namespace BoardGameClub.Selection.Domain.VoteScoring;

/// <summary>A ballot as scoring sees it: ranks already stripped of withdrawn games.</summary>
public sealed record ScoringBallot(PersonId Voter, IReadOnlyList<GameId> Ranks, IReadOnlyCollection<GameId> Ok);

/// <summary>An offered game as scoring sees it. <see cref="MinPlayers"/> is the STV quota.</summary>
public sealed record ScoringGame(GameId GameId, int MinPlayers);

public sealed record GameScore(GameId GameId, decimal Score, int Supporters, bool Elected, int? ElectedInRound);

/// <summary>Scores in order: best first. The same input always gives the same output.</summary>
public sealed record ScoreSheet(string Method, IReadOnlyList<GameScore> Games);

/// <summary>A rule choice for scoring votes. Both options are deterministic and ballot-order independent.</summary>
public interface IVoteScoringPolicy
{
    string Name { get; }
    ScoreSheet Score(IReadOnlyList<ScoringGame> games, IReadOnlyList<ScoringBallot> ballots);
}

internal static class Support
{
    /// <summary>Distinct voters who ranked the game or ticked it OK.</summary>
    public static int Count(GameId game, IReadOnlyList<ScoringBallot> ballots) =>
        ballots.Count(b => b.Ranks.Contains(game) || b.Ok.Contains(game));
}

/// <summary>
/// Borda count, as the sheet's Vote Stats tab: by default 3, 2 and 1 points for 1st to 3rd choice,
/// 0.5 for a game explicitly ticked OK, and 0 for an unmarked game. Ranks past the weights score 0.
/// </summary>
public sealed class BordaScoring(IReadOnlyList<decimal> rankWeights, decimal okWeight) : IVoteScoringPolicy
{
    public static BordaScoring Default { get; } = new([3m, 2m, 1m], 0.5m);

    public string Name => "Borda";

    public IReadOnlyDictionary<GameId, decimal> Points(IReadOnlyList<ScoringGame> games, IReadOnlyList<ScoringBallot> ballots)
    {
        var points = games.ToDictionary(g => g.GameId, _ => 0m);
        foreach (var b in ballots)
        {
            for (var i = 0; i < b.Ranks.Count; i++)
            {
                if (points.ContainsKey(b.Ranks[i]) && i < rankWeights.Count)
                {
                    points[b.Ranks[i]] += rankWeights[i];
                }
            }

            foreach (var g in b.Ok.Where(points.ContainsKey))
            {
                points[g] += okWeight;
            }
        }

        return points;
    }

    public ScoreSheet Score(IReadOnlyList<ScoringGame> games, IReadOnlyList<ScoringBallot> ballots)
    {
        var points = Points(games, ballots);
        var ordered = games
            .Select(g => new GameScore(g.GameId, points[g.GameId], Support.Count(g.GameId, ballots), false, null))
            .OrderByDescending(s => s.Score)
            .ThenByDescending(s => s.Supporters)
            .ThenBy(s => s.GameId.Value)
            .ToList();
        return new ScoreSheet(Name, ordered);
    }
}

/// <summary>
/// Single transferable vote. Each ballot backs its highest continuing choice. A game whose tally
/// reaches its own minimum player count is elected and its surplus transfers by fractional (Gregory)
/// weights; if none reaches its quota, the weakest is dropped and its ballots transfer in full.
/// Ties: higher tally, then higher Borda score, then game id. OK marks are ignored.
/// </summary>
public sealed class StvScoring : IVoteScoringPolicy
{
    private readonly int _maxElected;

    /// <param name="maxElected">Stop once this many games are elected (the number of tables).</param>
    public StvScoring(int maxElected = int.MaxValue) => _maxElected = maxElected;

    public string Name => "STV";

    public ScoreSheet Score(IReadOnlyList<ScoringGame> games, IReadOnlyList<ScoringBallot> ballots)
    {
        var borda = BordaScoring.Default.Points(games, ballots);
        var quota = games.ToDictionary(g => g.GameId, g => (decimal)Math.Max(1, g.MinPlayers));
        var continuing = new HashSet<GameId>(games.Select(g => g.GameId));
        var weights = ballots.Select(_ => 1m).ToArray();
        var lastTally = games.ToDictionary(g => g.GameId, _ => 0m);
        var electedRound = new Dictionary<GameId, int>();
        var eliminated = new List<GameId>();
        var round = 0;
        var tolerance = 0.000001m * Math.Max(1, ballots.Count);

        while (continuing.Count > 0 && electedRound.Count < _maxElected)
        {
            round++;
            var tally = continuing.ToDictionary(g => g, _ => 0m);
            var backing = continuing.ToDictionary(g => g, _ => new List<int>());
            for (var i = 0; i < ballots.Count; i++)
            {
                var top = ballots[i].Ranks.FirstOrDefault(continuing.Contains);
                if (continuing.Contains(top) && weights[i] > 0)
                {
                    tally[top] += weights[i];
                    backing[top].Add(i);
                }
            }

            foreach (var (g, t) in tally)
            {
                lastTally[g] = t;
            }

            // Weights are cut to 6 places, so transfers (e.g. thirds) can fall a hair short of a whole vote.
            var reached = tally.Where(kv => kv.Value >= quota[kv.Key] - tolerance)
                .OrderByDescending(kv => kv.Value)
                .ThenByDescending(kv => borda[kv.Key])
                .ThenBy(kv => kv.Key.Value)
                .Select(kv => kv.Key)
                .ToList();

            if (reached.Count > 0)
            {
                var winner = reached[0];
                electedRound[winner] = round;
                var surplus = Math.Max(0, tally[winner] - quota[winner]);
                var factor = tally[winner] == 0 ? 0 : surplus / tally[winner];
                foreach (var i in backing[winner])
                {
                    weights[i] = Math.Round(weights[i] * factor, 6, MidpointRounding.ToZero);
                }

                continuing.Remove(winner);
                continue;
            }

            var loser = tally
                .OrderBy(kv => kv.Value)
                .ThenBy(kv => borda[kv.Key])
                .ThenByDescending(kv => kv.Key.Value)
                .First().Key;
            continuing.Remove(loser);
            eliminated.Add(loser);
        }

        var electedOrder = electedRound.OrderBy(kv => kv.Value).Select(kv => kv.Key);
        var rest = games.Select(g => g.GameId).Where(g => !electedRound.ContainsKey(g))
            .OrderByDescending(g => lastTally[g]).ThenByDescending(g => borda[g]).ThenBy(g => g.Value);

        var sheet = electedOrder.Concat(rest)
            .Select(g => new GameScore(
                g,
                Math.Round(lastTally[g], 2),
                Support.Count(g, ballots),
                electedRound.ContainsKey(g),
                electedRound.TryGetValue(g, out var r) ? r : null))
            .ToList();
        return new ScoreSheet(Name, sheet);
    }
}
