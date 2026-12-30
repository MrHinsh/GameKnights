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
        services.TryAddScoped<RequestReads>();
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
        // A module with nothing to apply takes no lock: an old and a new container that overlap on one file during a
        // deploy then never wait on each other's lock.
        var pending = (await db.Database.GetPendingMigrationsAsync(ct)).Any();
        await ReleaseStaleMigrationLockAsync(db, TimeProvider.System, MigrationLockStaleAfter, wait: pending, ct);
        if (pending)
        {
            await db.Database.MigrateAsync(ct);
        }
    }

    /// <summary>How old a migration lock must be before it is taken to be left over: migrations here take seconds.</summary>
    public static readonly TimeSpan MigrationLockStaleAfter = TimeSpan.FromMinutes(2);

    /// <summary>
    /// EF Core's SQLite migration lock is a row in __EFMigrationsLock, and EF waits for it without end. A start that
    /// is killed while migrating, or two containers opening the same file while a deploy swaps them, can leave the
    /// row behind, and every later start then waits on it forever ("Preparing the database"). The site is one
    /// instance and migrates in seconds, so a lock older than <paramref name="staleAfter"/> can only be left over:
    /// it is released. With <paramref name="wait"/> (this start has migrations to apply) a younger lock is waited on
    /// until it is released by its holder or grows stale, so the wait always ends; without, a younger lock is left
    /// to its holder.
    /// </summary>
    public static async Task ReleaseStaleMigrationLockAsync(
        DbContext db, TimeProvider clock, TimeSpan staleAfter, bool wait, CancellationToken ct)
    {
        while (true)
        {
            var exists = await db.Database.SqlQueryRaw<int>(
                "SELECT COUNT(*) AS \"Value\" FROM sqlite_master WHERE type = 'table' AND name = '__EFMigrationsLock'").SingleAsync(ct);
            if (exists == 0)
            {
                return;
            }

            var stamps = await db.Database.SqlQueryRaw<string>("SELECT CAST(\"Timestamp\" AS TEXT) AS \"Value\" FROM \"__EFMigrationsLock\"").ToListAsync(ct);
            if (stamps.Count == 0)
            {
                return;
            }

            var now = clock.GetUtcNow();
            var stale = stamps.All(s => !DateTimeOffset.TryParse(s, System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.AssumeUniversal, out var at) || now - at >= staleAfter);
            if (stale)
            {
                await db.Database.ExecuteSqlRawAsync("DELETE FROM \"__EFMigrationsLock\"", ct);
                db.GetInfrastructure().GetService<Microsoft.Extensions.Logging.ILoggerFactory>()?
                    .CreateLogger("GameKnights.Database").LogWarning("Released a migration lock left by a start that did not finish.");
                return;
            }

            if (!wait)
            {
                return;
            }

            await Task.Delay(TimeSpan.FromSeconds(2), clock, ct);
        }
    }
}