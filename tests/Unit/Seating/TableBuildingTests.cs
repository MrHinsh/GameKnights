using GameKnights.Seating.Contracts;
using GameKnights.Seating.TableBuilding.Borda;
using GameKnights.Seating.TableBuilding.ByHand;
using GameKnights.SharedKernel;

namespace GameKnights.Tests.Unit.Seating;

/// <summary>Points per rank and the table building strategies By hand and Borda (FR-016b, FR-019, FR-021, FR-022; T132, T146).</summary>
public class TableBuildingTests
{
    private static readonly GameId Ark = GameId.New(), Cascadia = GameId.New(), Azul = GameId.New();
    private static readonly PersonId Rachel = PersonId.New(), Duncan = PersonId.New(), Lorna = PersonId.New();
    private static readonly PersonId Ann = PersonId.New(), Ben = PersonId.New(), Cat = PersonId.New(), Dan = PersonId.New(), Eve = PersonId.New();

    private static VoterBallot Ballot(PersonId who, GameId[] ranks, params GameId[] ok) => new(who, ranks, ok);

    private static TableBuildingInput Input(
        IReadOnlyList<VoterBallot> ballots, IReadOnlyList<HostOfferDto>? offers = null, int? limit = null, IReadOnlyList<PersonId>? participants = null) =>
        new(
            offers ??
            [
                new(Guid.NewGuid(), Ark, Rachel, 2, 3, false),
                new(Guid.NewGuid(), Cascadia, Duncan, 2, 4, false),
                new(Guid.NewGuid(), Azul, Lorna, 2, 4, false),
            ],
            ballots,
            participants ?? [Rachel, Duncan, Lorna, Ann, Ben, Cat, Dan, Eve],
            [],
            limit,
            new PointsPerRank());

    [Fact]
    public void Points_are_3_2_1_for_the_first_three_places_and_half_for_OK()
    {
        var points = new PointsPerRank();
        VoterBallot[] ballots =
        [
            Ballot(Ann, [Ark, Cascadia, Azul]),
            Ballot(Ben, [Cascadia, Ark], Azul),
            Ballot(Cat, [], Ark),
        ];

        Assert.Equal(5.5m, points.For(Ark, ballots));
        Assert.Equal(5m, points.For(Cascadia, ballots));
        Assert.Equal(1.5m, points.For(Azul, ballots));
    }

    [Fact]
    public void A_fourth_place_scores_nothing_and_the_clubs_points_are_used()
    {
        var points = new PointsPerRank(5, 3, 2, 1);
        VoterBallot[] ballots = [Ballot(Ann, [Ark, Cascadia, Azul, GameId.New()]), Ballot(Ben, [Azul], Ark)];

        Assert.Equal(6m, points.For(Ark, ballots));
        Assert.Equal(0m, new PointsPerRank().ForRank(3));
    }

    [Fact]
    public void By_hand_keeps_the_draft_as_it_is()
    {
        var input = Input([Ballot(Ann, [Ark])]) with { Draft = [new TableDto(1, Azul, Lorna, 2, 4, [Lorna, Ben])] };

        var proposal = new ByHand().Propose(input);

        Assert.Equal(input.Draft, proposal.Tables);
    }

    [Fact]
    public void Borda_runs_the_best_scored_games_and_seats_first_choices_before_second()
    {
        VoterBallot[] ballots =
        [
            Ballot(Ann, [Ark, Cascadia]),
            Ballot(Ben, [Ark, Cascadia]),
            Ballot(Cat, [Ark, Cascadia]),
            Ballot(Dan, [Cascadia]),
            Ballot(Eve, [Ark]),
        ];

        var tables = new Borda().Propose(Input(ballots)).Tables;

        // Azul has no points, so it doesn't run; Ark (12) is table 1, Cascadia (9) table 2. Ark seats 3, so Cat goes to her 2nd.
        Assert.Equal([Ark, Cascadia], tables.Select(t => t.GameId));
        Assert.Equal([Rachel, Ann, Ben], tables[0].Seats);
        Assert.Equal([Duncan, Dan, Cat], tables[1].Seats);
    }

