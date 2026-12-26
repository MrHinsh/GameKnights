using GameKnights.Seating.Contracts;
using GameKnights.Seating.TableBuilding.Borda;
using GameKnights.Seating.TableBuilding.ByHand;
using GameKnights.Seating.TableBuilding.Stv;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;
using FsCheck.Xunit;

namespace GameKnights.Tests.Property;

/// <summary>
/// FR-020, T137: table building is repeatable. The same night (offers, ballots, participants) and the same
/// seed give the same tables under Borda and STV, and nobody is seated twice.
/// </summary>
public class TableBuildingProperties
{
    private static readonly GameId[] Games = Enumerable.Range(1, 6).Select(n => new GameId(Guid.Parse($"00000000-0000-0000-0000-{n:D12}"))).ToArray();

    /// <summary>Random but repeatable offers, ballots and participants from a seed.</summary>
    private static TableBuildingInput Night(int seed)
    {
        var random = new Random(seed);
        var hosts = Games.Select((_, i) => new PersonId(Guid.Parse($"00000000-0000-0000-0001-{i:D12}"))).ToArray();
        // #56: some games get a second host (the same game offered twice), and some offers are preferred, so the
        // tie-break rules between offers are exercised (Borda.cs: preferred, points, game, host).
        var offers = Games.Select((g, i) => new HostOfferDto(Guid.Parse($"00000000-0000-0000-0002-{i:D12}"), g, hosts[i], 2, random.Next(2, 6), random.Next(4) == 0)).ToList();
        var seconds = Games.Where(_ => random.Next(3) == 0).Select((g, i) => (Game: g, Host: new PersonId(Guid.Parse($"00000000-0000-0000-0004-{i:D12}")))).ToList();
        offers.AddRange(seconds.Select((s, i) => new HostOfferDto(Guid.Parse($"00000000-0000-0000-0005-{i:D12}"), s.Game, s.Host, 2, random.Next(2, 6), random.Next(4) == 0)));
        hosts = [.. hosts, .. seconds.Select(s => s.Host)];
        var people = Enumerable.Range(0, random.Next(4, 20)).Select(i => new PersonId(Guid.Parse($"00000000-0000-0000-0003-{i:D12}"))).ToList();
        var ballots = people.Select(p =>
        {
            var shuffled = Games.OrderBy(_ => random.Next()).ToArray();
            var ranked = random.Next(0, 4);
            return new VoterBallot(p, shuffled.Take(ranked).ToArray(), shuffled.Skip(ranked).Take(random.Next(0, 3)).ToArray());
        }).ToList();
        return new TableBuildingInput(offers, ballots, [.. hosts, .. people], [], null, new PointsPerRank(), Seed: seed);
    }

    /// <summary>The same kind of night with gaps between choices, "Not for me" marks and some people on any game (#113, FR-018, FR-021).</summary>
    private static TableBuildingInput NightWithGapsAndAnyGame(int seed)
    {
        var night = Night(seed);
        var random = new Random(seed ^ 0x5EED);
        var ballots = night.Ballots.Select(b =>
        {
            var no = Games.Where(g => !b.Supports(g) && random.Next(3) == 0).ToArray();
            return random.Next(3) == 0
                ? new VoterBallot(b.Voter, [], [], No: no, AnyGame: true, PreferredComplexity: random.Next(4) is var c and < 3 ? (PreferredComplexity)c : null)
                : b with { Ranks = b.Ranks.Count is 1 or 2 && random.Next(2) == 0 ? [new GameId(Guid.Empty), .. b.Ranks] : b.Ranks, No = no };
        }).ToList();
        var weights = Games.ToDictionary(g => g, _ => random.Next(8) == 0 ? 0m : random.Next(100, 451) / 100m);
        return night with { Ballots = ballots, Offers = night.Offers.Select(o => o with { MinPlayers = random.Next(2, o.MaxPlayers + 1), Weight = weights[o.GameId] }).ToList() };
    }

