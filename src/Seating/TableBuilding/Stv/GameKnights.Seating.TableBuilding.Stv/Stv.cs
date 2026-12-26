using GameKnights.Seating.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Options;

namespace GameKnights.Seating.TableBuilding.Stv;

/// <summary>STV's settings. It has none of its own: the quota is each table's seat limit.</summary>
public sealed record StvSettings;

/// <summary>
/// Single transferable vote as table building (FR-019b, T143, T281). Each host's offer is its own table and
/// its quota is its seat limit, the host's maximum players. Each voter backs their highest-ranked game
/// still in the running. A voter's OK marks are an equal last choice: once all their ranked games are out,
/// their vote is split equally across their OK games still running. The split is for counting only; seats
/// go to whole people, and nobody is seated twice. A table whose backing fills its seats is elected: the
/// host stays, then those who ranked it higher (OK backers come last), then those with no other choice
/// left, then those the soft policies prefer, then a seeded draw; a host's other offer gives way to their
/// preferred one while that can still run; the rest move on, as whole people, to their next choice. When
/// no table fills, the weakest is dropped (a tie goes to the seeded draw), until the games left all reach
/// their minimum players and are no more than the number of games to run. A vote goes to the choices in order;
/// where who ranked a game higher matters, it is the place the choice holds (#113, FR-018). People who will play
/// any game (FR-021) are no part of the count: a table short of players that they can fill is not dropped, and
/// once everyone with picks is seated they fill the short tables, then take the seats left.
/// Voters with no game left, and people who didn't vote, stay unseated. The same ballots and seed give the same tables, whatever order
/// the ballots come in (FR-020).
/// </summary>
public sealed class Stv : ITableBuildingStrategy
{
    public string Name => "Stv";

    public OptionDescription Description { get; } = new(
        "STV",
        "Each table takes as many people as it seats: everyone backs their highest choice still running, then their OK games shared equally, full tables pass their surplus on as whole people, and the weakest game drops out until the rest can run.",
        []);

    public Type SettingsType => typeof(StvSettings);

    public string PlainName => "Runoff (STV)";

    public string Plainly => "Games with too few votes drop out and their voters move to their next choice, then to their OK games, until every table is full.";

    /// <summary>STV counts OK marks as an equal last choice but never reads no marks (FR-016b, T281).</summary>
    public bool UsesOkMarks => true;

    /// <summary>A night that starts as STV hides the no mark (FR-016b).</summary>
    public bool UsesNoMarks => false;

    /// <summary>In a fixed order of people, so whose wish for how heavy is kept doesn't depend on the order they came in.</summary>
    public TableProposal Propose(TableBuildingInput input) =>
        AnyGameSeats.KeepingSeats(input with { Participants = [.. input.Participants.OrderBy(p => p.Value)] }, Propose);

    private static TableProposal Propose(TableBuildingInput input, IReadOnlySet<PersonId> givesWay)
    {
        // A table counted on people on any game that a placement rule then kept apart: it can't run, so the count is run
        // again without it. With nobody on any game nothing is ever left out here.
        var without = new HashSet<Guid>();
        while (true)
        {
            var (proposal, unfilled) = RunCount(input with { Offers = input.Offers.Where(o => !without.Contains(o.OfferId)).ToList() }, givesWay);
            if (unfilled is null)
            {
                return proposal;
            }

            without.Add(unfilled.OfferId);
        }
    }

