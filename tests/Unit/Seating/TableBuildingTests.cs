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
}
