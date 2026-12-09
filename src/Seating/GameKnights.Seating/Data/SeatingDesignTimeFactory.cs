using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace GameKnights.Seating.Data;

/// <summary>
/// Lets `dotnet ef migrations add` build the context. Migrations target SQLite, the database every
/// deployment uses; Aspire's SQL Server dev database is created from the model instead.
/// </summary>
public sealed class SeatingDesignTimeFactory : IDesignTimeDbContextFactory<SeatingDbContext>
{
    public SeatingDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<SeatingDbContext>()
            .UseSqlite("Data Source=design-time.db", s => s.MigrationsHistoryTable("seating___Migrations"))
            .Options);
}
