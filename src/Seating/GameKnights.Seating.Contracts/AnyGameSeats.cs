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
/// weight with room, else the nearest to it: they bring a short table up only when it is one of those, or when keeping to the
/// wish would leave someone on any game without a seat (<see cref="KeepingSeats"/>). Fixed rules: the same people, in the same
/// order, get the same seats.
/// </summary>
public static class AnyGameSeats
{
    /// <summary>The participants on any game, in the order given.</summary>
    public static List<VoterBallot> People(IEnumerable<PersonId> participants, IReadOnlyDictionary<PersonId, VoterBallot> ballots) =>
        participants.Where(p => ballots.TryGetValue(p, out var b) && b.AnyGame).Select(p => ballots[p]).ToList();

    /// <summary>
    /// The proposal with everyone's wish for how heavy, unless that seats fewer people on any game than if nobody had said.
    /// Then as many wishes as can be are kept, in participant order, and the others give way: those people fill a short table
    /// whatever its weight, and otherwise still go to the nearest with room.
    /// </summary>
    /// <param name="propose">The strategy's own proposal for a night, given whose wishes give way.</param>
    public static TableProposal KeepingSeats(TableBuildingInput input, Func<TableBuildingInput, IReadOnlySet<PersonId>, TableProposal> propose)
    {
        var nobody = new HashSet<PersonId>();
        var proposal = propose(input, nobody);
        var coming = input.Participants.ToHashSet();
        var any = input.Ballots.Where(b => b.AnyGame && coming.Contains(b.Voter)).ToList();
        var wishes = any.Where(b => b.PreferredComplexity is not null).Select(b => b.Voter).ToHashSet();
        if (wishes.Count == 0 || Seated(proposal) == any.Count)
        {
            return proposal;
        }

        var unasked = propose(input with { Ballots = [.. input.Ballots.Select(b => b with { PreferredComplexity = null })] }, nobody);
        var most = Seated(unasked);
        if (Seated(proposal) >= most)
        {
            return proposal;
        }

        var givesWay = wishes.ToHashSet();
        proposal = propose(input, givesWay);
        if (Seated(proposal) < most)
        {
            return unasked;
        }

        foreach (var person in input.Participants.Distinct().Where(wishes.Contains))
        {
            givesWay.Remove(person);
            var kept = propose(input, givesWay);
            if (Seated(kept) >= most)
            {
                proposal = kept;
            }
            else
            {
                givesWay.Add(person);
            }
        }

        return proposal;

        int Seated(TableProposal p)
        {
            var sat = p.Tables.SelectMany(t => t.Seats).ToHashSet();
            return any.Count(b => sat.Contains(b.Voter));
        }
    }

    /// <summary>
    /// Which of these tables these people could bring up to the number each is short of, all at once, each person sitting at
    /// one: the first tables given come first. The tables short of nobody are given too, as someone who said how heavy may be
    /// nearer to one of those; they are not in the answer.
    /// </summary>
    public static IReadOnlySet<HostOfferDto> Fillable(
        IReadOnlyList<(OpenTable Table, int Short)> tables, IReadOnlyList<VoterBallot> people, IPlacementRules rules, IReadOnlySet<PersonId> givesWay) =>
        Share(tables, people, rules, givesWay).Filled.Select(t => t.Offer).ToHashSet();

