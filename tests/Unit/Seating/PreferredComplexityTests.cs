using GameKnights.Seating.Contracts;
using GameKnights.Seating.PlacementRules.KeepApart;
using GameKnights.Seating.PlacementRules.NewcomersOffHeavyGames;
using GameKnights.Seating.TableBuilding.Borda;
using GameKnights.Seating.TableBuilding.Stv;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;

namespace GameKnights.Tests.Unit.Seating;

/// <summary>
/// #113, FR-027: someone on any game who said light, medium or heavy sits at a game of that weight when one has room, else the
/// closest; under Borda and under STV.
/// </summary>
public class PreferredComplexityTests
{
    private static readonly PersonId Ann = PersonId.New(), Ben = PersonId.New();

    /// <summary>A game with its weight and players: its host and the people who ranked it (one, unless it says), and room for the rest.</summary>
    private sealed record Offered(decimal Weight, int Min = 2, int Max = 4, int Ranked = 1)
    {
        public GameId Game { get; } = GameId.New();
        public PersonId Host { get; } = PersonId.New();
        public IReadOnlyList<PersonId> Fans { get; } = [.. Enumerable.Range(0, Ranked).Select(_ => PersonId.New())];
    }

    private static readonly ITableBuildingStrategy[] Strategies = [new Borda(), new Stv()];

    private static VoterBallot Any(PersonId who, PreferredComplexity? heavy, params GameId[] no) => new(who, [], [], No: no, AnyGame: true, PreferredComplexity: heavy);

    private static TableProposal Build(ITableBuildingStrategy strategy, IReadOnlyList<Offered> games, params VoterBallot[] any) => Build(strategy, games, null, any);

    private static TableProposal Build(ITableBuildingStrategy strategy, IReadOnlyList<Offered> games, IPlacementRules? rules, VoterBallot[] any) => strategy.Propose(new(
        [.. games.Select(g => new HostOfferDto(Guid.NewGuid(), g.Game, g.Host, g.Min, g.Max, false, g.Weight))],
        [.. any, .. games.SelectMany(g => g.Fans.Select(f => new VoterBallot(f, [g.Game], [])))],
        [.. any.Select(b => b.Voter), .. games.SelectMany(g => g.Fans.Prepend(g.Host))],
        [], null, new PointsPerRank(), Rules: rules));

    /// <summary>The weight of the game the person sits at under each strategy, which agree; null when they have no seat.</summary>
    private static decimal? SeatedAt(PersonId who, IReadOnlyList<Offered> games, params VoterBallot[] any)
    {
        var at = Strategies.Select(s => Build(s, games, any).Tables.SingleOrDefault(t => t.Seats.Contains(who)))
            .Select(t => t is null ? (decimal?)null : games.Single(g => g.Game == t.GameId).Weight).Distinct();
        Assert.True(at.Count() == 1, $"Borda then STV: {string.Join(", ", at.Select(w => w?.ToString() ?? "no seat"))}");
        return at.Single();
    }

    [Fact]
    public void Someone_without_a_seat_gets_the_one_beside_a_person_they_are_kept_apart_from_who_moves_nearer()
    {
        // Ann said heavy but gave way to bring the light table up; Cat is kept apart from her and won't play the heavy game.
        var (light, heavy, cat) = (GameId.New(), GameId.New(), PersonId.New());
        OpenTable Table(GameId game, decimal weight) => PersonId.New() is var host ? new(new HostOfferDto(Guid.NewGuid(), game, host, 2, 4, false, weight), [host]) : null!;
        var (lightTable, heavyTable) = (Table(light, 1.5m), Table(heavy, 3.5m));
        heavyTable.People.Add(PersonId.New());
        VoterBallot[] people = [Any(Ann, PreferredComplexity.Heavy), Any(Ben, null, heavy), Any(cat, null, heavy)];

        var notes = AnyGameSeats.Seat([lightTable, heavyTable], people, new KeptApart(Ann, cat), new HashSet<PersonId> { Ann });

        Assert.Contains(Ann, heavyTable.People);
        Assert.Equal([lightTable.Offer.Host, Ben, cat], lightTable.People);
        Assert.Empty(notes);
    }