    [Fact]
    public void Borda_leaves_people_who_did_not_vote_unseated()
    {
        var tables = new Borda().Propose(Input([Ballot(Ann, [Ark])])).Tables;

        Assert.DoesNotContain(tables.SelectMany(t => t.Seats), p => p == Eve);
    }

    [Fact]
    public void Borda_seats_by_OK_once_ranked_choices_are_full()
    {
        VoterBallot[] ballots =
        [
            Ballot(Ann, [Ark]),
            Ballot(Ben, [Ark]),
            Ballot(Cat, [Ark], Cascadia),
            Ballot(Dan, [Cascadia]),
        ];

        var tables = new Borda().Propose(Input(ballots)).Tables;

        Assert.Contains(Cat, tables.Single(t => t.GameId == Cascadia).Seats);
    }

    [Fact]
    public void A_table_limit_caps_the_games_not_the_players()
    {
        VoterBallot[] ballots = [Ballot(Ann, [Ark, Cascadia]), Ballot(Ben, [Cascadia, Ark]), Ballot(Cat, [Ark])];

        var tables = new Borda().Propose(Input(ballots, limit: 1)).Tables;

        var only = Assert.Single(tables);
        Assert.Equal(Ark, only.GameId);
        Assert.Equal(3, only.Seats.Count);
    }

    [Fact]
    public void Borda_runs_one_game_per_host_preferring_their_preferred_game()
    {
        HostOfferDto[] offers =
        [
            new(Guid.NewGuid(), Ark, Rachel, 2, 4, false),
            new(Guid.NewGuid(), Cascadia, Rachel, 2, 4, true),
        ];
        VoterBallot[] ballots = [Ballot(Ann, [Ark]), Ballot(Ben, [Ark, Cascadia])];

        var tables = new Borda().Propose(Input(ballots, offers)).Tables;

        Assert.Equal(Cascadia, Assert.Single(tables).GameId);
    }

    [Fact]
    public void Borda_gives_the_same_tables_whatever_order_the_ballots_arrive_in()
    {
        VoterBallot[] ballots = [Ballot(Ann, [Ark, Cascadia]), Ballot(Ben, [Cascadia]), Ballot(Cat, [Azul, Ark])];

        var a = new Borda().Propose(Input(ballots)).Tables;
        var b = new Borda().Propose(Input([.. ballots.Reverse()])).Tables;

        Assert.Equal(a.Select(t => (t.GameId, string.Join(",", t.Seats))), b.Select(t => (t.GameId, string.Join(",", t.Seats))));
    }

    [Fact]
    public void Borda_does_not_run_a_game_whose_shared_supporters_sit_elsewhere_and_says_why()
    {
        // Ann and Ben back both games, so each game counts 2 supporters + host = its minimum of 3; but they
        // sit at Ark (more points), which would leave Cascadia with its host alone.
        HostOfferDto[] offers = [new(Guid.NewGuid(), Ark, Rachel, 3, 4, false), new(Guid.NewGuid(), Cascadia, Duncan, 3, 4, false)];
        VoterBallot[] ballots = [Ballot(Ann, [Ark, Cascadia]), Ballot(Ben, [Ark, Cascadia])];

        var p = new Borda().Propose(Input(ballots, offers));

        var only = Assert.Single(p.Tables);
        Assert.Equal(Ark, only.GameId);
        Assert.Equal(3, only.Seats.Count);
        Assert.Contains(p.Warnings!, w => w.Contains(WarningText.Game(Cascadia), StringComparison.Ordinal) && w.Contains("minimum of 3", StringComparison.Ordinal));
    }