    private static (TableProposal Proposal, HostOfferDto? Unfilled) RunCount(TableBuildingInput input, IReadOnlySet<PersonId> givesWay)
    {
        var rng = new Random(input.Seed);
        var notes = new List<string>();
        if (input.MaxRanks is int ranks && ranks <= 3)
        {
            notes.Add($"STV with {ranks} ranks or fewer will likely leave many people unseated. Raise the number of ranks for nights that use STV.");
        }

        var open = input.Offers.OrderBy(o => o.OfferId).ToList();
        var elected = new List<(HostOfferDto Offer, List<PersonId> People)>();
        var ballots = input.Ballots.GroupBy(b => b.Voter).OrderBy(g => g.Key.Value).ToDictionary(g => g.Key, g => g.First());
        // A fixed order, so the count doesn't depend on the order the ballots came in.
        var participants = input.Participants.Distinct().Where(ballots.ContainsKey).OrderBy(p => p.Value).ToList();
        var count = new Count();
        var blocked = new Dictionary<(PersonId Person, GameId Game), List<string>>();
        var anyGame = AnyGameSeats.People(participants, ballots);
        var filling = false; // whether the tables left run only because people on any game fill them

        for (var guard = 0; guard < 10_000; guard++)
        {
            var hosting = open.Concat(elected.Select(e => e.Offer)).Select(o => o.Host).ToHashSet();
            var seated = elected.SelectMany(e => e.People).ToHashSet();
            count = new Count(open);
            var voters = participants.Where(p => !hosting.Contains(p) && !seated.Contains(p)).ToList();
            var splitters = new List<(PersonId Person, List<HostOfferDto> Tables)>();
            foreach (var p in voters)
            {
                var table = ballots[p].Ranks.Select(g => Open(p, g)).FirstOrDefault(o => o is not null);
                if (table is not null)
                {
                    count.Add(table, p, 1);
                    continue;
                }

                // All their ranked games are out: their OK games still running share their vote equally (T281).
                var oks = ballots[p].Ok.Where(g => ballots[p].PlaceOf(g) is null).Distinct().Select(g => Open(p, g)).OfType<HostOfferDto>().Distinct().ToList();
                if (oks.Count > 0)
                {
                    splitters.Add((p, oks));
                }
            }

            count.Split(splitters);

            // The game's least backed table that no hard rule blocks for the person; a block is kept to explain an unseated person (FR-019b).
            HostOfferDto? Open(PersonId p, GameId g)
            {
                var tables = open.Where(o => o.GameId == g).ToList();
                var allowed = tables.Where(o => !input.PlacementRules.Blocks(p, o.GameId, o.Host, count.People(o))).OrderBy(o => count.People(o).Count).ThenBy(o => o.OfferId).FirstOrDefault();
                if (allowed is null && tables.Count > 0)
                {
                    blocked[(p, g)] = input.PlacementRules.Check(p, g, tables[0].Host, count.People(tables[0]))
                        .Where(r => r is { Kind: PlacementRuleKind.Hard, Verdict: PlacementVerdict.Block })
                        .Select(r => $"{r.Rule}: {r.Reason}")
                        .ToList();
                }

                return allowed;
            }

            // Full tables are elected; their surplus moves on next round.
            var full = open.Where(o => count.Reaches(o, Seats(o))).OrderByDescending(count.Weight).ThenBy(o => o.OfferId).ToList();
            // A host's offer that isn't their preferred one never fills ahead of the preferred one while that
            // can still reach its minimum: it drops out and its backers move on (FR-021).
            var giveWay = full.FirstOrDefault(o => !o.Preferred && open.Any(x => x != o && x.Host == o.Host && x.Preferred && count.Reaches(x, x.MinPlayers - 1)));
            if (giveWay is not null)
            {
                open.Remove(giveWay);
                continue;
            }

            if (full.Count > 0)
            {
                // Nobody takes two seats: a split backer seated at one table this round no longer counts for another,
                // and a table that falls short without them waits for the next round.
                var taken = new HashSet<PersonId>();
                foreach (var o in full.Where(open.Contains).ToList())
                {
                    var left = count.People(o).Where(p => !taken.Contains(p)).ToList();
                    if (taken.Count > 0 && !count.Reaches(o, Seats(o), left))
                    {
                        continue;
                    }

                    var stay = Stayers(o, left, open, ballots, input.PlacementRules, rng, notes);
                    taken.UnionWith(stay);
                    elected.Add((o, stay));
                    open.Remove(o);
                    open.RemoveAll(x => x.Host == o.Host); // a host runs one game
                }

                continue;
            }

            // A host with two offers still open keeps the preferred, else the better backed.
            var twice = open.GroupBy(o => o.Host).FirstOrDefault(g => g.Count() > 1);
            if (twice is not null)
            {
                open.Remove(twice.OrderBy(o => o.Preferred).ThenBy(count.Weight).ThenByDescending(o => o.OfferId).First());
                continue;
            }

            var most = input.MostGames;
            var fewEnough = most is null || open.Count + elected.Count <= most;
            var allReachMinimum = open.All(o => count.Reaches(o, o.MinPlayers - 1));
            if (open.Count == 0 || (allReachMinimum && fewEnough))
            {
                break;
            }

            // Before a short table is dropped, people on any game may bring it up to its fewest players (FR-021), the best
            // backed first; a table they can fill is not the one to drop.
            var candidates = open;
            if (fewEnough && anyGame.Count > 0)
            {
                var filled = AnyGameSeats.Fillable(
                    open.Select(o => (Table: new OpenTable(o, [o.Host, .. count.People(o)]), Short: count.Short(o, o.MinPlayers - 1)))
                        .OrderByDescending(t => count.Weight(t.Table.Offer)).ThenBy(t => t.Table.Offer.OfferId).ToList(),
                    anyGame.Where(b => !hosting.Contains(b.Voter)).ToList(), input.PlacementRules, givesWay);
                if (open.All(o => filled.Contains(o) || count.Reaches(o, o.MinPlayers - 1)))
                {
                    filling = true;
                    break;
                }

                candidates = open.Where(o => !filled.Contains(o)).ToList();
            }

            var fewest = candidates.Min(count.Weight);
            var weakest = candidates.Where(o => count.Weight(o) == fewest).ToList();
            var drop = weakest.Count == 1 ? weakest[0] : weakest[rng.Next(weakest.Count)];
            if (weakest.Count > 1)
            {
                notes.Add($"Draw (seed {input.Seed}): {weakest.Count} games tied with fewest backers; one dropped by lot.");
            }

            open.Remove(drop);
        }

        var running = elected
            .Concat(open.OrderByDescending(count.Weight).ThenBy(o => o.OfferId).Select(o => (Offer: o, People: count.Whole(o))))
            .Take(input.MostGames ?? int.MaxValue)
            .ToList();

        // A split backer still waiting takes one seat, at the emptiest of their OK tables that has room.
        var final = running.Select(t => (t.Offer, People: t.People.ToList())).ToList();
        var placed = final.SelectMany(t => t.People).ToHashSet();
        foreach (var p in count.Splitters.Where(p => !placed.Contains(p)))
        {
            var seat = final
                .Where(t => elected.All(e => e.Offer != t.Offer) && count.People(t.Offer).Contains(p) && t.People.Count < Seats(t.Offer))
                .OrderBy(t => t.People.Count).ThenBy(t => t.Offer.OfferId)
                .Select(t => t.People)
                .FirstOrDefault();
            if (seat is not null)
            {
                seat.Add(p);
                placed.Add(p);
            }
        }

        // Everyone with picks is seated where they can be; people on any game fill what is short, then what has room (FR-021).
        var seats = final.Select(t => new OpenTable(t.Offer, [t.Offer.Host, .. t.People])).ToList();
        var runningHosts = seats.Select(t => t.Offer.Host).ToHashSet();
        var kept = AnyGameSeats.Seat(seats, anyGame.Where(b => !runningHosts.Contains(b.Voter)).ToList(), input.PlacementRules, givesWay);
        if (filling && seats.LastOrDefault(t => t.Short > 0) is { } unfilled)
        {
            return (new TableProposal([]), unfilled.Offer);
        }

        var tables = seats
            .Select((t, i) => new TableDto(i + 1, t.Offer.GameId, t.Offer.Host, t.Offer.MinPlayers, t.Offer.MaxPlayers, t.People))
            .ToList();

        // For each person left unseated, the hard rule that kept them from a game they ranked, and its reason (FR-019b, FR-045).
        var sat = tables.SelectMany(t => t.Seats).ToHashSet();
        notes.AddRange(blocked
            .Where(b => !sat.Contains(b.Key.Person))
            .OrderBy(b => participants.IndexOf(b.Key.Person))
            .ThenBy(b => ballots[b.Key.Person].PlaceOf(b.Key.Game) ?? int.MaxValue)
            .SelectMany(b => b.Value.Select(rule => $"{WarningText.Person(b.Key.Person)} isn't seated at {WarningText.Game(b.Key.Game)}: {rule}"))
            .Distinct());
        notes.AddRange(kept);
        return (new TableProposal(tables, notes), null);
    }

