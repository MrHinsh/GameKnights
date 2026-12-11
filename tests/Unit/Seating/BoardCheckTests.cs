using GameKnights.Seating.Contracts;
using GameKnights.Seating.Domain;
using GameKnights.SharedKernel;

namespace GameKnights.Tests.Unit.Seating;

/// <summary>
/// Build tables' live warnings and changes by hand (T254): problems (a keep-apart pair, over the seat limit, not
/// seated) come first and are the ones counted; suggestions (a newcomer at a heavy game or with no teacher, needs a
/// teach with no teacher) follow; each appears and clears as people move.
/// </summary>
public class BoardCheckTests
{
    private readonly PersonId _host = PersonId.New(), _ann = PersonId.New(), _ben = PersonId.New(), _cat = PersonId.New();
    private readonly GameId _brass = GameId.New();

    private BoardTable Table(bool teaches, int max, params PersonId[] players) => new(1, _brass, _host, max, [_host, .. players], teaches);

    private static SeatRulesDto Broke(PersonId p, string rule) =>
        new(1, p, [new PlacementResult(rule, PlacementRuleKind.Hard, PlacementVerdict.Block, "", "")]);

    [Fact]
    public void A_keep_apart_pair_over_the_limit_and_not_seated_are_problems_and_counted_first()
    {
        var items = BoardCheck.Check(
            [Table(teaches: true, max: 2, _ann, _ben)], [_cat],
            [Broke(_ann, BoardCheck.KeepApartRule), Broke(_ben, BoardCheck.KeepApartRule)], [_ann], []);

        Assert.Equal(
            [BoardItemKind.KeepApart, BoardItemKind.OverSeatLimit, BoardItemKind.NotSeated],
            items.Where(i => i.IsProblem).Select(i => i.Kind));
        Assert.Equal([_ann, _ben], items[0].People);
        Assert.Equal([_cat], items.Single(i => i.Kind == BoardItemKind.NotSeated).People);
        Assert.All(items, i => Assert.True(i.IsProblem));
    }

    [Fact]
    public void Newcomers_and_needs_a_teach_are_suggestions_not_problems()
    {
        var teach = new Dictionary<GameId, bool> { [_brass] = true };
        var items = BoardCheck.Check(
            [Table(teaches: false, max: 6, _ann, _ben, _cat)], [],
            [Broke(_cat, BoardCheck.HeavyGameRule)], [_ann, _cat], [new VoterBallot(_ben, [_brass], [], teach)]);

        Assert.DoesNotContain(items, i => i.IsProblem);
        Assert.Equal(
            [BoardItemKind.NewcomerWithNoTeacher, BoardItemKind.NeedsATeachWithNoTeacher, BoardItemKind.NewcomerAtHeavyGame],
            items.Select(i => i.Kind));
    }

    [Fact]
    public void Warnings_clear_as_people_move()
    {
        var teach = new Dictionary<GameId, bool> { [_brass] = true };
        Assert.NotEmpty(BoardCheck.Check([Table(false, 6, _ann)], [_ben], [], [_ann], []));

        // Ann moves to a teaching table and Ben is seated: nothing left to warn about.
        Assert.Empty(BoardCheck.Check([Table(true, 6, _ann, _ben)], [], [], [_ann], [new VoterBallot(_ben, [_brass], [], teach)]));
    }

    [Fact]
    public void Changes_by_hand_count_each_person_moved_seated_or_unseated_since_the_method_was_used()
    {
        var night = GameNightId.New();
        var plan = SeatingPlan.Start(night);
        var used = new TableDto(1, _brass, _host, 2, 6, [_host, _ann, _ben]);
        var kept = plan.Keep("Borda", null, 0, DateTimeOffset.UnixEpoch, new TableProposal([used]));
        Assert.Null(plan.AdoptProposal(kept.Id));
        Assert.Equal(0, plan.HandChanges);
        Assert.Equal("Borda", plan.AdoptedProposal!.Strategy);

        Assert.Null(plan.Unseat(_ben));
        Assert.Equal(1, plan.HandChanges);
        Assert.Null(plan.Seat(_cat, 1));
        Assert.Equal(2, plan.HandChanges);
        Assert.Null(plan.Seat(_ben, 1));
        Assert.Equal(1, plan.HandChanges);

        plan.SetGames([]);
        Assert.Null(plan.AdoptedProposal);
        Assert.Equal(0, plan.HandChanges);
    }
}
