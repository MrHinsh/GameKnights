using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace GameKnights.GameNights.Data;

/// <summary>
/// Lets `dotnet ef migrations add` build the context. Migrations target SQLite, the database every
/// deployment uses; Aspire's SQL Server dev database is created from the model instead.
/// </summary>
public sealed class GameNightsDesignTimeFactory : IDesignTimeDbContextFactory<GameNightsDbContext>
{
    public GameNightsDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<GameNightsDbContext>()
            .UseSqlite("Data Source=design-time.db", s => s.MigrationsHistoryTable("gamenights___Migrations"))
            .Options);
}