    [Fact]
    public void Borda_never_proposes_a_table_below_its_minimum_when_supporters_are_shared()
    {
        HostOfferDto[] offers =
        [
            new(Guid.NewGuid(), Ark, Rachel, 2, 3, false),
            new(Guid.NewGuid(), Cascadia, Duncan, 3, 4, false),
            new(Guid.NewGuid(), Azul, Lorna, 3, 4, false),
        ];
        VoterBallot[] ballots = [Ballot(Ann, [Ark, Azul, Cascadia]), Ballot(Ben, [Ark, Cascadia, Azul]), Ballot(Cat, [Cascadia, Azul]), Ballot(Dan, [Azul, Cascadia])];

        var p = new Borda().Propose(Input(ballots, offers));

        Assert.All(p.Tables, t => Assert.True(t.Seats.Count >= t.MinPlayers, $"table {t.TableNo} has {t.Seats.Count} of {t.MinPlayers}"));
    }

    [Fact]
    public void Borda_gives_a_contested_OK_seat_to_the_person_a_soft_rule_prefers()
    {
        // Ark seats its host and one more; Ann and Ben only ticked it OK. Ann signed up first, but a soft rule prefers Ben.
        HostOfferDto[] offers = [new(Guid.NewGuid(), Ark, Rachel, 2, 2, false)];
        VoterBallot[] ballots = [Ballot(Ann, [], Ark), Ballot(Ben, [], Ark)];

        var p = new Borda().Propose(Input(ballots, offers) with { Rules = new Prefer(Ben) });

        Assert.Equal([Rachel, Ben], Assert.Single(p.Tables).Seats);
    }

    [Fact]
    public void Borda_names_the_person_and_game_a_hard_rule_kept_apart()
    {
        HostOfferDto[] offers = [new(Guid.NewGuid(), Ark, Rachel, 2, 4, false)];
        VoterBallot[] ballots = [Ballot(Ann, [Ark]), Ballot(Ben, [Ark])];

        var p = new Borda().Propose(Input(ballots, offers) with { Rules = new Block(Ben) });

        Assert.Contains(p.Warnings!, w => w.StartsWith($"{WarningText.Person(Ben)} isn't seated at {WarningText.Game(Ark)}: Test: blocked", StringComparison.Ordinal));
    }

    [Fact]
    public void A_warning_names_its_people_and_games_for_the_organiser()
    {
        var text = $"{WarningText.Person(Ann)} isn't seated at {WarningText.Game(Ark)}.";

        Assert.Equal("Ann isn't seated at Ark Nova.", WarningText.Resolve(text, p => p == Ann ? "Ann" : "?", g => g == Ark ? "Ark Nova" : "?"));
        Assert.Equal([Ann], WarningText.Named([text]).People);
    }

    /// <summary>A soft rule that prefers one person everywhere.</summary>
    private sealed class Prefer(PersonId who) : IPlacementRules
    {
        public IReadOnlyList<PlacementResult> Check(PersonId person, GameId game, PersonId host, IReadOnlyList<PersonId> seated) => [];

        public int Preference(PersonId person, GameId game, PersonId host, IReadOnlyList<PersonId> seated) => person == who ? 1 : 0;
    }

    /// <summary>A hard rule that blocks one person everywhere.</summary>
    private sealed class Block(PersonId who) : IPlacementRules
    {
        public IReadOnlyList<PlacementResult> Check(PersonId person, GameId game, PersonId host, IReadOnlyList<PersonId> seated) =>
            person == who ? [new PlacementResult("Test", PlacementRuleKind.Hard, PlacementVerdict.Block, "blocked", "blocked")] : [];

        public int Preference(PersonId person, GameId game, PersonId host, IReadOnlyList<PersonId> seated) => 0;
    }

    private static readonly GameId Empty = new(Guid.Empty);

    private static VoterBallot AnyGame(PersonId who, params GameId[] no) => new(who, [], [], No: no, AnyGame: true);

