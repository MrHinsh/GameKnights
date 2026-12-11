using GameKnights.Host.Persistence;
using GameKnights.SharedKernel.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace GameKnights.Tests.Integration;

/// <summary>
/// On SQLite only one writer is in at a time. Writers that meet a locked file wait their turn and succeed,
/// on the rollback journal App Service uses, instead of failing with "database is locked".
/// </summary>
public sealed class SqliteWritersWaitTests : IDisposable
{
    private readonly string _file = Path.Combine(Path.GetTempPath(), $"writers-{Guid.NewGuid():N}.db");

    private string Connection => $"Data Source={_file}";

    private WritersDbContext NewContext() => new((DbContextOptions<WritersDbContext>)new DbContextOptionsBuilder<WritersDbContext>().UseWaitingSqlite(Connection).Options);

    private async Task CreateAsync(CancellationToken ct)
    {
        await using var db = NewContext();
        await db.Database.EnsureCreatedAsync(ct);
        await db.Database.ExecuteSqlRawAsync("PRAGMA journal_mode=DELETE;", ct);
    }

    [Fact]
    public async Task Every_connection_waits_for_a_locked_file()
    {
        var ct = TestContext.Current.CancellationToken;
        await CreateAsync(ct);
        await using var db = NewContext();
        await db.Database.OpenConnectionAsync(ct);
        await using var read = db.Database.GetDbConnection().CreateCommand();
        read.CommandText = "PRAGMA busy_timeout;";
        var timeout = Convert.ToInt64(await read.ExecuteScalarAsync(ct), System.Globalization.CultureInfo.InvariantCulture);
        Assert.Equal((long)SqliteWriteWaits.BusyTimeout.TotalMilliseconds, timeout);
    }

    [Fact]
    public async Task A_save_waits_while_another_writer_holds_the_lock()
    {
        var ct = TestContext.Current.CancellationToken;
        await CreateAsync(ct);

        // Another writer holds the file's write lock for a while, as a worker's save does.
        await using var other = new SqliteConnection(Connection);
        await other.OpenAsync(ct);
        await using var holding = other.BeginTransaction(deferred: false);
        await using (var insert = other.CreateCommand())
        {
            insert.CommandText = "INSERT INTO w_Outbox (EventId, Type, Payload, OccurredAt) VALUES ('00000000-0000-0000-0000-000000000001', 'held', '{}', '2026-01-01')";
            await insert.ExecuteNonQueryAsync(ct);
        }

        await using var db = NewContext();
        db.Outbox.Add(Message("waited"));
        var save = db.SaveChangesAsync(ct);
        await Task.Delay(TimeSpan.FromSeconds(1), ct);
        Assert.False(save.IsCompleted);

        await holding.CommitAsync(ct);
        await save;

        await using var check = NewContext();
        Assert.Equal(2, await check.Outbox.CountAsync(ct));
    }

    [Fact]
    public async Task Many_contexts_writing_at_once_all_succeed()
    {
        var ct = TestContext.Current.CancellationToken;
        await CreateAsync(ct);

        await Task.WhenAll(Enumerable.Range(0, 8).Select(writer => Task.Run(async () =>
        {
            for (var i = 0; i < 15; i++)
            {
                await using var db = NewContext();
                // Read, then write: the write lock is taken when the save starts, so no upgrade can fail.
                _ = await db.Outbox.CountAsync(ct);
                db.Outbox.Add(Message($"{writer}-{i}"));
                await db.SaveChangesAsync(ct);
            }
        }, ct)));

        await using var check = NewContext();
        Assert.Equal(8 * 15, await check.Outbox.CountAsync(ct));
    }

    [Theory]
    [InlineData(5, true)]
    [InlineData(6, true)]
    [InlineData(1, false)]
    public void Only_busy_and_locked_are_tried_again(int code, bool retried)
    {
        var inner = new SqliteException("database is locked", code);
        Assert.Equal(retried, SqliteWriteWaits.IsBusy(new DbUpdateException("save failed", inner)));
    }

    private static OutboxMessage Message(string type) => new()
    {
        EventId = Guid.NewGuid(),
        Type = type,
        Payload = "{}",
        OccurredAt = DateTimeOffset.UtcNow,
    };

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        foreach (var f in new[] { _file, _file + "-journal" })
        {
            if (File.Exists(f))
            {
                File.Delete(f);
            }
        }
    }

    /// <summary>A module's context reduced to its outbox: the shared base every module's context uses.</summary>
    private sealed class WritersDbContext(DbContextOptions<WritersDbContext> options) : OutboxDbContextBase(options)
    {
        public override string Schema => "w";
    }
}
