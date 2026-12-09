using GameKnights.Seating.Allocators.Manual;
using GameKnights.Seating.Approaches.AllocatorWithReview;
using GameKnights.Seating.Domain;
using GameKnights.SharedKernel;

namespace GameKnights.Tests.Unit.Seating;

/// <summary>data-model.md Table.Seats, Table.MaxPlayers, SeatingPlan.Draft, SeatingPlan.Published; FR-023 to FR-025.</summary>
public class SeatingPlanTests
{
    private static readonly ManualAllocator Hand = new();
    private static readonly AllocatorWithReview Review = new();

    private static readonly GameId Wingspan = GameId.New(), Azul = GameId.New();
    private static readonly PersonId HostW = PersonId.New(), HostA = PersonId.New();
    private static readonly PersonId Ann = PersonId.New(), Ben = PersonId.New(), Cat = PersonId.New(), Dan = PersonId.New();
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 18, 0, 0, TimeSpan.Zero);

    private static SeatingPlan Plan(int wingspanMax = 3)
    {
        var plan = SeatingPlan.Start(GameNightId.New());
        plan.SetGames(Hand, [new TableGame(Wingspan, HostW, 2, wingspanMax), new TableGame(Azul, HostA, 3, 4)]);
        return plan;
    }

    private static Table TableOf(SeatingPlan plan, GameId game) => plan.Draft.Single(t => t.GameId == game);

    [Fact]
    public void Each_host_sits_at_their_own_table()
    {
        var plan = Plan();

        Assert.Equal([HostW], TableOf(plan, Wingspan).Seats);
        Assert.Equal([HostA], TableOf(plan, Azul).Seats);
        Assert.Equal([1, 2], plan.Draft.Select(t => t.TableNo));
    }

    [Fact]
    public void Seating_a_person_takes_them_off_the_unseated_list()
    {
        var plan = Plan();

        Assert.Null(plan.Seat(Hand, Ann, 1));

        Assert.Contains(Ann, TableOf(plan, Wingspan).Seats);
        Assert.Equal([Ben], plan.Unseated([HostW, HostA, Ann, Ben]));
    }

    [Fact]
    public void A_person_holds_at_most_one_seat_so_seating_again_moves_them()
    {
        var plan = Plan();
        plan.Seat(Hand, Ann, 1);

        Assert.Null(plan.Seat(Hand, Ann, 2));

        Assert.DoesNotContain(Ann, TableOf(plan, Wingspan).Seats);
        Assert.Contains(Ann, TableOf(plan, Azul).Seats);
    }

    [Fact]
    public void No_table_takes_more_than_its_maximum()
    {
        var plan = Plan(wingspanMax: 2);
        plan.Seat(Hand, Ann, 1);

        Assert.Equal("table-full", plan.Seat(Hand, Ben, 1)!.Code);
        Assert.DoesNotContain(Ben, TableOf(plan, Wingspan).Seats);
    }

    [Fact]
    public void A_host_cannot_be_moved_away_from_their_own_table()
    {
        var plan = Plan();

        Assert.Equal("host-stays", plan.Seat(Hand, HostW, 2)!.Code);
        Assert.Equal("host-stays", plan.Unseat(Hand, HostW)!.Code);
        Assert.Contains(HostW, TableOf(plan, Wingspan).Seats);
    }

    [Fact]
    public void Unseating_puts_a_person_back_on_the_unseated_list()
    {
        var plan = Plan();
        plan.Seat(Hand, Ann, 1);

        Assert.Null(plan.Unseat(Hand, Ann));

        Assert.Equal([Ann], plan.Unseated([Ann]));
    }

    [Fact]
    public void Seating_at_a_table_that_does_not_exist_is_refused() =>
        Assert.Equal("table-not-found", Plan().Seat(Hand, Ann, 9)!.Code);

    [Fact]
    public void Publishing_warns_about_unseated_people_and_tables_below_minimum_but_still_publishes()
    {
        var plan = Plan();
        plan.Seat(Hand, Ann, 1);

        var result = plan.Publish(Review, [HostW, HostA, Ann, Ben], Now);

        Assert.Equal([Ben], result.Warnings.Unseated);
        Assert.Equal([2], result.Warnings.TablesBelowMinimum); // Azul has 1 of 3
        Assert.NotNull(plan.Published);
        Assert.Equal(Now, plan.PublishedAt);
    }

    [Fact]
    public void Tables_stay_a_draft_until_published()
    {
        var plan = Plan();
        plan.Seat(Hand, Ann, 1);

        Assert.Null(plan.Published);
        Assert.True(plan.HasUnpublishedChanges);
    }

    [Fact]
    public void The_first_publish_tells_everyone_seated()
    {
        var plan = Plan();
        plan.Seat(Hand, Ann, 1);
        plan.Seat(Hand, Ben, 2);

        var result = plan.Publish(Review, [HostW, HostA, Ann, Ben], Now);

        Assert.True(result.First);
        Assert.Equal(new[] { HostW, HostA, Ann, Ben }.OrderBy(p => p.Value), result.Changed.OrderBy(p => p.Value));
        Assert.False(plan.HasUnpublishedChanges);
    }

    [Fact]
    public void Changes_after_publishing_stay_a_draft_and_republishing_tells_only_people_whose_seat_changed()
    {
        var plan = Plan();
        plan.Seat(Hand, Ann, 1);
        plan.Seat(Hand, Ben, 2);
        plan.Seat(Hand, Cat, 2);
        plan.Publish(Review, [HostW, HostA, Ann, Ben, Cat, Dan], Now);

        plan.Seat(Hand, Ben, 1);   // moved
        plan.Unseat(Hand, Cat);    // unseated
        plan.Seat(Hand, Dan, 2);   // newly seated

        Assert.Contains(Ben, plan.Published!.Single(t => t.GameId == Azul).Seats);
        Assert.True(plan.HasUnpublishedChanges);

        var result = plan.Publish(Review, [HostW, HostA, Ann, Ben, Cat, Dan], Now.AddHours(1));

        Assert.False(result.First);
        Assert.Equal(new[] { Ben, Cat, Dan }.OrderBy(p => p.Value), result.Changed.OrderBy(p => p.Value));
        Assert.Contains(Ben, plan.Published!.Single(t => t.GameId == Wingspan).Seats);
    }

    [Fact]
    public void Editing_the_draft_does_not_change_the_published_tables()
    {
        var plan = Plan();
        plan.Publish(Review, [HostW, HostA], Now);

        plan.Seat(Hand, Ann, 1);

        Assert.DoesNotContain(Ann, plan.Published!.Single(t => t.GameId == Wingspan).Seats);
    }

    [Fact]
    public void Choosing_the_games_again_keeps_seats_at_tables_that_still_run()
    {
        var plan = Plan();
        plan.Seat(Hand, Ann, 1);
        plan.Seat(Hand, Ben, 2);

        plan.SetGames(Hand, [new TableGame(Wingspan, HostW, 2, 3)]);

        Assert.Equal([HostW, Ann], TableOf(plan, Wingspan).Seats);
        Assert.Equal([Ben, HostA], plan.Unseated([Ben, HostA]));
    }

    [Fact]
    public void An_organiser_can_change_a_tables_host_and_limits()
    {
        var plan = Plan();
        plan.Seat(Hand, Ann, 1);

        Assert.Null(plan.OverrideTable(Hand, 1, Ann, 2, 5));

        var table = TableOf(plan, Wingspan);
        Assert.Equal(Ann, table.Host);
        Assert.Equal(5, table.MaxPlayers);
        Assert.Contains(HostW, table.Seats); // the old host keeps their seat as a player
    }

    [Fact]
    public void A_tables_maximum_cannot_drop_below_the_people_already_seated()
    {
        var plan = Plan();
        plan.Seat(Hand, Ann, 1);
        plan.Seat(Hand, Ben, 1);

        Assert.Equal("too-many-seated", plan.OverrideTable(Hand, 1, HostW, 2, 2)!.Code);
    }
}
