using GameKnights.SharedKernel;

namespace GameKnights.Seating.Contracts;

/// <summary>A table as seats are found at it for people on any game: its offer and who sits there already, the host included.</summary>
public sealed record OpenTable(HostOfferDto Offer, List<PersonId> People)
{
    /// <summary>How many more people it needs to reach its fewest players.</summary>
    public int Short => Math.Max(Offer.MinPlayers - People.Count, 0);
}

/// <summary>
/// Seating people who will play any game (#113, FR-021), shared by every strategy that proposes tables: after everyone with
/// picks, first to bring short tables up to their fewest players, then wherever there is room. Never at a game they marked
/// "Not for me", and never where a hard placement rule blocks them. Someone who said how heavy (FR-027) goes to a table of that
/// weight with room, else the nearest to it: they bring a short table up only when it is one of those. Fixed rules: the same
/// people, in the same order, get the same seats.
/// </summary>
public static class AnyGameSeats
{
    /// <summary>The participants on any game, in the order given.</summary>
    public static List<VoterBallot> People(IEnumerable<PersonId> participants, IReadOnlyDictionary<PersonId, VoterBallot> ballots) =>
        participants.Where(p => ballots.TryGetValue(p, out var b) && b.AnyGame).Select(p => ballots[p]).ToList();

    /// <summary>
    /// Which of these tables these people could bring up to the number each is short of, all at once, each person sitting at
    /// one: the first tables given come first. The tables short of nobody are given too, as someone who said how heavy may be
    /// nearer to one of those; they are not in the answer.
    /// </summary>
    public static IReadOnlySet<HostOfferDto> Fillable(IReadOnlyList<(OpenTable Table, int Short)> tables, IReadOnlyList<VoterBallot> people, IPlacementRules rules) =>
        Share(tables, people, rules).Filled.Select(t => t.Offer).ToHashSet();

    /// <summary>
    /// Seats these people: the short tables that can reach their fewest players first, in the order given, then each
    /// person left at the nearest to how heavy they said, then the one the soft rules prefer for them, then the one with the
    /// fewest people. Returns why anyone left was kept from a table with room, for the organiser.
    /// </summary>
    public static IReadOnlyList<string> Seat(IReadOnlyList<OpenTable> tables, IReadOnlyList<VoterBallot> people, IPlacementRules rules)
    {
        var waiting = people.ToList();
        var shared = Share(tables.Select(t => (t, t.Short)).ToList(), people, rules);
        foreach (var (table, person) in shared.Seats)
        {
            // Asked again with who sits there now: two of these people may be the ones to keep apart.
            if (!rules.Blocks(person.Voter, table.Offer.GameId, table.Offer.Host, table.People))
            {
                table.People.Add(person.Voter);
                waiting.Remove(person);
            }
        }

        var notes = new List<string>();
        foreach (var person in waiting)
        {
            var room = tables.Where(t => t.People.Count < t.Offer.MaxPlayers && Plays(person, t)).ToList();
            var seat = room
                .Where(t => !rules.Blocks(person.Voter, t.Offer.GameId, t.Offer.Host, t.People))
                .OrderBy(t => Distance(person, t))
                .ThenByDescending(t => rules.Preference(person.Voter, t.Offer.GameId, t.Offer.Host, t.People))
                .ThenBy(t => t.People.Count)
                .FirstOrDefault();
            if (seat is not null)
            {
                seat.People.Add(person.Voter);
                continue;
            }

            notes.AddRange(room.SelectMany(t => rules.Check(person.Voter, t.Offer.GameId, t.Offer.Host, t.People)
                .Where(r => r is { Kind: PlacementRuleKind.Hard, Verdict: PlacementVerdict.Block })
                .Select(r => $"{WarningText.Person(person.Voter)} isn't seated at {WarningText.Game(t.Offer.GameId)}: {r.Rule}: {r.Reason}")));
        }

        return [.. notes.Distinct()];
    }

    private static (bool, bool, decimal, decimal) Distance(VoterBallot person, OpenTable table) => ComplexityDistance.Between(person.PreferredComplexity, table.Offer.Weight);

    private static bool Plays(VoterBallot person, OpenTable table) => person.No?.Contains(table.Offer.GameId) != true;

    /// <summary>
    /// Who goes to which short table. Tables are taken in order, each filled whole or not at all; someone given to an earlier
    /// table moves to another that still needs them when that lets a later one be filled too.
    /// </summary>
    private static (List<(OpenTable Table, VoterBallot Person)> Seats, List<OpenTable> Filled) Share(
        IReadOnlyList<(OpenTable Table, int Short)> tables, IReadOnlyList<VoterBallot> people, IPlacementRules rules)
    {
        bool Open(VoterBallot p, OpenTable t) =>
            t.People.Count < t.Offer.MaxPlayers && Plays(p, t) && !rules.Blocks(p.Voter, t.Offer.GameId, t.Offer.Host, t.People);

        // How near each person can get to how heavy they said: they fill a short table only when it is as near as that.
        var nearest = people.Select(p => tables.Where(t => Open(p, t.Table)).Select(t => Distance(p, t.Table)).DefaultIfEmpty().Min()).ToList();

        // Each table's own candidates, those a soft rule prefers there first.
        var candidates = tables.Select(t => people
            .Select((p, i) => (p, i))
            .Where(x => t.Short > 0 && Open(x.p, t.Table) && Distance(x.p, t.Table) == nearest[x.i])
            .OrderByDescending(x => rules.Preference(x.p.Voter, t.Table.Offer.GameId, t.Table.Offer.Host, t.Table.People))
            .Select(x => x.i)
            .ToList()).ToList();
        var at = new int?[people.Count];
        var filled = new List<OpenTable>();
        for (var t = 0; t < tables.Count; t++)
        {
            if (tables[t].Short == 0)
            {
                continue;
            }

            var before = at.ToArray();
            var found = 0;
            while (found < tables[t].Short && Give(t, []))
            {
                found++;
            }

            if (found == tables[t].Short)
            {
                filled.Add(tables[t].Table);
            }
            else
            {
                at = before;
            }
        }

        return (Enumerable.Range(0, tables.Count).SelectMany(t => Enumerable.Range(0, people.Count).Where(p => at[p] == t).Select(p => (tables[t].Table, people[p]))).ToList(), filled);

        // One more person for the table: a free one, else one from another table that finds someone else in their place.
        bool Give(int table, HashSet<int> asked)
        {
            if (candidates[table].Where(p => at[p] is null).Select(p => (int?)p).FirstOrDefault() is { } free)
            {
                at[free] = table;
                return true;
            }

            foreach (var p in candidates[table].Where(p => at[p] != table && asked.Add(p)))
            {
                if (at[p] is { } other && Give(other, asked))
                {
                    at[p] = table;
                    return true;
                }
            }

            return false;
        }
    }
}
