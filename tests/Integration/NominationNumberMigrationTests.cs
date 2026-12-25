using GameKnights.Host.Persistence;
using GameKnights.Selection.Data;
using GameKnights.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace GameKnights.Tests.Integration;

/// <summary>
/// FR-019 (#113): nominations made before they had numbers are numbered in the order they were made, each host on each night
/// from 1; a withdrawn one holds no number a later game can't use. Ballots start with no any game.
/// </summary>
public sealed class NominationNumberMigrationTests : IDisposable
{
    private readonly string _file = Path.Combine(Path.GetTempPath(), $"numbers-{Guid.NewGuid():N}.db");

    private SelectionDbContext Selection() => new(new DbContextOptionsBuilder<SelectionDbContext>()
        .UseSqlite($"Data Source={_file}", s => s.MigrationsHistoryTable("selection___Migrations"))
        .Options);

    [Fact]
    public async Task Existing_nominations_are_numbered_in_the_order_they_were_made()
    {
        var ct = TestContext.Current.CancellationToken;
        Guid night = Guid.NewGuid(), other = Guid.NewGuid(), ann = Guid.NewGuid(), ben = Guid.NewGuid();
        // Made in this order; ids that would sort the other way, so the order can only be the one they were made in.
        (Guid Id, Guid Night, Guid Host, bool Withdrawn)[] made =
        [
            (Guid.Parse("f0000000-0000-0000-0000-000000000001"), night, ann, true),
            (Guid.Parse("e0000000-0000-0000-0000-000000000002"), night, ann, false),
            (Guid.Parse("d0000000-0000-0000-0000-000000000003"), night, ben, false),
            (Guid.Parse("c0000000-0000-0000-0000-000000000004"), night, ann, false),
            (Guid.Parse("b0000000-0000-0000-0000-000000000005"), other, ann, false),
            (Guid.Parse("a0000000-0000-0000-0000-000000000006"), night, ann, false),
        ];
        await using (var old = Selection())
        {
            await old.GetService<IMigrator>().MigrateAsync("ClubSelectionDefaults", ct);
            foreach (var n in made)
            {
                // As EF writes a Guid in SQLite: upper case text.
                await old.Database.ExecuteSqlRawAsync(
                    "INSERT INTO selection_Nomination (Id, GameNightId, HostPersonId, GameId, Preferred, MinPlayers, MaxPlayers, CopyOwnerPersonId, Withdrawn, Expansions, Teaching) VALUES ({0}, {1}, {2}, {3}, 0, 2, 4, {2}, {4}, '[]', 'WatchVideo')",
                    [n.Id.ToString().ToUpperInvariant(), n.Night.ToString().ToUpperInvariant(), n.Host.ToString().ToUpperInvariant(), Guid.NewGuid().ToString().ToUpperInvariant(), n.Withdrawn], ct);
            }

            await old.Database.ExecuteSqlRawAsync(
                "INSERT INTO selection_Ballot (Id, GameNightId, PersonId, Ranks, Ok, No, Teach, Channel, IsProxy, UpdatedAt) VALUES ({0}, {1}, {2}, '[]', '[]', '[]', '{{}}', 'OpenLink', 0, '2026-12-01 18:00:00+00:00')",
                [Guid.NewGuid().ToString().ToUpperInvariant(), night.ToString().ToUpperInvariant(), ben.ToString().ToUpperInvariant()], ct);
        }

        await using (var db = Selection())
        {
            await Database.PrepareAsync(db, ct);
        }

        await using var after = Selection();
        var numbers = await after.Nominations.AsNoTracking().ToDictionaryAsync(n => n.Id, n => n.Number, ct);
        Assert.Equal([1, 2, 3], new[] { made[1], made[3], made[5] }.Select(n => numbers[n.Id]).ToArray());
        Assert.Equal((1, 1), (numbers[made[2].Id], numbers[made[4].Id]));
        Assert.True(numbers[made[0].Id] >= 1);
        Assert.False((await after.Ballots.AsNoTracking().SingleAsync(ct)).AnyGame);
        Assert.Equal(new GameNightId(other), (await after.Nominations.AsNoTracking().SingleAsync(n => n.Id == made[4].Id, ct)).GameNightId);
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        File.Delete(_file);
    }
}