    /// <summary>#113, FR-021: nobody on any game is seated at a game they marked Not for me, nobody sits twice and no table is over its most.</summary>
    [Property]
    public bool People_on_any_game_are_seated_once_and_never_at_a_Not_for_me(int seed)
    {
        var night = NightWithGapsAndAnyGame(seed);
        var ballots = night.Ballots.ToDictionary(b => b.Voter);
        return new ITableBuildingStrategy[] { new Borda(), new Stv() }.Select(s => s.Propose(night)).All(p =>
        {
            var seats = p.Tables.SelectMany(t => t.Seats).ToList();
            return seats.Count == seats.Distinct().Count()
                && p.Tables.All(t => t.Seats.Count <= t.MaxPlayers && t.Seats.Where(x => x != t.Host).All(x => ballots[x].AnyGame ? !ballots[x].No!.Contains(t.GameId) : ballots[x].Supports(t.GameId)));
        });
    }

    /// <summary>
    /// #113, FR-027: nobody who said how heavy sits further from it than a table with room, unless the table they sit at needs them
    /// to run, nor is left without a seat while one has room.
    /// </summary>
    [Property(MaxTest = 5000)]
    public bool Nobody_who_said_how_heavy_sits_further_from_it_than_a_table_with_room(int seed)
    {
        var night = NightWithGapsAndAnyGame(seed);
        var weights = night.Offers.GroupBy(o => o.GameId).ToDictionary(g => g.Key, g => g.First().Weight);
        return new ITableBuildingStrategy[] { new Borda(), new Stv() }.Select(s => s.Propose(night)).All(p =>
            night.Ballots.Where(b => b.AnyGame).All(b =>
            {
                var room = p.Tables.Where(t => t.Seats.Count < t.MaxPlayers && !b.No!.Contains(t.GameId)).ToList();
                return p.Tables.FirstOrDefault(t => t.Seats.Contains(b.Voter)) is { } seat
                    ? seat.Seats.Count <= seat.MinPlayers || room.All(t => ComplexityDistance.Between(b.PreferredComplexity, weights[t.GameId]).CompareTo(ComplexityDistance.Between(b.PreferredComplexity, weights[seat.GameId])) >= 0)
                    : room.Count == 0;
            }));
    }

    /// <summary>
    /// #113, FR-027: for the same night, saying how heavy never leaves more people on any game without a seat than saying nothing.
    /// Nor is any of them left without one while a table they may sit at has room. Checked over many nights, as only a crowded one shows it.
    /// </summary>
    [Fact]
    public void Saying_how_heavy_never_costs_anyone_on_any_game_a_seat()
    {
        var wrong = new List<string>();
        for (var seed = 0; seed < 6000; seed++)
        {
            // Every other night has hard placement rules too.
            var night = NightWithGapsAndAnyGame(seed);
            night = seed % 2 == 0 ? night : night with { Rules = new HardRules(night, seed) };
            var any = night.Ballots.Where(b => b.AnyGame).Select(b => b.Voter).ToHashSet();
            var silent = night with { Ballots = [.. night.Ballots.Select(b => b with { PreferredComplexity = null })] };
            foreach (var strategy in new ITableBuildingStrategy[] { new Borda(), new Stv() })
            {
                int Seated(TableProposal p) => p.Tables.SelectMany(t => t.Seats).Count(any.Contains);
                var built = strategy.Propose(night);
                foreach (var left in night.Ballots.Where(b => b.AnyGame && !built.Tables.Any(t => t.Seats.Contains(b.Voter))))
                {
                    if (built.Tables.Any(t => t.Seats.Count < t.MaxPlayers && !left.No!.Contains(t.GameId) && (night.Rules?.Check(left.Voter, t.GameId, t.Host, t.Seats).Count ?? 0) == 0))
                    {
                        wrong.Add($"{strategy.Name} {seed}: someone has no seat though a table has room for them");
                    }
                }

                var (said, nothing) = (Seated(built), Seated(strategy.Propose(silent)));
                if (said < nothing)
                {
                    wrong.Add($"{strategy.Name} {seed}: {said} seated, {nothing} without a wish");
                }
            }
        }

        Assert.True(wrong.Count == 0, $"{wrong.Count}: {string.Join("; ", wrong.Take(12))}");
    }

    /// <summary>Some people kept apart, and some kept off games of 3 or more unless they are on any game and said heavy, as the policies do.</summary>
    private sealed class HardRules : IPlacementRules
    {
        private readonly HashSet<(PersonId, PersonId)> _apart = [];
        private readonly HashSet<PersonId> _lighter;
        private readonly Dictionary<GameId, decimal> _weights;

