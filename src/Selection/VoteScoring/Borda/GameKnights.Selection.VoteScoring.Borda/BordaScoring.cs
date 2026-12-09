using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Options;

namespace GameKnights.Selection.VoteScoring.Borda;

/// <summary>Borda's settings: points for 1st, 2nd and 3rd choice and for a game ticked OK.</summary>
public sealed record BordaSettings(decimal First = 3, decimal Second = 2, decimal Third = 1, decimal Ok = 0.5m)
{
    /// <summary>The club's Borda points (ClubSettings.BordaFirst to BordaOk).</summary>
    public static BordaSettings From(SelectionClubSettings club) => new(club.BordaFirst, club.BordaSecond, club.BordaThird, club.BordaOk);
}

/// <summary>
/// Borda count, as the sheet's Vote Stats tab: by default 3, 2 and 1 points for 1st to 3rd choice,
/// 0.5 for a game explicitly ticked OK, and 0 for an unmarked game. Ranks past the weights score 0.
/// </summary>
public sealed class BordaScoring(IReadOnlyList<decimal> rankWeights, decimal okWeight) : IVoteScoringPolicy
{
    public BordaScoring()
        : this(new BordaSettings())
    {
    }

    public BordaScoring(BordaSettings settings)
        : this([settings.First, settings.Second, settings.Third], settings.Ok)
    {
    }

    public static BordaScoring Default { get; } = new();

    public string Name => "Borda";

    public OptionDescription Description { get; } = new(
        "Borda",
        "Each ranked game gets points by its place on the ballot (3, 2 and 1 by default) and half a point when ticked OK; the most points wins.",
        []);

    public Type SettingsType => typeof(BordaSettings);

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

    /// <summary>Scores with the club's Borda points.</summary>
    public ScoreSheet Score(IReadOnlyList<ScoringGame> games, IReadOnlyList<ScoringBallot> ballots, VoteScoringContext context) =>
        new BordaScoring(BordaSettings.From(context.Club)).Score(games, ballots);

    public ScoreSheet Score(IReadOnlyList<ScoringGame> games, IReadOnlyList<ScoringBallot> ballots)
    {
        var points = Points(games, ballots);
        var ordered = games
            .Select(g => new GameScore(g.GameId, points[g.GameId], Supporters(g.GameId, ballots), false, null))
            .OrderByDescending(s => s.Score)
            .ThenByDescending(s => s.Supporters)
            .ThenBy(s => s.GameId.Value)
            .ToList();
        return new ScoreSheet(Name, ordered);
    }

    /// <summary>Distinct voters who ranked the game or ticked it OK.</summary>
    private static int Supporters(GameId game, IReadOnlyList<ScoringBallot> ballots) =>
        ballots.Count(b => b.Ranks.Contains(game) || b.Ok.Contains(game));
}