    /// <summary>FR-018: a choice counts as the place it holds, so a lone 3rd earns a 3rd's points and a 2nd with no 1st a 2nd's.</summary>
    [Fact]
    public void A_choice_scores_for_the_place_it_holds_with_a_gap_before_it()
    {
        var points = new PointsPerRank();
        VoterBallot[] ballots = [Ballot(Ann, [Empty, Empty, Ark]), Ballot(Ben, [Empty, Cascadia]), Ballot(Cat, [Ark, Empty, Cascadia]), AnyGame(Dan)];

        Assert.Equal(4m, points.For(Ark, ballots));
        Assert.Equal(3m, points.For(Cascadia, ballots));
        Assert.Equal((2, 1, null), (ballots[0].PlaceOf(Ark), ballots[1].PlaceOf(Cascadia), ballots[3].PlaceOf(Ark)));
        // An empty place is no game.
        Assert.Null(ballots[0].PlaceOf(Empty));
        Assert.False(ballots[0].Supports(Empty));
    }

    [Fact]
    public void Borda_seats_a_lone_3rd_choice_in_the_3rd_round()
    {
        // Ark seats two besides Rachel. Ann's only choice is Ark as her 3rd, and she signed up first: Ben's 1st and Cat's 2nd
        // are seated before her.
        VoterBallot[] ballots = [Ballot(Ann, [Empty, Empty, Ark]), Ballot(Ben, [Ark]), Ballot(Cat, [Azul, Ark])];

        var table = Assert.Single(new Borda().Propose(Input(ballots, offers: [new(Guid.NewGuid(), Ark, Rachel, 2, 3, false)])).Tables);

        Assert.Equal([Rachel, Ben, Cat], table.Seats);
    }

    [Fact]
    public void Borda_seats_people_on_any_game_after_everyone_with_picks_wherever_there_is_room()
    {
        // Ann is on any game and signed up first; Ark seats two besides Rachel and both go to people who picked it.
        VoterBallot[] ballots = [AnyGame(Ann), Ballot(Ben, [Ark]), Ballot(Cat, [], Ark), Ballot(Dan, [Cascadia])];

        var tables = new Borda().Propose(Input(ballots)).Tables;

        Assert.Equal([Rachel, Ben, Cat], tables.Single(t => t.GameId == Ark).Seats);
        Assert.Equal([Duncan, Dan, Ann], tables.Single(t => t.GameId == Cascadia).Seats);
    }

    [Fact]
    public void Borda_never_seats_someone_on_any_game_at_a_Not_for_me_and_leaves_them_unseated_when_nothing_else_has_room()
    {
        VoterBallot[] ballots = [AnyGame(Ann, Cascadia), Ballot(Ben, [Cascadia]), Ballot(Cat, [Ark])];

        var tables = new Borda().Propose(Input(ballots)).Tables;
        Assert.Contains(Ann, tables.Single(t => t.GameId == Ark).Seats);

        var only = new Borda().Propose(Input(ballots, offers: [new(Guid.NewGuid(), Cascadia, Duncan, 2, 4, false)])).Tables;
        Assert.DoesNotContain(only.SelectMany(t => t.Seats), p => p == Ann);
    }

    /// <summary>FR-021: a table short of players is filled by people on any game before it is dropped; a full one takes nobody from it.</summary>
    [Fact]
    public void Borda_fills_a_short_table_from_people_on_any_game_before_dropping_it()
    {
        HostOfferDto ark = new(Guid.NewGuid(), Ark, Rachel, 4, 5, false), cascadia = new(Guid.NewGuid(), Cascadia, Duncan, 2, 5, false);
        VoterBallot[] picks = [Ballot(Ben, [Cascadia]), Ballot(Cat, [Cascadia]), Ballot(Dan, [Ark])];

        // Ark needs three besides Rachel and has Dan alone: without anyone else it doesn't run.
        Assert.Equal([Cascadia], new Borda().Propose(Input(picks, offers: [ark, cascadia])).Tables.Select(t => t.GameId));

        var filled = new Borda().Propose(Input([.. picks, AnyGame(Ann), AnyGame(Eve)], offers: [ark, cascadia])).Tables;
        Assert.Equal([Rachel, Dan, Ann, Eve], filled.Single(t => t.GameId == Ark).Seats);
        Assert.Equal([Duncan, Ben, Cat], filled.Single(t => t.GameId == Cascadia).Seats);

        // One short of what it needs, or one of them not for it: still dropped, and they sit where there is room.
        var dropped = new Borda().Propose(Input([.. picks, AnyGame(Ann), AnyGame(Eve, Ark)], offers: [ark, cascadia])).Tables;
        Assert.Equal([Duncan, Ben, Cat, Ann, Eve], Assert.Single(dropped).Seats);
    }