        public HardRules(TableBuildingInput night, int seed)
        {
            var random = new Random(seed ^ 0x0A9A27);
            var people = night.Ballots.Select(b => b.Voter).ToList();
            foreach (var (a, b) in people.Zip(people.Skip(1)).Where(_ => random.Next(3) == 0).ToList())
            {
                _apart.Add((a, b));
                _apart.Add((b, a));
            }

            _lighter = [.. night.Ballots.Where(b => random.Next(4) == 0 && b.PreferredComplexity != PreferredComplexity.Heavy).Select(b => b.Voter)];
            _weights = night.Offers.GroupBy(o => o.GameId).ToDictionary(g => g.Key, g => g.First().Weight);
        }

        public IReadOnlyList<PlacementResult> Check(PersonId person, GameId game, PersonId host, IReadOnlyList<PersonId> seated) =>
            (_lighter.Contains(person) && _weights[game] >= 3) || seated.Any(s => _apart.Contains((person, s)))
                ? [new("Rule", PlacementRuleKind.Hard, PlacementVerdict.Block, "Why", "Why")] : [];

        public int Preference(PersonId person, GameId game, PersonId host, IReadOnlyList<PersonId> seated) => 0;
    }

    /// <summary>#113, FR-021: someone with picks is never left out for someone on any game: a table one of them wanted has room only when no such person waits.</summary>
    [Property]
    public bool Borda_leaves_nobody_with_picks_out_for_someone_on_any_game(int seed)
    {
        var night = NightWithGapsAndAnyGame(seed);
        var tables = new Borda().Propose(night).Tables;
        var sat = tables.SelectMany(t => t.Seats).ToHashSet();
        var any = night.Ballots.Where(b => b.AnyGame).Select(b => b.Voter).ToHashSet();
        return night.Ballots.Where(b => !b.AnyGame && !sat.Contains(b.Voter))
            .All(b => tables.Where(t => b.Supports(t.GameId)).All(t => !t.Seats.Any(any.Contains)));
    }

    /// <summary>#113, FR-020: the same night gives the same tables with gaps and any game too, whatever order the ballots come in.</summary>
    [Property]
    public bool Nights_with_gaps_and_any_game_are_repeatable(int seed)
    {
        var night = NightWithGapsAndAnyGame(seed);
        var reordered = night with { Ballots = night.Ballots.Reverse().ToList(), Offers = night.Offers.Reverse().ToList() };
        return Text(new Borda().Propose(night)) == Text(new Borda().Propose(reordered))
            && Text(new Stv().Propose(night)) == Text(new Stv().Propose(Shuffled(night, seed)));
    }

    /// <summary>#113, FR-021: any game adds no points, so it changes no game's score.</summary>
    [Property]
    public bool Any_game_adds_no_points(int seed)
    {
        var night = NightWithGapsAndAnyGame(seed);
        return Games.All(g => night.Points.For(g, night.Ballots) == night.Points.For(g, night.Ballots.Where(b => !b.AnyGame)));
    }

    private static string Text(TableProposal p) =>
        string.Join(";", p.Tables.OrderBy(t => t.TableNo).Select(t => $"{t.TableNo}:{t.GameId}:{t.Host}:{string.Join(",", t.Seats)}"));

    [Property]
    public bool Borda_gives_the_same_tables_for_the_same_night_and_seed(int seed) =>
        Text(new Borda().Propose(Night(seed))) == Text(new Borda().Propose(Night(seed)));

    [Property]
    public bool Stv_gives_the_same_tables_for_the_same_night_and_seed(int seed) =>
        Text(new Stv().Propose(Night(seed))) == Text(new Stv().Propose(Night(seed)));

