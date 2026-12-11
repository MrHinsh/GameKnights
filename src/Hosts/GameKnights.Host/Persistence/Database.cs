using GameKnights.SharedKernel.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Storage;

namespace GameKnights.Host.Persistence;

/// <summary>Which database the app uses: SQL Server (Azure, Aspire) or SQLite (no-Docker dev, tests).</summary>
public static class Database
{
    private static readonly List<Type> Modules = [];
    private static readonly Lock ModulesLock = new();

    /// <summary>
    /// Every module's DbContext, in dependency order: a copy, since several app instances (the test hosts)
    /// register at once. The dispatcher delivers outboxes in this order.
    /// </summary>
    public static IReadOnlyList<Type> ModuleContexts
    {
        get
        {
            lock (ModulesLock)
            {
                return [.. Modules];
            }
        }
    }

    /// <summary>Database:SqliteJournal; DELETE on App Service, unset elsewhere.</summary>
    private static string? SqliteJournal { get; set; }

    public static IServiceCollection AddModuleDbContext<TContext>(this IServiceCollection services, IConfiguration config)
        where TContext : OutboxDbContextBase
    {
        var sql = config.GetConnectionString("club");
        var sqlite = config["Database:Sqlite"] ?? "Data Source=club.db";
        SqliteJournal = config["Database:SqliteJournal"];
        if (string.IsNullOrWhiteSpace(sql)
            && Path.GetDirectoryName(new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder(sqlite).DataSource) is { Length: > 0 } folder)
        {
            // SQLite creates the file but not its folder, e.g. /home/data on App Service.
            Directory.CreateDirectory(folder);
        }

        services.AddDbContext<TContext>(o =>
        {
            o.AddInterceptors(GameKnights.Host.Diagnostics.ServerTiming.Db);
            if (!string.IsNullOrWhiteSpace(sql))
            {
                o.UseSqlServer(sql, s => s.EnableRetryOnFailure().MigrationsHistoryTable("__Migrations", typeof(TContext).Name.Replace("DbContext", "", StringComparison.Ordinal).ToLowerInvariant()));
            }
            else
            {
                // Writers wait their turn for the file instead of failing (SqliteWriteWaits).
                o.UseWaitingSqlite(sqlite, s => s.MigrationsHistoryTable(typeof(TContext).Name.Replace("DbContext", "", StringComparison.Ordinal).ToLowerInvariant() + "___Migrations"));
            }
        });
        lock (ModulesLock)
        {
            if (!Modules.Contains(typeof(TContext)))
            {
                Modules.Add(typeof(TContext));
            }
        }

        return services;
    }

    /// <summary>
    /// Create the database and each module's tables if they are missing. Safe to run on every start.
    /// </summary>
    public static async Task EnsureCreatedAsync(IServiceProvider services, CancellationToken ct = default)
    {
        using var scope = services.CreateScope();
        foreach (var type in ModuleContexts)
        {
            await PrepareAsync((OutboxDbContextBase)scope.ServiceProvider.GetRequiredService(type), ct);
        }
    }

    /// <summary>Create, migrate or bring up to date one module's tables. Safe to run on every start.</summary>
    public static async Task PrepareAsync(OutboxDbContextBase db, CancellationToken ct = default)
    {
        var creator = db.GetInfrastructure().GetRequiredService<IRelationalDatabaseCreator>();
        if (!await creator.ExistsAsync(ct))
        {
            await creator.CreateAsync(ct);
        }

        // EF Core creates SQLite files in WAL mode, which needs shared memory that App Service's network
        // file share cannot give, and corrupts the file there. Database:SqliteJournal=DELETE (set by
        // infra) switches to the rollback journal; local runs and tests keep WAL.
        if (db.Database.IsSqlite() && string.Equals(SqliteJournal, "DELETE", StringComparison.OrdinalIgnoreCase))
        {
            await db.Database.ExecuteSqlRawAsync("PRAGMA journal_mode=DELETE;", ct);
        }

        // Modules with migrations (SQLite, as every deployment uses) are migrated; a database made
        // before the module had migrations is first marked as holding the baseline, so nothing is lost.
        if (db.Database.GetMigrations().Any() && db.Database.IsSqlite())
        {
            await BaselineAsync(db, ct);
            await ClearStaleMigrationLockAsync(db, ct);
            await db.Database.MigrateAsync(ct);
            return;
        }

        if (!await TablesExistAsync(db, ct))
        {
            await creator.CreateTablesAsync(ct);
        }
    }

    /// <summary>
    /// EF Core's SQLite migration lock is a row in __EFMigrationsLock. A start that is killed while migrating
    /// (App Service stops a container that misses its start-up probe) leaves the row, and every later start then
    /// waits on it forever, so the site never comes up. The site is one instance and migrates in order, so a
    /// lock older than a few minutes can only be left over from a start that died.
    /// </summary>
    private static async Task ClearStaleMigrationLockAsync(OutboxDbContextBase db, CancellationToken ct)
    {
        var exists = await db.Database.SqlQueryRaw<int>(
            "SELECT COUNT(*) AS \"Value\" FROM sqlite_master WHERE type = 'table' AND name = '__EFMigrationsLock'").SingleAsync(ct);
        if (exists == 0)
        {
            return;
        }

        var cleared = await db.Database.ExecuteSqlRawAsync(
            "DELETE FROM \"__EFMigrationsLock\" WHERE \"Timestamp\" < {0}",
            [DateTimeOffset.UtcNow.AddMinutes(-5).ToString("yyyy-MM-dd HH:mm:ss.FFFFFFzzz", System.Globalization.CultureInfo.InvariantCulture)],
            ct);
        if (cleared > 0)
        {
            db.GetInfrastructure().GetService<Microsoft.Extensions.Logging.ILoggerFactory>()?
                .CreateLogger("GameKnights.Database").LogWarning("Cleared a migration lock left by a start that did not finish.");
        }
    }

    /// <summary>
    /// A database created from the model before migrations existed has the baseline's tables but no
    /// history: record the first migration as applied so Migrate adds only what came after it.
    /// </summary>
    private static async Task BaselineAsync(OutboxDbContextBase db, CancellationToken ct)
    {
        if ((await db.Database.GetAppliedMigrationsAsync(ct)).Any() || !await TablesExistAsync(db, ct))
        {
            return;
        }

        var history = db.GetService<IHistoryRepository>();
        await history.CreateIfNotExistsAsync(ct);
        var version = typeof(DbContext).Assembly.GetName().Version?.ToString(3) ?? "10.0.0";
        await db.Database.ExecuteSqlRawAsync(history.GetInsertScript(new HistoryRow(db.Database.GetMigrations().First(), version)), ct);
    }

    private static async Task<bool> TablesExistAsync(OutboxDbContextBase db, CancellationToken ct)
    {
        try
        {
            _ = await db.Outbox.AnyAsync(ct);
            return true;
        }
        catch (Exception e) when (e is Microsoft.Data.Sqlite.SqliteException or Microsoft.Data.SqlClient.SqlException)
        {
            return false;
        }
    }
}
