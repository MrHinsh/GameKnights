using GameKnights.Seating.Domain;
using GameKnights.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace GameKnights.Tests.Unit.Seating;

/// <summary>data-model.md Table.Seats, Table.MaxPlayers, SeatingPlan.Draft, SeatingPlan.Published; FR-023 to FR-025.</summary>
public class SeatingPlanTests
{

    private static readonly GameId Wingspan = GameId.New(), Azul = GameId.New();
    private static readonly PersonId HostW = PersonId.New(), HostA = PersonId.New();
    private static readonly PersonId Ann = PersonId.New(), Ben = PersonId.New(), Cat = PersonId.New(), Dan = PersonId.New();
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 18, 0, 0, TimeSpan.Zero);

    private static SeatingPlan Plan(int wingspanMax = 3)
    {
        var plan = SeatingPlan.Start(GameNightId.New());
        plan.SetGames([new TableGame(Wingspan, HostW, 2, wingspanMax), new TableGame(Azul, HostA, 3, 4)]);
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

        Assert.Null(plan.Seat(Ann, 1));

        Assert.Contains(Ann, TableOf(plan, Wingspan).Seats);
        Assert.Equal([Ben], plan.Unseated([HostW, HostA, Ann, Ben]));
    }

    [Fact]
    public void A_person_holds_at_most_one_seat_so_seating_again_moves_them()
    {
        var plan = Plan();
        plan.Seat(Ann, 1);

        Assert.Null(plan.Seat(Ann, 2));

        Assert.DoesNotContain(Ann, TableOf(plan, Wingspan).Seats);
        Assert.Contains(Ann, TableOf(plan, Azul).Seats);
    }

    [Fact]
    public void No_table_takes_more_than_its_maximum()
    {
        var plan = Plan(wingspanMax: 2);
        plan.Seat(Ann, 1);

        Assert.Equal("table-full", plan.Seat(Ben, 1)!.Code);
        Assert.DoesNotContain(Ben, TableOf(plan, Wingspan).Seats);
    }

    [Fact]
    public void A_host_cannot_be_moved_away_from_their_own_table()
    {
        var plan = Plan();

        Assert.Equal("host-stays", plan.Seat(HostW, 2)!.Code);
        Assert.Equal("host-stays", plan.Unseat(HostW)!.Code);
        Assert.Contains(HostW, TableOf(plan, Wingspan).Seats);
    }

    [Fact]
    public void Unseating_puts_a_person_back_on_the_unseated_list()
    {
        var plan = Plan();
        plan.Seat(Ann, 1);

        Assert.Null(plan.Unseat(Ann));

        Assert.Equal([Ann], plan.Unseated([Ann]));
    }

    [Fact]
    public void Seating_at_a_table_that_does_not_exist_is_refused() =>
        Assert.Equal("table-not-found", Plan().Seat(Ann, 9)!.Code);

    [Fact]
    public void Publishing_warns_about_unseated_people_and_tables_below_minimum_but_still_publishes()
    {
        var plan = Plan();
        plan.Seat(Ann, 1);

        var result = plan.Publish([HostW, HostA, Ann, Ben], Now);

        Assert.Equal([Ben], result.Warnings.Unseated);
        Assert.Equal([2], result.Warnings.TablesBelowMinimum); // Azul has 1 of 3
        Assert.NotNull(plan.Published);
        Assert.Equal(Now, plan.PublishedAt);
    }

    [Fact]
    public void Tables_stay_a_draft_until_published()
    {
        var plan = Plan();
        plan.Seat(Ann, 1);

        Assert.Null(plan.Published);
        Assert.True(plan.HasUnpublishedChanges);
    }

    [Fact]
    public void The_first_publish_tells_everyone_seated()
    {
        var plan = Plan();
        plan.Seat(Ann, 1);
        plan.Seat(Ben, 2);

        var result = plan.Publish([HostW, HostA, Ann, Ben], Now);

        Assert.True(result.First);
        Assert.Equal(new[] { HostW, HostA, Ann, Ben }.OrderBy(p => p.Value), result.Changed.OrderBy(p => p.Value));
        Assert.False(plan.HasUnpublishedChanges);
    }

    [Fact]
    public void Changes_after_publishing_stay_a_draft_and_republishing_tells_only_people_whose_seat_changed()
    {
        var plan = Plan();
        plan.Seat(Ann, 1);
        plan.Seat(Ben, 2);
        plan.Seat(Cat, 2);
        plan.Publish([HostW, HostA, Ann, Ben, Cat, Dan], Now);

        plan.Seat(Ben, 1);   // moved
        plan.Unseat(Cat);    // unseated
        plan.Seat(Dan, 2);   // newly seated

        Assert.Contains(Ben, plan.Published!.Single(t => t.GameId == Azul).Seats);
        Assert.True(plan.HasUnpublishedChanges);

        var result = plan.Publish([HostW, HostA, Ann, Ben, Cat, Dan], Now.AddHours(1));

        Assert.False(result.First);
        Assert.Equal(new[] { Ben, Cat, Dan }.OrderBy(p => p.Value), result.Changed.OrderBy(p => p.Value));
        Assert.Contains(Ben, plan.Published!.Single(t => t.GameId == Wingspan).Seats);
    }

    [Fact]
    public void Editing_the_draft_does_not_change_the_published_tables()
    {
        var plan = Plan();
        plan.Publish([HostW, HostA], Now);

        plan.Seat(Ann, 1);

        Assert.DoesNotContain(Ann, plan.Published!.Single(t => t.GameId == Wingspan).Seats);
    }

    [Fact]
    public void Choosing_the_games_again_keeps_seats_at_tables_that_still_run()
    {
        var plan = Plan();
        plan.Seat(Ann, 1);
        plan.Seat(Ben, 2);

        plan.SetGames([new TableGame(Wingspan, HostW, 2, 3)]);

        Assert.Equal([HostW, Ann], TableOf(plan, Wingspan).Seats);
        Assert.Equal([Ben, HostA], plan.Unseated([Ben, HostA]));
    }

    [Fact]
    public void An_organiser_can_change_a_tables_host_and_limits()
    {
        var plan = Plan();
        plan.Seat(Ann, 1);

        Assert.Null(plan.OverrideTable(1, Ann, 2, 5));

        var table = TableOf(plan, Wingspan);
        Assert.Equal(Ann, table.Host);
        Assert.Equal(5, table.MaxPlayers);
        Assert.Contains(HostW, table.Seats); // the old host keeps their seat as a player
    }

    [Fact]
    public void A_tables_maximum_cannot_drop_below_the_people_already_seated()
    {
        var plan = Plan();
        plan.Seat(Ann, 1);
        plan.Seat(Ben, 1);

        Assert.Equal("too-many-seated", plan.OverrideTable(1, HostW, 2, 2)!.Code);
    }
}