    private sealed class KeptApart(PersonId one, PersonId other) : IPlacementRules
    {
        public IReadOnlyList<PlacementResult> Check(PersonId person, GameId game, PersonId host, IReadOnlyList<PersonId> seated) =>
            (person == one && seated.Contains(other)) || (person == other && seated.Contains(one))
                ? [new("Keep apart", PlacementRuleKind.Hard, PlacementVerdict.Block, "Why", "Why")] : [];

        public int Preference(PersonId person, GameId game, PersonId host, IReadOnlyList<PersonId> seated) => 0;
    }

    [Theory]
    // Light is under 2, medium from 2 to under 3, heavy 3 or more, however heavy.
    [InlineData(PreferredComplexity.Light, 1.99, 2.0, 1.99)]
    [InlineData(PreferredComplexity.Medium, 2.0, 1.99, 2.0)]
    [InlineData(PreferredComplexity.Medium, 2.99, 3.0, 2.99)]
    [InlineData(PreferredComplexity.Heavy, 3.0, 2.99, 3.0)]
    [InlineData(PreferredComplexity.Heavy, 4.6, 2.9, 4.6)]
    // None of that weight: the closest to its edge.
    [InlineData(PreferredComplexity.Light, 2.4, 3.5, 2.4)]
    [InlineData(PreferredComplexity.Heavy, 2.4, 1.5, 2.4)]
    [InlineData(PreferredComplexity.Medium, 3.3, 1.6, 3.3)]
    // Equally close, as shown to one decimal: the lighter.
    [InlineData(PreferredComplexity.Medium, 1.6, 3.4, 1.6)]
    [InlineData(PreferredComplexity.Medium, 1.58, 3.38, 1.58)]
    // No weight comes last, but is still a seat.
    [InlineData(PreferredComplexity.Heavy, 1.2, 0, 1.2)]
    [InlineData(PreferredComplexity.Light, 4.8, 0, 4.8)]
    public void They_sit_at_that_weight_or_the_closest_to_it(PreferredComplexity said, decimal expected, decimal other, decimal seat)
    {
        Assert.Equal(expected, SeatedAt(Ann, [new(expected), new(other)], Any(Ann, said)));
        Assert.Equal(seat, SeatedAt(Ann, [new(other), new(expected)], Any(Ann, said)));
    }

    [Fact]
    public void A_full_table_of_that_weight_leaves_the_closest_with_room_and_a_game_with_no_weight_is_better_than_no_seat()
    {
        Assert.Equal(2.5m, SeatedAt(Ann, [new(1.5m, Max: 2), new(3.5m), new(2.5m)], Any(Ann, PreferredComplexity.Light)));
        Assert.Equal(0m, SeatedAt(Ann, [new(1.5m, Max: 2), new(0m)], Any(Ann, PreferredComplexity.Light)));
        Assert.Null(SeatedAt(Ann, [new(1.5m, Max: 2), new(2.5m, Max: 2)], Any(Ann, PreferredComplexity.Light)));
    }

    [Fact]
    public void A_game_marked_Not_for_me_is_never_theirs_even_as_the_only_one_of_that_weight()
    {
        Offered light = new(1.5m), heavy = new(3.5m);

        Assert.Equal(3.5m, SeatedAt(Ann, [light, heavy], Any(Ann, PreferredComplexity.Light, light.Game)));
        Assert.Null(SeatedAt(Ann, [light], Any(Ann, PreferredComplexity.Light, light.Game)));
    }

    /// <summary>The weight comes before filling a table that is short of players.</summary>
    [Fact]
    public void They_fill_a_short_table_only_when_it_is_their_weight_or_the_closest_with_room()
    {
        Offered shortHeavy = new(3.5m, Min: 3), light = new(1.5m, Ranked: 2), fullLight = new(1.5m, Max: 2);

        // A light one has room: Ann sits there, and the heavy one she could have filled doesn't run.
        Assert.Equal(1.5m, SeatedAt(Ann, [shortHeavy, light], Any(Ann, PreferredComplexity.Light)));
        Assert.All(Strategies, s => Assert.DoesNotContain(Build(s, [shortHeavy, light], Any(Ann, PreferredComplexity.Light)).Tables, t => t.GameId == shortHeavy.Game));
        // Hers, or the closest with room: she fills it.
        Assert.Equal(3.5m, SeatedAt(Ann, [shortHeavy, light], Any(Ann, PreferredComplexity.Heavy)));
        Assert.Equal(3.5m, SeatedAt(Ann, [shortHeavy, fullLight], Any(Ann, PreferredComplexity.Light)));
        // Someone with no preference fills it, as before.
        Assert.Equal(3.5m, SeatedAt(Ben, [shortHeavy, light], Any(Ann, PreferredComplexity.Light), Any(Ben, null)));
        Assert.Equal(3.5m, SeatedAt(Ann, [shortHeavy, light], Any(Ann, null)));
    }

