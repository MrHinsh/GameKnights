using GameKnights.Seating.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Options;

namespace GameKnights.Seating.TableBuilding.Borda;

/// <summary>Borda's settings. The points per rank are the club's (<see cref="PointsPerRank"/>), shared by every strategy.</summary>
public sealed record BordaSettings;

/// <summary>
/// Borda drafts the tables from the points: each host runs at most one game (their preferred one when
/// it can run, else their best scored); a game runs when its supporters and host reach its minimum
/// players; the best scored run first, up to the organiser's number of games and the night's table limit when set. People are then
/// seated in rounds: everyone's 1st choice, then 2nd, then 3rd, then a game they ticked OK, while
/// seats last. A choice is seated in the round of the place it holds: a lone 3rd in the 3rd (#113, FR-018). People who will play
/// any game come after all of them: first to fill a game short of players, then wherever there is room (FR-021). A game whose shared supporters end up at other games, leaving it below its minimum,
/// doesn't run and is listed as could not satisfy. Participants with no ballot stay unseated. The
/// organiser changes the draft by hand.
/// </summary>
public sealed class Borda : ITableBuildingStrategy
{
    public string Name => "Borda";

    public OptionDescription Description { get; } = new(
        "Borda",
        "Runs the games with the most points (3, 2 and 1 for 1st to 3rd, 0.5 for OK by default), then seats people by 1st choice, 2nd, 3rd and OK in rounds.",
        []);

    public Type SettingsType => typeof(BordaSettings);

    public string PlainName => "Points (Borda)";

    public string Plainly => "Each vote scores points by rank, and people are seated round by round, first choices first.";

    public TableProposal Propose(TableBuildingInput input) => AnyGameSeats.KeepingSeats(input, Propose);

    private static TableProposal Propose(TableBuildingInput input, IReadOnlySet<PersonId> givesWay)
    {
        // Supporters can be shared: someone who backs two games sits at one. A game that ends up below its
        // minimum doesn't run (FR-021); the lowest scored such game is dropped and the seats are drawn again,
        // and the organiser is told why it was dropped (FR-045).
        var dropped = new HashSet<Guid>();
        var couldNot = new List<string>();
        while (true)
        {
            var (tables, warnings) = Seat(input, GamesThatRun(input, dropped), givesWay);
            if (tables.LastOrDefault(t => t.People.Count < t.Offer.MinPlayers) is not { } below)
            {
                return new TableProposal(tables.Select(t => t.ToDto()).ToList(), [.. couldNot, .. warnings]);
            }

            dropped.Add(below.Offer.OfferId);
            couldNot.Add($"{WarningText.Game(below.Offer.GameId)} (hosted by {WarningText.Person(below.Offer.Host)}) doesn't run: its supporters are seated at games with more points, so it can't reach its minimum of {below.Offer.MinPlayers} players.");
        }
    }

    private static (List<Seats> Tables, List<string> Warnings) Seat(TableBuildingInput input, IReadOnlyList<HostOfferDto> games, IReadOnlySet<PersonId> givesWay)
    {
        var tables = games.Select((o, i) => new Seats(i + 1, o)).ToList();
        var hosts = games.Select(o => o.Host).ToHashSet();
        var seated = new HashSet<PersonId>(hosts);
        var ballots = input.Ballots.ToDictionary(b => b.Voter);
        var voters = input.Participants.Distinct().Where(p => !hosts.Contains(p) && ballots.ContainsKey(p)).ToList();

        var rules = input.PlacementRules;
        var blocked = new List<(PersonId Person, string Text)>();

        // Rounds: 1st choices, 2nd, 3rd, then OK. In each round the soft placement rules, in the
        // organiser's order, go first for a contested seat (FR-045); a seat a hard rule blocks is skipped.
        for (var place = 0; place < 3; place++)
        {
            foreach (var p in BySoftRules(voters.Where(p => !seated.Contains(p) && ballots[p].Choices.Any(c => c.Place == place)), p => ballots[p].Ranks[place], tables, rules))
            {
                if (TrySeat(tables, ballots[p].Ranks[place], p, rules, blocked))
                {
                    seated.Add(p);
                }
            }
        }

        // The OK round: the soft rules go first for a contested seat here too (FR-045), and each person
        // tries the OK game their soft rules prefer most first.
        int Best(PersonId p, GameId g) =>
            tables.Where(t => t.Offer.GameId == g).Select(t => rules.Preference(p, g, t.Offer.Host, t.People)).DefaultIfEmpty(0).Max();
        var okRound = voters.Where(p => !seated.Contains(p)).Select((p, i) => (p, i))
            .OrderByDescending(x => ballots[x.p].Ok.Select(g => Best(x.p, g)).DefaultIfEmpty(0).Max())
            .ThenBy(x => x.i)
            .Select(x => x.p)
            .ToList();
        foreach (var p in okRound)
        {
            var oks = ballots[p].Ok.Select((g, i) => (g, i)).OrderByDescending(x => Best(p, x.g)).ThenBy(x => x.i).Select(x => x.g);
            if (oks.Any(g => TrySeat(tables, g, p, rules, blocked)))
            {
                seated.Add(p);
            }
        }

        // Everyone with picks is seated where they can be; people on any game fill what is short, then what has room (FR-021).
        var kept = AnyGameSeats.Seat(tables.Select(t => new OpenTable(t.Offer, t.People)).ToList(), AnyGameSeats.People(voters, ballots), rules, givesWay);

        // What the strategy could not satisfy: people a hard rule kept from a seat they wanted and who stayed unseated.
        var warnings = blocked.Where(b => !seated.Contains(b.Person)).Select(b => b.Text).Concat(kept).Distinct().ToList();
        return (tables, warnings);
    }

