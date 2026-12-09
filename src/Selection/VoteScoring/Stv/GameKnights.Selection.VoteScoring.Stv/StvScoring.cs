using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Options;

namespace GameKnights.Selection.VoteScoring.Stv;

/// <summary>STV's settings. It has none of its own yet: it elects at most one game per table of the night.</summary>
public sealed record StvSettings;

/// <summary>
/// Single transferable vote. Each ballot backs its highest continuing choice. A game whose tally
/// reaches its own minimum player count is elected and its surplus transfers by fractional (Gregory)
/// weights; if none reaches its quota, the weakest is dropped and its ballots transfer in full.
/// Ties: higher tally, then higher Borda score (3, 2, 1 and 0.5 for OK), then game id. OK marks are
/// otherwise ignored.
/// </summary>
public sealed class StvScoring : IVoteScoringPolicy
{
    private static readonly decimal[] TieBreakRankPoints = [3m, 2m, 1m];
    private const decimal TieBreakOkPoints = 0.5m;

    private readonly int _maxElected;

    public StvScoring()
        : this(int.MaxValue)
    {
    }

    /// <param name="maxElected">Stop once this many games are elected (the number of tables).</param>
    public StvScoring(int maxElected) => _maxElected = maxElected;

    public string Name => "Stv";

    public OptionDescription Description { get; } = new(
        "STV",
        "Each ballot backs its highest choice still in the running; a game is elected once its backers reach its minimum players, and spare or dropped votes pass to the next choice.",
        []);

    public Type SettingsType => typeof(StvSettings);

    /// <summary>Elects at most one game per table of the night.</summary>
    public ScoreSheet Score(IReadOnlyList<ScoringGame> games, IReadOnlyList<ScoringBallot> ballots, VoteScoringContext context) =>
        new StvScoring(context.Tables).Score(games, ballots);

    public ScoreSheet Score(IReadOnlyList<ScoringGame> games, IReadOnlyList<ScoringBallot> ballots)
    {
        var borda = TieBreakPoints(games, ballots);
        var quota = games.ToDictionary(g => g.GameId, g => (decimal)Math.Max(1, g.MinPlayers));
        var continuing = new HashSet<GameId>(games.Select(g => g.GameId));
        var weights = ballots.Select(_ => 1m).ToArray();
        var lastTally = games.ToDictionary(g => g.GameId, _ => 0m);
        var electedRound = new Dictionary<GameId, int>();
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
        }

        var electedOrder = electedRound.OrderBy(kv => kv.Value).Select(kv => kv.Key);
        var rest = games.Select(g => g.GameId).Where(g => !electedRound.ContainsKey(g))
            .OrderByDescending(g => lastTally[g]).ThenByDescending(g => borda[g]).ThenBy(g => g.Value);

        var sheet = electedOrder.Concat(rest)
            .Select(g => new GameScore(
                g,
                Math.Round(lastTally[g], 2),
                ballots.Count(b => b.Ranks.Contains(g) || b.Ok.Contains(g)),
                electedRound.ContainsKey(g),
                electedRound.TryGetValue(g, out var r) ? r : null))
            .ToList();
        return new ScoreSheet(Description.Name, sheet, ElectedOnly: true);
    }

    /// <summary>Borda points with the default weights, used only to break ties.</summary>
    private static Dictionary<GameId, decimal> TieBreakPoints(IReadOnlyList<ScoringGame> games, IReadOnlyList<ScoringBallot> ballots)
    {
        var points = games.ToDictionary(g => g.GameId, _ => 0m);
        foreach (var b in ballots)
        {
            for (var i = 0; i < b.Ranks.Count && i < TieBreakRankPoints.Length; i++)
            {
                if (points.ContainsKey(b.Ranks[i]))
                {
                    points[b.Ranks[i]] += TieBreakRankPoints[i];
                }
            }

            foreach (var g in b.Ok.Where(points.ContainsKey))
            {
                points[g] += TieBreakOkPoints;
            }
        }

        return points;
    }
}