/// <summary>
/// #55 WP1 (FR-005; data-model.md Proposal.Snapshot): a proposal keeps the rule data it was built with in the plan's
/// proposals JSON, as Snapshot.RuleData.KeepApart and Newcomers; a proposal stored before has none.
/// </summary>
public sealed class ProposalSnapshotStorageTests : IDisposable
{
    private readonly Microsoft.Data.Sqlite.SqliteConnection _connection = new("Data Source=:memory:");

    public ProposalSnapshotStorageTests() => _connection.Open();

    public void Dispose() => _connection.Dispose();

    private GameKnights.Seating.Data.SeatingDbContext Db()
    {
        var db = new GameKnights.Seating.Data.SeatingDbContext(
            Microsoft.EntityFrameworkCore.SqliteDbContextOptionsBuilderExtensions.UseSqlite(
                new Microsoft.EntityFrameworkCore.DbContextOptionsBuilder<GameKnights.Seating.Data.SeatingDbContext>(), _connection).Options);
        db.Database.EnsureCreated();
        return db;
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_proposals_rule_data_round_trips_through_the_stored_json()
    {
        var night = GameNightId.New();
        var (a, b, c) = (PersonId.New(), PersonId.New(), PersonId.New());
        var data = new ProposalRuleData([new GameKnights.Seating.Contracts.KeepApartPairDto(Guid.NewGuid(), a, b)], [c]);
        await using (var db = Db())
        {
            var plan = SeatingPlan.Start(night);
            plan.Keep("Borda", null, 1, DateTimeOffset.UnixEpoch, new GameKnights.Seating.Contracts.TableProposal([], null), new SeatingSnapshot(data));
            plan.Keep("ByHand", null, 1, DateTimeOffset.UnixEpoch, new GameKnights.Seating.Contracts.TableProposal([], null));
            db.Plans.Add(plan);
            await db.SaveChangesAsync(Ct);
        }

        await using (var db = Db())
        {
            var select = $"SELECT Proposals AS Value FROM \"{db.Model.FindEntityType(typeof(SeatingPlan))!.GetTableName()}\"";
            var json = await db.Database.SqlQueryRaw<string>(select).SingleAsync(Ct);
            Assert.Contains("\"Snapshot\":{\"RuleData\":{\"KeepApart\":[", json, StringComparison.Ordinal);
            Assert.Contains("\"Newcomers\":[\"" + c.Value, json, StringComparison.Ordinal);

            var stored = await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.SingleAsync(db.Plans, Ct);
            var kept = stored.Proposals[0].Snapshot!.RuleData;
            Assert.Equal(data.KeepApart, kept.KeepApart);
            Assert.Equal(data.Newcomers, kept.Newcomers);
            Assert.Null(stored.Proposals[1].Snapshot);
        }
    }

    [Fact]
    public async Task A_proposal_stored_before_rule_data_was_kept_reads_with_none()
    {
        await using (var db = Db())
        {
            db.Plans.Add(SeatingPlan.Start(GameNightId.New()));
            await db.SaveChangesAsync(Ct);
            var table = db.Model.FindEntityType(typeof(SeatingPlan))!.GetTableName();
            var update = $"UPDATE \"{table}\" SET Proposals = {{0}}";
            var old = $"[{{\"Id\":\"{Guid.NewGuid()}\",\"Strategy\":\"Borda\",\"GamesToRun\":null,\"Seed\":1,\"At\":\"2026-12-01T00:00:00+00:00\",\"Tables\":[],\"Warnings\":[],\"Adopted\":false}}]";
            await db.Database.ExecuteSqlRawAsync(update, [old], Ct);
        }

        await using (var db = Db())
        {
            var stored = await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.SingleAsync(db.Plans, Ct);
            Assert.Null(Assert.Single(stored.Proposals).Snapshot);
        }
    }
}