    /// <summary>The offers that run, best scored first.</summary>
    public static IReadOnlyList<HostOfferDto> GamesThatRun(TableBuildingInput input) => GamesThatRun(input, new HashSet<Guid>());

    private static List<HostOfferDto> GamesThatRun(TableBuildingInput input, HashSet<Guid> dropped)
    {
        var points = input.Offers.Select(o => o.GameId).Distinct().ToDictionary(g => g, g => input.Points.For(g, input.Ballots));
        // People on any game add no points, but may be the players a game is short of (FR-021); a game they can't fill after
        // all is dropped like any other when its seats are drawn.
        var coming = input.Participants.ToHashSet();
        int Supporters(HostOfferDto o) => input.Ballots.Count(b => b.Voter != o.Host
            && (b.Supports(o.GameId) || (b.AnyGame && coming.Contains(b.Voter) && b.No?.Contains(o.GameId) != true)));
        bool CanRun(HostOfferDto o) => !dropped.Contains(o.OfferId) && points[o.GameId] > 0 && Supporters(o) + 1 >= o.MinPlayers;

        // Each host's offer: preferred first when it can run, else the best scored.
        var perHost = input.Offers
            .Where(CanRun)
            .GroupBy(o => o.Host)
            .Select(g => g.OrderByDescending(o => o.Preferred).ThenByDescending(o => points[o.GameId]).ThenBy(o => o.OfferId).First())
            .OrderByDescending(o => points[o.GameId])
            .ThenBy(o => o.GameId.Value)
            .ThenBy(o => o.Host.Value)
            .ToList();

        // Two hosts of one game both run only if supporters fill both tables' minimums.
        var running = new List<HostOfferDto>();
        foreach (var o in perHost)
        {
            var needed = running.Where(r => r.GameId == o.GameId).Sum(r => r.MinPlayers - 1) + o.MinPlayers - 1;
            if (needed <= Supporters(o))
            {
                running.Add(o);
            }
        }

        return input.MostGames is int most ? running.Take(most).ToList() : running;
    }

    private static bool TrySeat(List<Seats> tables, GameId game, PersonId person, IPlacementRules rules, List<(PersonId Person, string Text)> blocked)
    {
        var open = tables.Where(t => t.Offer.GameId == game && t.People.Count < t.Offer.MaxPlayers).ToList();
        var table = open
            .Where(t => !rules.Blocks(person, game, t.Offer.Host, t.People))
            .OrderByDescending(t => rules.Preference(person, game, t.Offer.Host, t.People))
            .FirstOrDefault();
        if (table is null && open.Count > 0)
        {
            foreach (var r in rules.Check(person, game, open[0].Offer.Host, open[0].People).Where(r => r is { Kind: PlacementRuleKind.Hard, Verdict: PlacementVerdict.Block }))
            {
                blocked.Add((person, $"{WarningText.Person(person)} isn't seated at {WarningText.Game(game)}: {r.Rule}: {r.Reason}"));
            }
        }

        table?.People.Add(person);
        return table is not null;
    }

    /// <summary>A round's people with the soft rules' preferred first (stable otherwise).</summary>
    private static List<PersonId> BySoftRules(IEnumerable<PersonId> people, Func<PersonId, GameId> wants, List<Seats> tables, IPlacementRules rules) =>
        people.Select((p, i) => (p, i))
            .OrderByDescending(x => tables.Where(t => t.Offer.GameId == wants(x.p)).Select(t => rules.Preference(x.p, t.Offer.GameId, t.Offer.Host, t.People)).DefaultIfEmpty(0).Max())
            .ThenBy(x => x.i)
            .Select(x => x.p)
            .ToList();

    private sealed class Seats(int tableNo, HostOfferDto offer)
    {
        public HostOfferDto Offer { get; } = offer;

        public List<PersonId> People { get; } = [offer.Host];

        public TableDto ToDto() => new(tableNo, Offer.GameId, Offer.Host, Offer.MinPlayers, Offer.MaxPlayers, People);
    }
}