    /// <summary>The seats a table has for its backers: the seat limit, less the host.</summary>
    private static int Seats(HostOfferDto o) => Math.Max(o.MaxPlayers - 1, 0);

    /// <summary>
    /// Who keeps a seat at a full table: ranked it higher (OK backers last), then no other choice left, then the
    /// soft policies in the organiser's order (FR-019b, FR-045), then a seeded draw.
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
            if (b.PlaceOf(table.GameId) is not { } place)
            {
                return b.Ok.Any(g => g != table.GameId && open.Any(o => o != table && o.GameId == g));
            }

            return b.Ranks.Skip(place + 1).Concat(b.Ok).Any(g => open.Any(o => o != table && o.GameId == g));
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

    /// <summary>
    /// One round's count. Every share is a whole number of units, a unit being one part in the lowest common
    /// multiple of the splits, so the sums are exact and don't depend on the order they're added in.
    /// </summary>
    private sealed class Count
    {
        private readonly Dictionary<HostOfferDto, List<PersonId>> _people = [];
        private readonly Dictionary<HostOfferDto, List<PersonId>> _whole = [];
        private readonly Dictionary<(HostOfferDto, PersonId), long> _share = [];
        private readonly List<(PersonId Person, List<HostOfferDto> Tables)> _splits = [];
        private long _unit = 1;

