using System.Globalization;
using GameKnights.Host.Persistence;
using GameKnights.Membership.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace GameKnights.Tests.Integration;

/// <summary>
/// EF Core's SQLite migration lock (__EFMigrationsLock) left behind by a start that died, or by an old and a new
/// container opening the same file during a deploy, must never keep the site on "Preparing the database".
/// </summary>
public sealed class MigrationLockTests : IDisposable
{
    private readonly string _file = Path.Combine(Path.GetTempPath(), $"bgc-lock-{Guid.NewGuid():N}.db");

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private MembershipDbContext Context() => new(new DbContextOptionsBuilder<MembershipDbContext>()
        .UseSqlite($"Data Source={_file};Pooling=False", s => s.MigrationsHistoryTable(MembershipDbContext.MigrationsTable)).Options);

    private async Task LockAsync(DateTimeOffset at)
    {
        await using var c = new SqliteConnection($"Data Source={_file};Pooling=False");
        await c.OpenAsync(Ct);
        await using var cmd = c.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS "__EFMigrationsLock" ("Id" INTEGER NOT NULL CONSTRAINT "PK___EFMigrationsLock" PRIMARY KEY, "Timestamp" TEXT NOT NULL);
            INSERT OR REPLACE INTO "__EFMigrationsLock" ("Id", "Timestamp") VALUES (1, $at);
            """;
        cmd.Parameters.AddWithValue("$at", at.ToString("yyyy-MM-dd HH:mm:ss.FFFFFFFzzz", CultureInfo.InvariantCulture));
        await cmd.ExecuteNonQueryAsync(Ct);
    }

    private async Task<long> LocksAsync()
    {
        await using var c = new SqliteConnection($"Data Source={_file};Pooling=False");
        await c.OpenAsync(Ct);
        await using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) FROM \"__EFMigrationsLock\"";
        return (long)(await cmd.ExecuteScalarAsync(Ct))!;
    }

    [Fact]
    public async Task A_lock_left_by_a_start_that_died_is_released_and_the_migrations_run()
    {
        await LockAsync(DateTimeOffset.UtcNow - Database.MigrationLockStaleAfter - TimeSpan.FromMinutes(1));

        await using var db = Context();
        await Database.PrepareAsync(db, Ct).WaitAsync(TimeSpan.FromSeconds(60), Ct);

        Assert.Empty(await db.Database.GetPendingMigrationsAsync(Ct));
        Assert.Equal(0, await LocksAsync());
    }

    [Fact]
    public async Task A_database_with_nothing_to_migrate_does_not_wait_on_another_containers_lock()
    {
        await using (var first = Context())
        {
            await Database.PrepareAsync(first, Ct);
        }

        // Another container has just taken the lock: this start has nothing to apply, so it neither waits nor takes it away.
        await LockAsync(DateTimeOffset.UtcNow);
        await using var db = Context();
        await Database.PrepareAsync(db, Ct).WaitAsync(TimeSpan.FromSeconds(30), Ct);

        Assert.Equal(1, await LocksAsync());
    }

    [Fact]
    public async Task A_start_with_migrations_waits_on_a_young_lock_only_until_it_is_stale()
    {
        await LockAsync(DateTimeOffset.UtcNow);
        await using var db = Context();

        await Database.ReleaseStaleMigrationLockAsync(db, TimeProvider.System, TimeSpan.FromSeconds(3), wait: true, Ct)
            .WaitAsync(TimeSpan.FromSeconds(30), Ct);

        Assert.Equal(0, await LocksAsync());
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        foreach (var f in new[] { _file, _file + "-wal", _file + "-shm", _file + "-journal" })
        {
            try { File.Delete(f); } catch (IOException) { }
        }
    }
}