    /// <summary>More people want the light table than it has seats for.</summary>
    [Fact]
    public void Whoever_the_table_they_asked_for_has_no_room_for_fills_the_short_one()
    {
        // One light seat left, and the medium game is one short: one sits at each.
        Offered light = new(1.5m, Max: 4, Ranked: 2), medium = new(2.5m, Min: 3);
        Assert.All(Strategies, s =>
        {
            var tables = Build(s, [light, medium], Any(Ann, PreferredComplexity.Light), Any(Ben, PreferredComplexity.Light)).Tables;
            Assert.Equal([3, 4], tables.Select(t => t.Seats.Count).Order());
            Assert.Single(tables.Single(t => t.GameId == light.Game).Seats.Intersect([Ann, Ben]));
        });

        // The medium game is two short: the wish gives way, and both fill it.
        var twoShort = medium with { Min = 4 };
        Assert.All(Strategies, s => Assert.Equal(2, Build(s, [light, twoShort], Any(Ann, PreferredComplexity.Light), Any(Ben, PreferredComplexity.Light))
            .Tables.Single(t => t.GameId == twoShort.Game).Seats.Intersect([Ann, Ben]).Count()));
    }

    /// <summary>A seat someone leaves goes to whoever is further from what they asked for because the table was full.</summary>
    [Fact]
    public void A_seat_that_comes_free_goes_to_someone_it_is_nearer_for()
    {
        Offered light = new(1.5m, Ranked: 2), medium = new(2.5m, Ranked: 2), three = new(3.2m, Min: 3), spare = new(1.5m, Max: 6);

        // STV takes people in the order of their ids, so in more than one order of them.
        Assert.All(Enumerable.Range(0, 40).SelectMany(_ => Strategies), s =>
        {
            PersonId dan = PersonId.New();
            VoterBallot[] any =
            [
                Any(PersonId.New(), PreferredComplexity.Light, spare.Game), Any(PersonId.New(), PreferredComplexity.Medium, spare.Game), Any(PersonId.New(), PreferredComplexity.Light, spare.Game),
                Any(dan, PreferredComplexity.Medium), Any(PersonId.New(), PreferredComplexity.Light),
            ];
            var tables = Build(s, [light, medium, three, spare], any).Tables;
            Assert.Equal(any.Length, any.Count(b => tables.Any(t => t.Seats.Contains(b.Voter))));
            // Medium is 0.2 from the 3.2 and 0.5 from the 1.5: Dan is at the 1.5 only while the nearer two are full.
            Assert.True(tables.Single(t => t.Seats.Contains(dan)).GameId != spare.Game
                || tables.Where(t => t.GameId == medium.Game || t.GameId == three.Game).All(t => t.Seats.Count == t.MaxPlayers));
        });
    }