    /// <summary>Two short tables and people who can each go to only one of them: the fill finds who goes where.</summary>
    [Fact]
    public void People_on_any_game_are_shared_out_so_every_short_table_that_can_run_does()
    {
        HostOfferDto ark = new(Guid.NewGuid(), Ark, Rachel, 3, 5, false), cascadia = new(Guid.NewGuid(), Cascadia, Duncan, 3, 5, false);
        VoterBallot[] ballots = [Ballot(Ben, [Ark]), Ballot(Cat, [Empty, Cascadia]), AnyGame(Ann), AnyGame(Eve, Cascadia)];

        // Ark scores more and Ann comes first, but Eve can't go to Cascadia: Ann does.
        foreach (var tables in new[] { new Borda().Propose(Input(ballots, offers: [ark, cascadia])).Tables, new GameKnights.Seating.TableBuilding.Stv.Stv().Propose(Input(ballots, offers: [ark, cascadia])).Tables })
        {
            Assert.Equal([Rachel, Ben, Eve], tables.Single(t => t.GameId == Ark).Seats);
            Assert.Equal([Duncan, Cat, Ann], tables.Single(t => t.GameId == Cascadia).Seats);
        }
    }

    /// <summary>The placement rules hold for people on any game: a hard rule is never broken to seat them, and the organiser is told why.</summary>
    [Fact]
    public void A_hard_rule_keeps_someone_on_any_game_from_a_table_and_says_why()
    {
        VoterBallot[] ballots = [AnyGame(Ann), Ballot(Ben, [Ark]), Ballot(Cat, [Cascadia])];
        HostOfferDto ark = new(Guid.NewGuid(), Ark, Rachel, 2, 5, false), cascadia = new(Guid.NewGuid(), Cascadia, Duncan, 2, 5, false);
        ITableBuildingStrategy[] strategies = [new Borda(), new GameKnights.Seating.TableBuilding.Stv.Stv()];

        foreach (var strategy in strategies)
        {
            var offArk = strategy.Propose(Input(ballots, offers: [ark, cascadia]) with { Rules = new NotAt(Ann, Ark) });
            Assert.Contains(Ann, offArk.Tables.Single(t => t.GameId == Cascadia).Seats);

            var nowhere = strategy.Propose(Input(ballots, offers: [ark]) with { Rules = new NotAt(Ann, Ark) });
            Assert.DoesNotContain(nowhere.Tables.SelectMany(t => t.Seats), p => p == Ann);
            Assert.Contains(nowhere.Warnings!, w => w.Contains(WarningText.Person(Ann), StringComparison.Ordinal) && w.Contains("kept off it", StringComparison.Ordinal));
        }
    }

    [Fact]
    public void By_hand_proposes_nothing_for_people_on_any_game()
    {
        var input = Input([AnyGame(Ann), Ballot(Ben, [Ark])]) with { Draft = [new TableDto(1, Ark, Rachel, 2, 4, [Rachel, Ben])] };

        Assert.Equal(input.Draft, new ByHand().Propose(input).Tables);
    }

    /// <summary>A hard rule that keeps one person off one game.</summary>
    private sealed class NotAt(PersonId person, GameId game) : IPlacementRules
    {
        public IReadOnlyList<PlacementResult> Check(PersonId p, GameId g, PersonId host, IReadOnlyList<PersonId> seated) =>
            p == person && g == game ? [new PlacementResult("Test", PlacementRuleKind.Hard, PlacementVerdict.Block, "kept off it", "kept off it")] : [];

        public int Preference(PersonId p, GameId g, PersonId host, IReadOnlyList<PersonId> seated) => 0;
    }
}