    [Property]
    public bool Nobody_is_seated_twice(int seed)
    {
        foreach (var proposal in new[] { new Borda().Propose(Night(seed)), new Stv().Propose(Night(seed)) })
        {
            var seated = proposal.Tables.SelectMany(t => t.Seats).ToList();
            if (seated.Count != seated.Distinct().Count())
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>The same night with its ballots and participants in another order.</summary>
    private static TableBuildingInput Shuffled(TableBuildingInput night, int seed)
    {
        var random = new Random(~seed);
        return night with
        {
            Ballots = night.Ballots.OrderBy(_ => random.Next()).ToList(),
            Participants = night.Participants.OrderBy(_ => random.Next()).ToList(),
        };
    }

    [Property]
    public bool Stv_with_OK_marks_gives_the_same_tables_whatever_the_ballot_order(int seed) =>
        Text(new Stv().Propose(Night(seed))) == Text(new Stv().Propose(Shuffled(Night(seed), seed)));

    /// <summary>
    /// #56, FR-004: the same ballots always give the same tables (rules.md), so the order the ballots and the offers
    /// arrive in does not matter. Participants keep their registration order: Borda seats people in that order within a
    /// round (Borda.cs), so it is part of the input, not an accident of arrival.
    /// </summary>
    [Property]
    public bool Borda_gives_the_same_tables_whatever_order_ballots_and_offers_arrive(int seed)
    {
        var night = Night(seed);
        var random = new Random(~seed);
        var reordered = night with
        {
            Ballots = night.Ballots.OrderBy(_ => random.Next()).ToList(),
            Offers = night.Offers.OrderBy(_ => random.Next()).ToList(),
        };
        return Text(new Borda().Propose(night)) == Text(new Borda().Propose(reordered));
    }

    /// <summary>
    /// The order property means something only if the generated nights have ties for the tie-break to settle: two
    /// games on equal points, a game offered by two hosts, a preferred offer. Fails if the generator stops making them.
    /// </summary>
    [Fact]
    public void Generated_nights_include_tied_points_games_offered_twice_and_preferred_offers()
    {
        var points = new PointsPerRank();
        int tied = 0, twice = 0, preferred = 0;
        for (var seed = 0; seed < 200; seed++)
        {
            var night = Night(seed);
            var score = night.Ballots
                .SelectMany(b => b.Ranks.Select((g, i) => (g, p: points.ForRank(i))).Concat(b.Ok.Select(g => (g, p: points.Ok))))
                .GroupBy(x => x.g).Select(g => g.Sum(x => x.p)).Where(p => p > 0).ToList();
            tied += score.Count != score.Distinct().Count() ? 1 : 0;
            twice += night.Offers.GroupBy(o => o.GameId).Any(g => g.Count() > 1) ? 1 : 0;
            preferred += night.Offers.Any(o => o.Preferred) ? 1 : 0;
        }

        TestContext.Current.TestOutputHelper?.WriteLine($"Of 200 generated nights: {tied} had tied points, {twice} a game offered twice, {preferred} a preferred offer.");
        Assert.True(tied > 20, $"only {tied} of 200 nights had tied points");
        Assert.True(twice > 20, $"only {twice} of 200 nights had a game offered twice");
        Assert.True(preferred > 20, $"only {preferred} of 200 nights had a preferred offer");
    }

    /// <summary>Every table building strategy the host registers; <see cref="Strategies_are_the_ones_the_host_registers"/> keeps it complete.</summary>
    private static readonly ITableBuildingStrategy[] Strategies = [new ByHand(), new Borda(), new Stv()];

    /// <summary>#56, FR-005: a strategy registered in the host but missing here would go unchecked, so the lists must match.</summary>
    [Fact]
    public void Strategies_are_the_ones_the_host_registers()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "src", "Hosts", "GameKnights.Host", "Program.cs"))) { dir = dir.Parent; }
        Assert.NotNull(dir);
        var program = File.ReadAllText(Path.Combine(dir.FullName, "src", "Hosts", "GameKnights.Host", "Program.cs"));
        var registered = System.Text.RegularExpressions.Regex.Matches(program, @"AddSingleton<ITableBuildingStrategy,\s*(?:[\w.]+\.)?(\w+)>")
            .Select(m => m.Groups[1].Value).Order().ToList();
        Assert.NotEmpty(registered);
        Assert.Equal(registered, Strategies.Select(s => s.GetType().Name).Order().ToList());
    }

    /// <summary>
    /// #56, FR-005: no strategy proposes a table with more seats than its maximum. Over whatever tables each strategy
    /// proposes: by hand proposes none today, so it holds for it trivially and bites if it ever proposes.
    /// </summary>
    [Property]
    public bool No_strategy_seats_more_than_a_table_takes(int seed) =>
        Strategies
            .All(s => s.Propose(Night(seed)).Tables.All(t => t.Seats.Count <= t.MaxPlayers));

    [Property]
    public bool Stv_seats_a_voter_only_at_a_game_they_ranked_or_ticked_OK(int seed)
    {
        var night = Night(seed);
        var ballots = night.Ballots.ToDictionary(b => b.Voter);
        return new Stv().Propose(night).Tables.All(t => t.Seats.All(p => p == t.Host || ballots[p].Supports(t.GameId)));
    }
}