    /// <summary>
    /// A big, crowded night with every hard policy on, where wishes have to give way: built while an organiser waits.
    /// The limit is far above what it takes, so only a build that has become much slower fails it.
    /// </summary>
    [Fact]
    public void A_big_night_with_the_policies_on_is_built_in_seconds()
    {
        var random = new Random(113);
        var games = Enumerable.Range(0, 15).Select(i => new Offered(1m + (i % 4), Min: 5, Max: 6)).ToList();
        var any = Enumerable.Range(0, 50).Select(_ => Any(PersonId.New(), random.Next(4) == 0 ? PreferredComplexity.Medium : PreferredComplexity.Light, [.. games.Where(_ => random.Next(3) == 0).Select(g => g.Game)])).ToList();
        var newcomers = any.Where(_ => random.Next(4) == 0).Select(b => b.Voter).ToHashSet();
        var pairs = string.Join(",", Enumerable.Range(0, 10).Select(i => $"{{\"id\":\"{Guid.NewGuid()}\",\"personA\":\"{any[2 * i].Voter.Value}\",\"personB\":\"{any[(2 * i) + 1].Voter.Value}\"}}"));
        IPlacementRule[] rules = [new KeepApart(), new NewcomersOffHeavyGames()];
        var policies = new Policies(rules, games.ToDictionary(g => g.Game, g => g.Weight), new(newcomers, any.ToDictionary(b => b.Voter),
            new Dictionary<string, string?> { [rules[1].Name] = "{\"weightLimit\":3.0}" }, new Dictionary<string, string?> { [rules[0].Name] = $"{{\"pairs\":[{pairs}]}}" }));

        Assert.All(Strategies, s =>
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var tables = Build(s, games, policies, [.. any]).Tables;
            TestContext.Current.TestOutputHelper?.WriteLine($"{s.Name}: {watch.ElapsedMilliseconds} ms, {tables.Count} tables, {tables.Sum(t => t.Seats.Count)} seated");
            Assert.True(watch.Elapsed < TimeSpan.FromSeconds(20), $"{s.Name} took {watch.Elapsed}");
        });
    }

    /// <summary>The policies themselves, asked about a seat as a night asks them.</summary>
    private sealed class Policies(IReadOnlyList<IPlacementRule> rules, IReadOnlyDictionary<GameId, decimal> weights, PlacementSnapshot snapshot) : IPlacementRules
    {
        public IReadOnlyList<PlacementResult> Check(PersonId person, GameId game, PersonId host, IReadOnlyList<PersonId> seated) =>
            [.. rules.Select(r => (Rule: r, Check: r.Check(person, new(game, host, weights[game], false, seated), snapshot))).Where(x => x.Check.Verdict != PlacementVerdict.Allow)
                .Select(x => new PlacementResult(x.Rule.Name, x.Rule.Kind, x.Check.Verdict, x.Check.Reason, x.Check.NeutralReason))];

        public int Preference(PersonId person, GameId game, PersonId host, IReadOnlyList<PersonId> seated) => 0;
    }

    /// <summary>STV lists people with only OK marks at each of their games, which must not make a short game look full.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData(PreferredComplexity.Light)]
    public void A_short_game_with_split_votes_is_still_filled(PreferredComplexity? said)
    {
        GameId a = GameId.New(), b = GameId.New();
        PersonId[] hosts = [PersonId.New(), PersonId.New()], oks = [PersonId.New(), PersonId.New(), PersonId.New()];
        for (var seed = 0; seed < 20; seed++)
        {
            var tables = new Stv().Propose(new(
                [new HostOfferDto(Guid.NewGuid(), a, hosts[0], 3, 4, false, 1.5m), new HostOfferDto(Guid.NewGuid(), b, hosts[1], 3, 4, false, 1.5m)],
                [Any(Ann, said), Any(Ben, said), .. oks.Select(p => new VoterBallot(p, [], [a, b]))],
                [Ann, Ben, .. oks, .. hosts], [], null, new PointsPerRank(), Seed: seed)).Tables;
            Assert.Equal(2, tables.Count);
            Assert.Equal(7, tables.Sum(t => t.Seats.Count));
        }
    }

    [Theory]
    [InlineData(PreferredComplexity.Heavy, true)]
    [InlineData(PreferredComplexity.Medium, false)]
    [InlineData(PreferredComplexity.Light, false)]
    [InlineData(null, false)]
    public void The_newcomer_policy_lets_in_only_a_newcomer_who_asked_for_heavy_whatever_the_limit(PreferredComplexity? said, bool allowed)
    {
        var rule = new NewcomersOffHeavyGames();
        PlacementVerdict Verdict(decimal weight, string? settings) => rule.Check(Ann, new PlacementTable(GameId.New(), Ben, weight, false, []), new(
            new HashSet<PersonId> { Ann }, new Dictionary<PersonId, VoterBallot> { [Ann] = Any(Ann, said) },
            new Dictionary<string, string?> { [rule.Name] = settings }, new Dictionary<string, string?>())).Verdict;

        var expected = allowed ? PlacementVerdict.Allow : PlacementVerdict.Block;
        Assert.Equal(expected, Verdict(3.4m, null));
        Assert.Equal(expected, Verdict(2.5m, "{\"weightLimit\":2.0}"));
    }
}