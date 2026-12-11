using GameKnights.Host.Persistence;
using GameKnights.Membership.Data;
using GameKnights.Seating.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace GameKnights.Tests.Integration;

/// <summary>
/// FR-022b: the newcomer marks move from Seating to Membership. A club whose organisers marked people new
/// or not new under Seating keeps every mark after the app starts, now on each person's membership.
/// </summary>
public sealed class NewcomerMarkMigrationTests : IDisposable
{
    private readonly string _file = Path.Combine(Path.GetTempPath(), $"newcomers-{Guid.NewGuid():N}.db");

    private MembershipDbContext Membership() => new(new DbContextOptionsBuilder<MembershipDbContext>()
        .UseSqlite($"Data Source={_file}", s => s.MigrationsHistoryTable(MembershipDbContext.MigrationsTable))
        .Options);

    private SeatingDbContext Seating() => new(new DbContextOptionsBuilder<SeatingDbContext>()
        .UseSqlite($"Data Source={_file}", s => s.MigrationsHistoryTable("seating___Migrations"))
        .Options);

    [Fact]
    public async Task Marks_kept_by_Seating_are_on_the_memberships_after_the_app_starts()
    {
        var ct = TestContext.Current.CancellationToken;
        Guid marked = Guid.NewGuid(), unmarked = Guid.NewGuid(), plain = Guid.NewGuid();
        await using (var old = Membership())
        {
            await old.GetService<IMigrator>().MigrateAsync("WelcomeCostAndMapLink", ct);
            foreach (var p in new[] { marked, unmarked, plain })
            {
                // As EF writes a Guid in SQLite: upper case text.
                await old.Database.ExecuteSqlRawAsync(
                    "INSERT INTO membership_Membership (PersonId, Role, JoinedAt, IsSystemAdmin) VALUES ({0}, 'Member', '2026-01-01 00:00:00+00:00', 0)",
                    [p.ToString().ToUpperInvariant()], ct);
            }
        }

        await using (var old = Seating())
        {
            await old.GetService<IMigrator>().MigrateAsync("SeatingMergeRecords", ct);
            // As Seating wrote them: JSON arrays of lower case ids.
            await old.Database.ExecuteSqlRawAsync("INSERT INTO seating_PlacementSetting (Key, Value) VALUES ('newcomers', {0})", [$"[\"{marked}\"]"], ct);
            await old.Database.ExecuteSqlRawAsync("INSERT INTO seating_PlacementSetting (Key, Value) VALUES ('not-newcomers', {0})", [$"[\"{unmarked}\"]"], ct);
            await old.Database.ExecuteSqlRawAsync("INSERT INTO seating_PlacementSetting (Key, Value) VALUES ('series-of-night:x', 'not json')", ct);
        }

        // The app starts: Membership migrates before Seating.
        await using (var db = Membership())
        {
            await Database.PrepareAsync(db, ct);
        }

        await using (var db = Seating())
        {
            await Database.PrepareAsync(db, ct);
        }

        await using var after = Membership();
        var marks = await after.Memberships.AsNoTracking().ToDictionaryAsync(m => m.PersonId.Value, m => m.NewcomerMark, ct);
        Assert.True(marks[marked]);
        Assert.False(marks[unmarked]);
        Assert.Null(marks[plain]);
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        File.Delete(_file);
    }
}
