using GameKnights.Seating.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Options;

namespace GameKnights.Seating.TableBuilding.Stv;

/// <summary>STV's settings. It has none of its own: the quota is each table's seat limit.</summary>
public sealed record StvSettings;

/// <summary>
/// Single transferable vote as table building (FR-019b, T143). Each host's offer is its own table and
/// its quota is its seat limit, the host's maximum players. Each voter backs their highest-ranked game
/// still in the running; OK marks are ignored. A table whose backers fill its seats is elected: the
/// host stays, then those who ranked it higher, then those with no other choice left, then those the
/// soft policies prefer, then a seeded draw; a host's other offer gives way to their preferred one
/// while that can still run; the rest move on, as whole people, to their next choice. When no table fills, the weakest is
/// dropped (a tie goes to the seeded draw), until the games left all reach their minimum players and
/// are no more than the number of games to run. Voters with no game left, and people who didn't vote,
/// stay unseated. The same ballots and seed give the same tables (FR-020).
/// </summary>
public sealed class Stv : ITableBuildingStrategy
{
    public string Name => "Stv";

    public OptionDescription Description { get; } = new(
        "STV",
        "Each table takes as many people as it seats: everyone backs their highest choice still running, full tables pass their surplus on as whole people, and the weakest game drops out until the rest can run.",
        []);

    public Type SettingsType => typeof(StvSettings);

    public string PlainName => "Runoff (STV)";

    public string Plainly => "Games with too few votes drop out and their voters move to their next choice until every table is full.";

    /// <summary>STV reads only the ranks, so a night that starts as STV hides OK and no (FR-016b).</summary>
    public bool UsesOkMarks => false;

    public TableProposal Propose(TableBuildingInput input)
    {
        var rng = new Random(input.Seed);
        var notes = new List<string>();
        if (input.MaxRanks is int ranks && ranks <= 3)
        {
            notes.Add($"STV with {ranks} ranks or fewer will likely leave many people unseated. Raise the number of ranks for nights that use STV.");
        }

        var open = input.Offers.OrderBy(o => o.OfferId).ToList();
        var elected = new List<(HostOfferDto Offer, List<PersonId> People)>();
        var ballots = input.Ballots.GroupBy(b => b.Voter).ToDictionary(g => g.Key, g => g.First());
        var participants = input.Participants.Distinct().Where(ballots.ContainsKey).ToList();
        var backers = new Dictionary<HostOfferDto, List<PersonId>>();
        var blocked = new Dictionary<(PersonId Person, GameId Game), List<string>>();

        for (var guard = 0; guard < 10_000; guard++)
        {
            var hosting = open.Concat(elected.Select(e => e.Offer)).Select(o => o.Host).ToHashSet();
            var seated = elected.SelectMany(e => e.People).ToHashSet();
            backers = open.ToDictionary(o => o, _ => new List<PersonId>());
            foreach (var p in participants.Where(p => !hosting.Contains(p) && !seated.Contains(p)))
            {
                var table = ballots[p].Ranks
                    .Select(g => Open(p, g))
                    .FirstOrDefault(o => o is not null);
                table.AddTo(backers, p);
            }

            // The game's least backed table that no hard rule blocks for the person; a block is kept to explain an unseated person (FR-019b).
            HostOfferDto? Open(PersonId p, GameId g)
            {
                var tables = open.Where(o => o.GameId == g).ToList();
                var allowed = tables.Where(o => !input.PlacementRules.Blocks(p, o.GameId, o.Host, backers[o])).OrderBy(o => backers[o].Count).ThenBy(o => o.OfferId).FirstOrDefault();
                if (allowed is null && tables.Count > 0)
                {
                    blocked[(p, g)] = input.PlacementRules.Check(p, g, tables[0].Host, backers[tables[0]])
                        .Where(r => r is { Kind: PlacementRuleKind.Hard, Verdict: PlacementVerdict.Block })
                        .Select(r => $"{r.Rule}: {r.Reason}")
                        .ToList();
                }

                return allowed;
            }

            // Full tables are elected; their surplus moves on next round.
            var full = open.Where(o => backers[o].Count >= Seats(o)).OrderByDescending(o => backers[o].Count).ThenBy(o => o.OfferId).ToList();
            // A host's offer that isn't their preferred one never fills ahead of the preferred one while that
            // can still reach its minimum: it drops out and its backers move on (FR-021).
            var giveWay = full.FirstOrDefault(o => !o.Preferred && open.Any(x => x != o && x.Host == o.Host && x.Preferred && backers[x].Count + 1 >= x.MinPlayers));
            if (giveWay is not null)
            {
                open.Remove(giveWay);
                continue;
            }

            if (full.Count > 0)
            {
                foreach (var o in full.Where(open.Contains))
                {
                    elected.Add((o, Stayers(o, backers[o], open, ballots, input.PlacementRules, rng, notes)));
                    open.Remove(o);
                    open.RemoveAll(x => x.Host == o.Host); // a host runs one game
                }

                continue;
            }

            // A host with two offers still open keeps the preferred, else the better backed.
            var twice = open.GroupBy(o => o.Host).FirstOrDefault(g => g.Count() > 1);
            if (twice is not null)
            {
                open.Remove(twice.OrderBy(o => o.Preferred).ThenBy(o => backers[o].Count).ThenByDescending(o => o.OfferId).First());
                continue;
            }

            var most = input.MostGames;
            var allReachMinimum = open.All(o => backers[o].Count + 1 >= o.MinPlayers);
            if (open.Count == 0 || (allReachMinimum && (most is null || open.Count + elected.Count <= most)))
            {
                break;
            }

            var fewest = open.Min(o => backers[o].Count);
            var weakest = open.Where(o => backers[o].Count == fewest).ToList();
            var drop = weakest.Count == 1 ? weakest[0] : weakest[rng.Next(weakest.Count)];
            if (weakest.Count > 1)
            {
                notes.Add($"Draw (seed {input.Seed}): {weakest.Count} games tied with fewest backers; one dropped by lot.");
            }

            open.Remove(drop);
        }

        var tables = elected
            .Concat(open.OrderByDescending(o => backers[o].Count).ThenBy(o => o.OfferId).Select(o => (Offer: o, People: backers[o])))
            .Take(input.MostGames ?? int.MaxValue)
            .Select((t, i) => new TableDto(i + 1, t.Offer.GameId, t.Offer.Host, t.Offer.MinPlayers, t.Offer.MaxPlayers, [t.Offer.Host, .. t.People]))
            .ToList();

        // For each person left unseated, the hard rule that kept them from a game they ranked, and its reason (FR-019b, FR-045).
        var sat = tables.SelectMany(t => t.Seats).ToHashSet();
        notes.AddRange(blocked
            .Where(b => !sat.Contains(b.Key.Person))
            .OrderBy(b => participants.IndexOf(b.Key.Person))
            .ThenBy(b => ballots[b.Key.Person].PlaceOf(b.Key.Game))
            .SelectMany(b => b.Value.Select(rule => $"{WarningText.Person(b.Key.Person)} isn't seated at {WarningText.Game(b.Key.Game)}: {rule}"))
            .Distinct());
        return new TableProposal(tables, notes);
    }

