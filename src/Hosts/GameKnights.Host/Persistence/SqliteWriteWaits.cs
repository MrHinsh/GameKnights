using System.Data.Common;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;

namespace GameKnights.Host.Persistence;

/// <summary>
/// SQLite lets one writer in at a time. On App Service the file sits on a network share with the rollback
/// journal, so a writer that finds the file locked must wait its turn instead of failing at once.
/// </summary>
/// <remarks>
/// Three layers, all set in <see cref="Database"/> for every module's context:
/// <list type="number">
/// <item>Every connection sets SQLite's own busy timeout (<see cref="BusyTimeout"/>): SQLite then retries a
/// locked file itself, for every statement, the commit and reading the schema included. Microsoft.Data.Sqlite
/// does not set one; it only retries a busy step in its own loop, up to the command timeout.</item>
/// <item>Writes take the write lock first: SaveChanges and any transaction EF Core opens start with
/// BEGIN IMMEDIATE (Microsoft.Data.Sqlite's default for a transaction that is not deferred), so a reader never
/// has to upgrade its lock mid-transaction, which SQLite refuses at once without waiting.</item>
/// <item>What still fails busy or locked (error 5 or 6) is run again by <see cref="SqliteBusyRetry"/>, a few
/// times with growing, jittered delays: SaveChanges as a whole, so nothing is half saved.</item>
/// </list>
/// </remarks>
public static class SqliteWriteWaits
{
    /// <summary>How long a statement waits for the file's lock before SQLite reports it busy.</summary>
    public static readonly TimeSpan BusyTimeout = TimeSpan.FromSeconds(15);

    /// <summary>Further attempts after a busy or locked failure.</summary>
    public const int Retries = 4;

    /// <summary>The longest wait between two attempts.</summary>
    public static readonly TimeSpan MaxRetryDelay = TimeSpan.FromSeconds(5);

    private const int SqliteBusy = 5;
    private const int SqliteLocked = 6;

    /// <summary>Use SQLite with the waits and retries, the way every module's context does.</summary>
    public static DbContextOptionsBuilder UseWaitingSqlite(this DbContextOptionsBuilder options, string connectionString,
        Action<Microsoft.EntityFrameworkCore.Infrastructure.SqliteDbContextOptionsBuilder>? sqlite = null)
    {
        // The command timeout (Microsoft.Data.Sqlite's own busy loop) is kept above the busy timeout, so SQLite's wait decides.
        var builder = new SqliteConnectionStringBuilder(connectionString);
        if (builder.DefaultTimeout < (int)BusyTimeout.TotalSeconds * 2)
        {
            builder.DefaultTimeout = (int)BusyTimeout.TotalSeconds * 2;
        }

        options.AddInterceptors(BusyTimeoutOnOpen.Instance);
        return options.UseSqlite(builder.ToString(), s =>
        {
            s.ExecutionStrategy(d => new SqliteBusyRetry(d));
            sqlite?.Invoke(s);
        });
    }

    /// <summary>Whether the failure is SQLite finding the file busy or a table locked.</summary>
    public static bool IsBusy(Exception? e)
    {
        for (; e is not null; e = e.InnerException)
        {
            if (e is SqliteException { SqliteErrorCode: SqliteBusy or SqliteLocked })
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Sets SQLite's busy timeout on each connection as it opens.</summary>
    private sealed class BusyTimeoutOnOpen : DbConnectionInterceptor
    {
        public static readonly BusyTimeoutOnOpen Instance = new();
        private static readonly string Pragma = $"PRAGMA busy_timeout = {(int)BusyTimeout.TotalMilliseconds};";

        public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData)
        {
            using var command = connection.CreateCommand();
            command.CommandText = Pragma;
            command.ExecuteNonQuery();
        }

        public override async Task ConnectionOpenedAsync(DbConnection connection, ConnectionEndEventData eventData, CancellationToken cancellationToken = default)
        {
            await using var command = connection.CreateCommand();
            command.CommandText = Pragma;
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
    }
}

/// <summary>
/// Runs a save or query again when SQLite reports the file busy or locked: up to <see cref="SqliteWriteWaits.Retries"/>
/// more times, with EF Core's growing, randomised delays capped at <see cref="SqliteWriteWaits.MaxRetryDelay"/>.
/// </summary>
public sealed class SqliteBusyRetry(ExecutionStrategyDependencies dependencies)
    : ExecutionStrategy(dependencies, SqliteWriteWaits.Retries, SqliteWriteWaits.MaxRetryDelay)
{
    protected override bool ShouldRetryOn(Exception exception) => SqliteWriteWaits.IsBusy(exception);
}
