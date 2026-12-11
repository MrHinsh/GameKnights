using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace GameKnights.Stats.Data;

/// <summary>
/// Lets `dotnet ef migrations add` build the context. Migrations target SQLite, the database every
/// deployment uses; Aspire's SQL Server dev database is created from the model instead.
/// </summary>
public sealed class StatsDesignTimeFactory : IDesignTimeDbContextFactory<StatsDbContext>
{
    public StatsDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<StatsDbContext>()
            .UseSqlite("Data Source=design-time.db", s => s.MigrationsHistoryTable("stats___Migrations"))
            .Options);
}