    /// <summary>The seats a table has for its backers: the seat limit, less the host.</summary>
    private static int Seats(HostOfferDto o) => Math.Max(o.MaxPlayers - 1, 0);

    /// <summary>
    /// Who keeps a seat at a full table: ranked it higher, then no other choice left, then the soft policies
    /// in the organiser's order (FR-019b, FR-045), then a seeded draw.
    /// </summary>
    private static List<PersonId> Stayers(
        HostOfferDto table, List<PersonId> backers, List<HostOfferDto> open, Dictionary<PersonId, VoterBallot> ballots, IPlacementRules rules, Random rng, List<string> notes)
    {
        var seats = Seats(table);
        if (backers.Count <= seats)
        {
            return backers;
        }

        if (seats == 0)
        {
            return [];
        }

        bool HasOtherChoice(PersonId p)
        {
            var b = ballots[p];
            var place = b.PlaceOf(table.GameId) ?? int.MaxValue;
            return b.Ranks.Skip(place + 1).Any(g => open.Any(o => o != table && o.GameId == g));
        }

        int Preferred(PersonId p) => rules.Preference(p, table.GameId, table.Host, backers.Where(x => x != p).ToList());

        // Draw lots in a fixed order so the same seed gives the same result.
        var lots = backers.OrderBy(p => p.Value).ToDictionary(p => p, _ => rng.Next());
        var ordered = backers
            .OrderBy(p => ballots[p].PlaceOf(table.GameId) ?? int.MaxValue)
            .ThenBy(HasOtherChoice)
            .ThenByDescending(Preferred)
            .ThenBy(p => lots[p])
            .ToList();
        var cut = ordered[seats - 1];
        if (seats < ordered.Count && Key(ordered[seats]) == Key(cut))
        {
            notes.Add($"Draw: who stays at a full table was settled by lot.");
        }

        return ordered.Take(seats).ToList();

        (int, bool, int) Key(PersonId p) => (ballots[p].PlaceOf(table.GameId) ?? int.MaxValue, HasOtherChoice(p), Preferred(p));
    }
}

internal static class BackerExtensions
{
    public static void AddTo(this HostOfferDto? table, Dictionary<HostOfferDto, List<PersonId>> backers, PersonId person)
    {
        if (table is not null)
        {
            backers[table].Add(person);
        }
    }
}
