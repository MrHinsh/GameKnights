using GameKnights.SharedKernel.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace GameKnights.Host.Persistence;

/// <summary>The app's one database: a SQLite file (every deployment, local runs and tests).</summary>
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
        var sqlite = config["Database:Sqlite"] ?? "Data Source=club.db";
        SqliteJournal = config["Database:SqliteJournal"];
        if (Path.GetDirectoryName(new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder(sqlite).DataSource) is { Length: > 0 } folder)
        {
            // SQLite creates the file but not its folder, e.g. /home/data on App Service.
            Directory.CreateDirectory(folder);
        }

        services.TryAddSingleton<Maintenance>();
        services.TryAddSingleton<MaintenanceWrites>();
        services.AddDbContext<TContext>((sp, o) =>
        {
            // MaintenanceWrites: no saves while a backup is restored (T264).
            o.AddInterceptors(GameKnights.Host.Diagnostics.ServerTiming.Db, sp.GetRequiredService<MaintenanceWrites>());
            // Writers wait their turn for the file instead of failing (SqliteWriteWaits).
            o.UseWaitingSqlite(sqlite, s => s.MigrationsHistoryTable(typeof(TContext).Name.Replace("DbContext", "", StringComparison.Ordinal).ToLowerInvariant() + "___Migrations"));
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

    /// <summary>Create the file if it is missing and apply the module's migrations. Safe to run on every start.</summary>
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
        if (string.Equals(SqliteJournal, "DELETE", StringComparison.OrdinalIgnoreCase))
        {
            await db.Database.ExecuteSqlRawAsync("PRAGMA journal_mode=DELETE;", ct);
        }

        // Every module has migrations; they only add, so existing rows are kept (MigrationKeepsDataTests).
        await ClearStaleMigrationLockAsync(db, ct);
        await db.Database.MigrateAsync(ct);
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
}