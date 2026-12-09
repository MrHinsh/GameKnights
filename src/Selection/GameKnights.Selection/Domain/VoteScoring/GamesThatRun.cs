using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;

namespace GameKnights.Selection.Domain.VoteScoring;

/// <summary>An offer to host one game: which host, how many players, whether it is their preferred game.</summary>
public sealed record HostOffer(PersonId Host, GameId GameId, int MinPlayers, int MaxPlayers, bool Preferred);

/// <summary>A game that runs, with its host and player limits.</summary>
public sealed record RunningGame(GameId GameId, PersonId Host, int MinPlayers, int MaxPlayers);

/// <summary>
/// Decide the games that run from a score sheet. A host runs at most one game; when two of a host's
/// nominations both qualify, the preferred one runs, else the higher-scoring. A game qualifies when it
/// can reach its minimum players from its supporters (and, when the scoring method elects games, was elected). Two hosts of the
/// same game both run only if support covers both tables' minimums. At most <c>tables</c> games run.
/// </summary>
public static class GamesThatRunRule
{
    public static IReadOnlyList<RunningGame> Choose(ScoreSheet sheet, IReadOnlyList<HostOffer> offers, int tables)
    {
        var rank = sheet.Games.Select((g, i) => (g.GameId, i)).ToDictionary(x => x.GameId, x => x.i);
        var byGame = sheet.Games.ToDictionary(g => g.GameId);
        var requireElected = sheet.ElectedOnly;

        bool Qualifies(HostOffer o) =>
            byGame.TryGetValue(o.GameId, out var s)
            && s.Supporters + 1 >= o.MinPlayers // the host plays too
            && (!requireElected || s.Elected)
            && (requireElected || s.Score > 0);

        // Each host's qualifying offers, best first: preferred, then the better scored.
        var byHost = offers
            .Where(Qualifies)
            .GroupBy(o => o.Host)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(o => o.Preferred).ThenBy(o => rank[o.GameId]).ToList());

        // A host whose game lacks support for another table falls back to their next offer.
        while (true)
        {
            var commitments = byHost.Values.Where(l => l.Count > 0).Select(l => l[0]).ToList();
            var running = new List<RunningGame>();
            var bumped = new List<HostOffer>();
            foreach (var gameOffers in commitments.GroupBy(o => o.GameId).OrderBy(g => rank[g.Key]))
            {
                var supporters = byGame[gameOffers.Key].Supporters;
                var seatsNeeded = 0;
                foreach (var offer in gameOffers.OrderByDescending(o => o.Preferred).ThenBy(o => o.Host.Value))
                {
                    // Each table's host plays at it; the others come from supporters.
                    if (seatsNeeded + (offer.MinPlayers - 1) > supporters)
                    {
                        bumped.Add(offer);
                        continue;
                    }

                    seatsNeeded += offer.MinPlayers - 1;
                    running.Add(new RunningGame(offer.GameId, offer.Host, offer.MinPlayers, offer.MaxPlayers));
                }
            }

            if (bumped.Count == 0)
            {
                return running.Take(tables).ToList();
            }

            foreach (var offer in bumped)
            {
                byHost[offer.Host].Remove(offer);
            }
        }
    }
}
