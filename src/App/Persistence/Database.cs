using BoardGameClub.SharedKernel.Adapters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;

namespace BoardGameClub.App.Persistence;

/// <summary>Which database the app uses: SQL Server (Azure, Aspire) or SQLite (no-Docker dev, tests).</summary>
public static class Database
{
    /// <summary>Every module's DbContext, in dependency order. The dispatcher delivers outboxes in this order.</summary>
    public static List<Type> ModuleContexts { get; } = [];

    public static IServiceCollection AddModuleDbContext<TContext>(this IServiceCollection services, IConfiguration config)
        where TContext : OutboxDbContextBase
    {
        var sql = config.GetConnectionString("club");
        var sqlite = config["Database:Sqlite"] ?? "Data Source=club.db";
        if (string.IsNullOrWhiteSpace(sql)
            && Path.GetDirectoryName(new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder(sqlite).DataSource) is { Length: > 0 } folder)
        {
            // SQLite creates the file but not its folder, e.g. /home/data on App Service.
            Directory.CreateDirectory(folder);
        }

        services.AddDbContext<TContext>(o =>
        {
            if (!string.IsNullOrWhiteSpace(sql))
            {
                o.UseSqlServer(sql, s => s.EnableRetryOnFailure().MigrationsHistoryTable("__Migrations", typeof(TContext).Name.Replace("DbContext", "", StringComparison.Ordinal).ToLowerInvariant()));
            }
            else
            {
                o.UseSqlite(sqlite);
            }
        });
        if (!ModuleContexts.Contains(typeof(TContext)))
        {
            ModuleContexts.Add(typeof(TContext));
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
            var db = (OutboxDbContextBase)scope.ServiceProvider.GetRequiredService(type);
            var creator = db.GetInfrastructure().GetRequiredService<IRelationalDatabaseCreator>();
            if (!await creator.ExistsAsync(ct))
            {
                await creator.CreateAsync(ct);
            }

            if (db.Database.GetMigrations().Any())
            {
                await db.Database.MigrateAsync(ct);
                continue;
            }

            if (!await TablesExistAsync(db, ct))
            {
                await creator.CreateTablesAsync(ct);
            }
        }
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
