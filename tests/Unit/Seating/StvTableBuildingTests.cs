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
    public void A_night_that_starts_as_STV_shows_OK_but_not_the_no_mark_and_the_other_strategies_keep_both()
    {
        // FR-016b, T297: the vote screen shows OK on an STV night and hides Not for me.
        ITableBuildingStrategy stv = new Stv(), borda = new GameKnights.Seating.TableBuilding.Borda.Borda(), byHand = new GameKnights.Seating.TableBuilding.ByHand.ByHand();
        Assert.True(stv.UsesOkMarks);
        Assert.False(stv.UsesNoMarks);
        Assert.True(borda.UsesOkMarks && borda.UsesNoMarks);
        Assert.True(byHand.UsesOkMarks && byHand.UsesNoMarks);
    }

    private static VoterBallot WithOk(PersonId who, GameId[] ranks, params GameId[] ok) => new(who, ranks, ok);

    [Fact]
    public void OK_marks_are_ignored_while_a_ranked_game_is_running()
    {
        // T281: Ann's OK on Cascadia is her equal last choice, so she backs Ark, her ranked game, wholly.
        VoterBallot[] ballots = [WithOk(Ann, [Ark], Cascadia), Ballot(Ben, Ark)];

        var p = new Stv().Propose(Input(ballots));

        Assert.Contains(Ann, Table(p, Ark).Seats);
        Assert.DoesNotContain(p.Tables, t => t.GameId == Cascadia && t.Seats.Contains(Ann));
    }

    [Fact]
    public void Once_all_ranked_games_are_out_the_vote_is_split_equally_across_OK_games_still_running()
    {
        // Ann ranked only a game nobody offers; her OKs are Cascadia and Azul, half a vote each. Ben, Cat and Dan back Cascadia
        // (3 of its 3 seats), Eve backs Azul. With Ann's half, Cascadia is full on its whole backers; Ann is seated once, at Azul.
        var gone = GameId.New();
        VoterBallot[] ballots = [WithOk(Ann, [gone], Cascadia, Azul), Ballot(Ben, Cascadia), Ballot(Cat, Cascadia), Ballot(Dan, Cascadia), Ballot(Eve, Azul)];

        var p = new Stv().Propose(Input(ballots));

        Assert.Equal(1, p.Tables.SelectMany(t => t.Seats).Count(s => s == Ann));
        Assert.Contains(Ann, Table(p, Azul).Seats);
        Assert.All(p.Tables, t => Assert.True(t.Seats.Count <= t.MaxPlayers));
    }

    [Fact]
    public void A_split_vote_moves_on_whole_when_one_of_its_OK_games_drops()
    {
        // Two games to run, three offered. Azul has Eve and Dan; Ark (3 seats) has Ben. Ann and Cat each ranked a game nobody
        // offers and ticked Ark and Cascadia OK: half a vote each to both, so Ark counts 2, Azul 2 and Cascadia 1. Cascadia,
        // the weakest, drops; Ann's and Cat's votes go wholly to Ark, which fills.
        var gone = GameId.New();
        VoterBallot[] ballots = [Ballot(Ben, Ark), Ballot(Eve, Azul), Ballot(Dan, Azul), WithOk(Ann, [gone], Ark, Cascadia), WithOk(Cat, [gone], Ark, Cascadia)];

        var p = new Stv().Propose(Input(ballots, arkMax: 4, gamesToRun: 2));

        Assert.Equal(new[] { Rachel, Ben, Ann, Cat }.Select(x => x.Value).Order(), Table(p, Ark).Seats.Select(x => x.Value).Order());

        Assert.Equal(2, p.Tables.Count);
        Assert.Contains(p.Tables, t => t.GameId == Ark);
        var seats = p.Tables.SelectMany(t => t.Seats).ToList();
        Assert.Equal(seats.Count, seats.Distinct().Count());
        Assert.Contains(Ann, seats);
        Assert.Contains(Cat, seats);
    }

    [Fact]
    public void A_voter_whose_ranked_and_OK_games_are_all_out_stays_unseated()
    {
        var gone = GameId.New();
        VoterBallot[] ballots = [WithOk(Ann, [gone], GameId.New()), Ballot(Ben, Ark)];

        var p = new Stv().Propose(Input(ballots));

        Assert.DoesNotContain(p.Tables, t => t.Seats.Contains(Ann));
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

    private static readonly GameId Empty = new(Guid.Empty);

    private static VoterBallot AnyGame(PersonId who, params GameId[] no) => new(who, [], [], No: no, AnyGame: true);

    /// <summary>FR-018: the order of choices moves a vote on; how high someone ranked a game is the place it holds.</summary>
    [Fact]
    public void A_lone_3rd_backs_its_game_but_a_1st_keeps_the_seat_at_a_full_table()
    {
        // Ark seats two besides Rachel and three back it: Ann's only choice, as her 3rd, gives way to the 1st and the 2nd.
        VoterBallot[] ballots = [Ballot(Ann, Empty, Empty, Ark), Ballot(Ben, Ark), Ballot(Cat, Empty, Ark)];

        var seats = Table(new Stv().Propose(Input(ballots)), Ark).Seats;

        Assert.Equal(new[] { Rachel, Ben, Cat }.Select(p => p.Value).Order(), seats.Select(p => p.Value).Order());

        // With room, the lone 3rd is seated like any choice.
        Assert.Contains(Ann, Table(new Stv().Propose(Input(ballots, arkMax: 4)), Ark).Seats);
    }

    [Fact]
    public void People_on_any_game_are_seated_after_everyone_with_picks_and_never_at_a_Not_for_me()
    {
        // Ark seats two besides Rachel; Dan and Eve are on any game, Eve not at Azul.
        VoterBallot[] ballots = [Ballot(Ann, Ark), WithOk(Ben, [], Ark), Ballot(Cat, Azul), AnyGame(Dan, Ark, Cascadia), AnyGame(Eve, Azul)];

        var p = new Stv().Propose(Input(ballots));

        Assert.Equal(new[] { Rachel, Ann, Ben }.Select(x => x.Value).Order(), Table(p, Ark).Seats.Select(x => x.Value).Order());
        Assert.Contains(Dan, Table(p, Azul).Seats);
        Assert.DoesNotContain(Eve, Table(p, Azul).Seats);
    }

    /// <summary>FR-021: before a table short of players is dropped, people on any game may bring it up to its fewest.</summary>
    [Fact]
    public void A_table_short_of_players_is_filled_before_it_is_dropped()
    {
        var offers = new List<HostOfferDto> { new(Guid.NewGuid(), Ark, Rachel, 4, 5, false), new(Guid.NewGuid(), Cascadia, Duncan, 2, 5, false) };
        VoterBallot[] picks = [Ballot(Ann, Ark), Ballot(Ben, Cascadia), Ballot(Eve, Cascadia)];
        TableBuildingInput With(params VoterBallot[] more) => new(offers, [.. picks, .. more], [Rachel, Duncan, Ann, Ben, Cat, Dan, Eve], [], null, new PointsPerRank(), Seed: 1);

        Assert.Equal([Cascadia], new Stv().Propose(With()).Tables.Select(t => t.GameId));

        var filled = new Stv().Propose(With(AnyGame(Cat), AnyGame(Dan)));
        Assert.Equal(new[] { Rachel, Ann, Cat, Dan }.Select(x => x.Value).Order(), Table(filled, Ark).Seats.Select(x => x.Value).Order());
        Assert.Equal(new[] { Duncan, Ben, Eve }.Select(x => x.Value).Order(), Table(filled, Cascadia).Seats.Select(x => x.Value).Order());

        // Dan won't play Ark, so it can't reach four: it is dropped, and both sit at Cascadia.
        var dropped = new Stv().Propose(With(AnyGame(Cat), AnyGame(Dan, Ark)));
        Assert.Equal(new[] { Duncan, Ben, Eve, Cat, Dan }.Select(x => x.Value).Order(), Assert.Single(dropped.Tables).Seats.Select(x => x.Value).Order());
    }

    /// <summary>The weakest table is spared when people on any game bring it up to its fewest and a stronger one is beyond them.</summary>
    [Fact]
    public void People_on_any_game_save_the_table_they_can_fill_not_the_one_they_cant()
    {
        var offers = new List<HostOfferDto> { new(Guid.NewGuid(), Ark, Rachel, 7, 8, false), new(Guid.NewGuid(), Cascadia, Duncan, 3, 6, false) };
        var input = new TableBuildingInput(offers, [Ballot(Ann, Ark, Cascadia), Ballot(Ben, Ark), Ballot(Cat, Cascadia), AnyGame(Dan)],
            [Rachel, Duncan, Ann, Ben, Cat, Dan], [], null, new PointsPerRank(), Seed: 1);

        var table = Assert.Single(new Stv().Propose(input).Tables);

        // Ark is out of reach, so Ann moves to her 2nd choice and Dan takes a seat that is left.
        Assert.Equal(Cascadia, table.GameId);
        Assert.Equal(new[] { Duncan, Ann, Cat, Dan }.Select(x => x.Value).Order(), table.Seats.Select(x => x.Value).Order());
    }
}