        public Count(IEnumerable<HostOfferDto>? open = null)
        {
            foreach (var o in open ?? [])
            {
                _people[o] = [];
                _whole[o] = [];
            }
        }

        /// <summary>Those whose vote is split across their OK games this round.</summary>
        public IEnumerable<PersonId> Splitters => _splits.Select(s => s.Person);

        public void Add(HostOfferDto table, PersonId person, long parts)
        {
            _people[table].Add(person);
            _whole[table].Add(person);
            _share[(table, person)] = parts;
        }

        /// <summary>Each split voter gives each of their k tables 1/k of a vote.</summary>
        public void Split(List<(PersonId Person, List<HostOfferDto> Tables)> splits)
        {
            _splits.AddRange(splits);
            _unit = splits.Select(s => (long)s.Tables.Count).Distinct().Aggregate(1L, (a, k) => checked(a / Gcd(a, k) * k));
            foreach (var key in _share.Keys.ToList())
            {
                _share[key] *= _unit;
            }

            foreach (var (person, tables) in splits)
            {
                foreach (var t in tables)
                {
                    _people[t].Add(person);
                    _share[(t, person)] = _unit / tables.Count;
                }
            }
        }

        /// <summary>Everyone backing the table, whole or in part.</summary>
        public List<PersonId> People(HostOfferDto table) => _people.TryGetValue(table, out var p) ? p : [];

        /// <summary>Those backing the table with their whole vote.</summary>
        public List<PersonId> Whole(HostOfferDto table) => _whole.TryGetValue(table, out var p) ? p : [];

        public long Weight(HostOfferDto table) => People(table).Sum(p => _share[(table, p)]);

        /// <summary>How many whole people more the table needs for its backing to reach the given number of votes.</summary>
        public int Short(HostOfferDto table, int votes) =>
            (int)Math.Max((checked(votes * _unit) - Weight(table) + _unit - 1) / _unit, 0);

        /// <summary>Whether the table's backing (or that of the given backers) reaches the given number of votes.</summary>
        public bool Reaches(HostOfferDto table, int votes, IEnumerable<PersonId>? backers = null) =>
            (backers ?? People(table)).Sum(p => _share[(table, p)]) >= checked(votes * _unit);

        private static long Gcd(long a, long b) => b == 0 ? a : Gcd(b, a % b);
    }
}
