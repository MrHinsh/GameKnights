using GameKnights.Seating.Contracts;
using GameKnights.Seating.TableBuilding.Stv;
using GameKnights.SharedKernel;

namespace GameKnights.Tests.Unit.Seating;

/// <summary>STV as a table building strategy (FR-019b, FR-020, FR-021; T143): quota is the seat limit, whole-person surplus, seeded draw.</summary>
public class StvTableBuildingTests
{
    private static readonly GameId Ark = GameId.New(), Cascadia = GameId.New(), Azul = GameId.New();
    private static readonly PersonId Rachel = PersonId.New(), Duncan = PersonId.New(), Lorna = PersonId.New();
    private static readonly PersonId Ann = PersonId.New(), Ben = PersonId.New(), Cat = PersonId.New(), Dan = PersonId.New(), Eve = PersonId.New();

    private static VoterBallot Ballot(PersonId who, params GameId[] ranks) => new(who, ranks, []);

    [Fact]
    public void A_night_that_starts_as_STV_has_no_OK_or_no_marks_and_the_other_strategies_keep_them()
    {
        // FR-016b: the vote screen hides OK and Not for me when the night's strategy doesn't read them.
        Assert.False(((ITableBuildingStrategy)new Stv()).UsesOkMarks);
        Assert.True(((ITableBuildingStrategy)new GameKnights.Seating.TableBuilding.Borda.Borda()).UsesOkMarks);
        Assert.True(((ITableBuildingStrategy)new GameKnights.Seating.TableBuilding.ByHand.ByHand()).UsesOkMarks);
    }

    private static TableBuildingInput Input(IReadOnlyList<VoterBallot> ballots, int arkMax = 3, int? gamesToRun = null, int seed = 1, int? maxRanks = null) =>
        new(
            [
                new(Guid.Parse("00000000-0000-0000-0000-000000000001"), Ark, Rachel, 2, arkMax, false),
                new(Guid.Parse("00000000-0000-0000-0000-000000000002"), Cascadia, Duncan, 2, 4, false),
                new(Guid.Parse("00000000-0000-0000-0000-000000000003"), Azul, Lorna, 2, 4, false),
            ],
            ballots,
            [Rachel, Duncan, Lorna, Ann, Ben, Cat, Dan, Eve],
            [],
            null,
            new PointsPerRank(),
            gamesToRun,
            seed,
            maxRanks);

    private static TableDto Table(TableProposal p, GameId g) => p.Tables.Single(t => t.GameId == g);

    [Fact]
    public void A_full_table_keeps_its_seat_limit_and_the_surplus_moves_on_as_whole_people()
    {
        // Ark seats 3 (host + 2). Ann and Ben have no other choice; Cat's next is Cascadia.
        VoterBallot[] ballots = [Ballot(Ann, Ark), Ballot(Ben, Ark), Ballot(Cat, Ark, Cascadia), Ballot(Dan, Cascadia)];

        var p = new Stv().Propose(Input(ballots));

        Assert.Equal(new[] { Rachel, Ann, Ben }.Select(x => x.Value).Order(), Table(p, Ark).Seats.Select(x => x.Value).Order());
        Assert.Contains(Cat, Table(p, Cascadia).Seats);
        Assert.All(p.Tables, t => Assert.True(t.Seats.Count <= t.MaxPlayers));
    }

    [Fact]
    public void Those_who_ranked_a_full_game_higher_stay()
    {
        // Ann's 1st choice isn't offered, so she backs Ark as her 2nd; Ben and Cat ranked it 1st.
        VoterBallot[] ballots = [Ballot(Ann, GameId.New(), Ark), Ballot(Ben, Ark), Ballot(Cat, Ark)];

        var p = new Stv().Propose(Input(ballots));

        Assert.Equal(new[] { Rachel, Ben, Cat }.Select(x => x.Value).Order(), Table(p, Ark).Seats.Select(x => x.Value).Order());
    }

    [Fact]
    public void The_weakest_game_drops_by_a_seeded_draw_until_the_games_fit_the_number_to_run()
    {
        VoterBallot[] ballots = [Ballot(Ann, Cascadia, Azul), Ballot(Ben, Azul, Cascadia)];

        var p = new Stv().Propose(Input(ballots, gamesToRun: 1));

        // Azul has one backer, Cascadia one: a seeded draw drops one; the other gets both.
        var only = Assert.Single(p.Tables);
        Assert.Equal(3, only.Seats.Count);
    }

    [Fact]
    public void Voters_with_no_game_left_and_people_who_did_not_vote_stay_unseated()
    {
        VoterBallot[] ballots = [Ballot(Ann, Ark), Ballot(Ben, Ark), Ballot(Cat, Ark)];

        var p = new Stv().Propose(Input(ballots));

        // Ark seats two of the three; the third has no game left.
        var seated = p.Tables.SelectMany(t => t.Seats).ToList();
        Assert.DoesNotContain(Eve, seated);
        Assert.Equal(2, seated.Count(x => x == Ann || x == Ben || x == Cat));
    }