    /// <summary>
    /// Seats these people: the short tables that can reach their fewest players first, in the order given, then each
    /// person left at the nearest to how heavy they said, then the one the soft rules prefer for them, then the one with the
    /// fewest people. Returns why anyone left was kept from a table with room, for the organiser.
    /// </summary>
    public static IReadOnlyList<string> Seat(IReadOnlyList<OpenTable> tables, IReadOnlyList<VoterBallot> people, IPlacementRules rules, IReadOnlySet<PersonId> givesWay)
    {
        var at = new Dictionary<VoterBallot, OpenTable>();
        foreach (var (table, person) in Share(tables.Select(t => (t, t.Short)).ToList(), people, rules, givesWay).Seats)
        {
            // Asked again with who sits there now: two of these people may be the ones to keep apart.
            if (!rules.Blocks(person.Voter, table.Offer.GameId, table.Offer.Host, table.People))
            {
                Sit(person, table);
            }
        }

        foreach (var person in people.Where(p => !at.ContainsKey(p)).ToList())
        {
            if (Nearest(person) is { } seat)
            {
                Sit(person, seat);
            }
            else
            {
                MakeRoom(person, []);
            }
        }

        // Someone who said how heavy goes nearer after all once there is room and the table they are at can do without them: they
        // gave way to fill it, or the nearer one was full and someone has left it. Whoever is still without a seat gets one that
        // this frees, such as one beside someone they are kept apart from who has moved on.
        for (var moved = true; moved;)
        {
            moved = false;
            foreach (var person in people.Where(p => !at.ContainsKey(p)).ToList())
            {
                if (Nearest(person) is { } seat)
                {
                    Sit(person, seat);
                    moved = true;
                }
            }

            foreach (var person in people.Where(p => p.PreferredComplexity is not null && at.ContainsKey(p)))
            {
                var table = at[person];
                if (table.People.Count > table.Offer.MinPlayers && Nearest(person) is { } nearer && Distance(person, nearer).CompareTo(Distance(person, table)) < 0)
                {
                    table.People.Remove(person.Voter);
                    Sit(person, nearer);
                    moved = true;
                }
            }
        }

        return [.. people.Where(p => !at.ContainsKey(p))
            .SelectMany(person => tables.Where(t => t.People.Count < t.Offer.MaxPlayers && Plays(person, t))
                .SelectMany(t => rules.Check(person.Voter, t.Offer.GameId, t.Offer.Host, t.People)
                    .Where(r => r is { Kind: PlacementRuleKind.Hard, Verdict: PlacementVerdict.Block })
                    .Select(r => $"{WarningText.Person(person.Voter)} isn't seated at {WarningText.Game(t.Offer.GameId)}: {r.Rule}: {r.Reason}")))
            .Distinct()];

        void Sit(VoterBallot person, OpenTable table)
        {
            table.People.Add(person.Voter);
            at[person] = table;
        }

        OpenTable? Nearest(VoterBallot person) => tables
            .Where(t => t.People.Count < t.Offer.MaxPlayers && Plays(person, t) && !rules.Blocks(person.Voter, t.Offer.GameId, t.Offer.Host, t.People))
            .OrderBy(t => Distance(person, t))
            .ThenByDescending(t => rules.Preference(person.Voter, t.Offer.GameId, t.Offer.Host, t.People))
            .ThenBy(t => t.People.Count)
            .FirstOrDefault();

        // Someone who said how heavy moves on to another table with room, so that this person has a seat.
        bool MakeRoom(VoterBallot person, HashSet<OpenTable> asked)
        {
            foreach (var table in tables.OrderBy(t => Distance(person, t)))
            {
                if (table.People.Count < table.Offer.MaxPlayers || !Plays(person, table) || !asked.Add(table))
                {
                    continue;
                }

                foreach (var other in people.Where(p => p.PreferredComplexity is not null && at.TryGetValue(p, out var t) && t == table).Reverse().ToList())
                {
                    var place = table.People.IndexOf(other.Voter);
                    table.People.RemoveAt(place);
                    if (!rules.Blocks(person.Voter, table.Offer.GameId, table.Offer.Host, table.People))
                    {
                        // This person is in the seat first, so nobody else is moved into it.
                        Sit(person, table);
                        if (Nearest(other) is { } next)
                        {
                            Sit(other, next);
                            return true;
                        }

                        if (MakeRoom(other, asked))
                        {
                            return true;
                        }

                        table.People.Remove(person.Voter);
                        at.Remove(person);
                    }

                    table.People.Insert(place, other.Voter);
                }
            }

            return false;
        }
    }

    private static (bool, bool, decimal, decimal) Distance(VoterBallot person, OpenTable table) => ComplexityDistance.Between(person.PreferredComplexity, table.Offer.Weight);

    private static bool Plays(VoterBallot person, OpenTable table) => person.No?.Contains(table.Offer.GameId) != true;

    /// <summary>
    /// Who goes to which short table. Tables are taken in order, each filled whole or not at all; someone given to an earlier
    /// table moves to another that still needs them when that lets a later one be filled too.
    /// </summary>
    private static (List<(OpenTable Table, VoterBallot Person)> Seats, List<OpenTable> Filled) Share(
        IReadOnlyList<(OpenTable Table, int Short)> tables, IReadOnlyList<VoterBallot> people, IPlacementRules rules, IReadOnlySet<PersonId> givesWay)
    {
        // A short table has room, however many are listed at it: STV lists someone whose vote is split at each of their games.
        bool Open(VoterBallot p, (OpenTable Table, int Short) t) => (t.Short > 0 || t.Table.People.Count < t.Table.Offer.MaxPlayers)
            && Plays(p, t.Table) && !rules.Blocks(p.Voter, t.Table.Offer.GameId, t.Table.Offer.Host, t.Table.People);

        // How near each person can get to how heavy they said: they fill a short table only when it is as near as that, unless their wish gives way.
        var nearest = people.Select(p => tables.Where(t => Open(p, t)).Select(t => Distance(p, t.Table)).DefaultIfEmpty().Min()).ToList();

        // Each table's own candidates, those a soft rule prefers there first.
        var candidates = tables.Select(t => people
            .Select((p, i) => (p, i))
            .Where(x => t.Short > 0 && Open(x.p, t) && (givesWay.Contains(x.p.Voter) || Distance(x.p, t.Table) == nearest[x.i]))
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
