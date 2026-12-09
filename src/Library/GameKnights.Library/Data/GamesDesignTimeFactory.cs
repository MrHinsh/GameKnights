using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace GameKnights.Library.Data;

/// <summary>
/// Lets `dotnet ef migrations add` build the context. Migrations target SQLite, the database every
/// deployment uses; Aspire's SQL Server dev database is created from the model instead.
/// </summary>
public sealed class GamesDesignTimeFactory : IDesignTimeDbContextFactory<GamesDbContext>
{
    public GamesDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<GamesDbContext>()
            .UseSqlite("Data Source=design-time.db", s => s.MigrationsHistoryTable("games___Migrations"))
            .Options);
}