    [Fact]
    public void The_organisers_number_of_games_caps_the_games()
    {
        VoterBallot[] ballots = [Ballot(Ann, Ark), Ballot(Ben, Cascadia), Ballot(Cat, Azul), Ballot(Dan, Ark), Ballot(Eve, Cascadia)];

        var p = new Stv().Propose(Input(ballots, gamesToRun: 2));

        Assert.Equal(2, p.Tables.Count);
    }

    [Fact]
    public void The_same_ballots_and_seed_give_the_same_tables_whatever_their_order()
    {
        VoterBallot[] ballots = [Ballot(Ann, Cascadia), Ballot(Ben, Azul, Cascadia), Ballot(Cat, Ark, Azul)];

        var a = new Stv().Propose(Input(ballots, seed: 7)).Tables;
        var b = new Stv().Propose(Input([.. ballots.Reverse()], seed: 7)).Tables;

        Assert.Equal(a.Select(t => (t.GameId, string.Join(",", t.Seats))), b.Select(t => (t.GameId, string.Join(",", t.Seats))));
    }

    [Fact]
    public void Three_ranks_or_fewer_warns_the_organiser()
    {
        var p = new Stv().Propose(Input([Ballot(Ann, Ark)], maxRanks: 3));

        Assert.Contains(p.Warnings!, w => w.Contains("3 ranks or fewer", StringComparison.Ordinal));
    }

    private static TableBuildingInput With(IReadOnlyList<HostOfferDto> offers, IReadOnlyList<VoterBallot> ballots, IPlacementRules? rules = null, int seed = 1) =>
        new(offers, ballots, [Rachel, Duncan, Lorna, Ann, Ben, Cat, Dan, Eve], [], null, new PointsPerRank(), Seed: seed, Rules: rules);

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void A_soft_policy_decides_who_stays_at_a_full_table_before_the_draw(int seed)
    {
        // Ark seats two besides its host; Ann, Ben and Cat all ranked it 1st with nothing else, so only the policies or the draw can choose.
        HostOfferDto[] offers = [new(Guid.Parse("00000000-0000-0000-0000-000000000001"), Ark, Rachel, 2, 3, false)];
        VoterBallot[] ballots = [Ballot(Ann, Ark), Ballot(Ben, Ark), Ballot(Cat, Ark)];

        var p = new Stv().Propose(With(offers, ballots, new Prefer(Cat), seed));

        Assert.Contains(Cat, Table(p, Ark).Seats);
    }

    [Fact]
    public void A_hosts_other_offer_gives_way_to_their_preferred_one_that_can_still_run()
    {
        // Rachel offers Ark and, preferred, Cascadia. Ann and Ben fill Ark first, but Cascadia can run with Cat:
        // only the preferred one runs, and Ann and Ben move to it.
        HostOfferDto[] offers =
        [
            new(Guid.Parse("00000000-0000-0000-0000-000000000001"), Ark, Rachel, 2, 3, false),
            new(Guid.Parse("00000000-0000-0000-0000-000000000002"), Cascadia, Rachel, 2, 4, true),
        ];
        VoterBallot[] ballots = [Ballot(Ann, Ark, Cascadia), Ballot(Ben, Ark, Cascadia), Ballot(Cat, Cascadia)];

        var p = new Stv().Propose(With(offers, ballots));

        var only = Assert.Single(p.Tables);
        Assert.Equal(Cascadia, only.GameId);
        Assert.Equal(new[] { Rachel, Ann, Ben, Cat }.Select(x => x.Value).Order(), only.Seats.Select(x => x.Value).Order());
    }

    [Fact]
    public void Each_person_left_unseated_is_listed_with_the_hard_rule_that_blocked_them_and_its_reason()
    {
        HostOfferDto[] offers = [new(Guid.Parse("00000000-0000-0000-0000-000000000001"), Ark, Rachel, 2, 4, false)];
        VoterBallot[] ballots = [Ballot(Ann, Ark), Ballot(Ben, Ark)];

        var p = new Stv().Propose(With(offers, ballots, new Block(Ben)));

        Assert.DoesNotContain(Ben, Table(p, Ark).Seats);
        Assert.Contains($"{WarningText.Person(Ben)} isn't seated at {WarningText.Game(Ark)}: Test: blocked", p.Warnings!);
        Assert.DoesNotContain(p.Warnings!, w => w.Contains(WarningText.Person(Ann), StringComparison.Ordinal));
    }

    /// <summary>A hard rule that blocks one person everywhere.</summary>
    private sealed class Block(PersonId who) : IPlacementRules
    {
        public IReadOnlyList<PlacementResult> Check(PersonId person, GameId game, PersonId host, IReadOnlyList<PersonId> seated) =>
            person == who ? [new PlacementResult("Test", PlacementRuleKind.Hard, PlacementVerdict.Block, "blocked", "blocked")] : [];

        public int Preference(PersonId person, GameId game, PersonId host, IReadOnlyList<PersonId> seated) => 0;
    }

    /// <summary>A soft policy that prefers one person everywhere.</summary>
    private sealed class Prefer(PersonId who) : IPlacementRules
    {
        public IReadOnlyList<PlacementResult> Check(PersonId person, GameId game, PersonId host, IReadOnlyList<PersonId> seated) => [];

        public int Preference(PersonId person, GameId game, PersonId host, IReadOnlyList<PersonId> seated) => person == who ? 1 : 0;
    }
}
