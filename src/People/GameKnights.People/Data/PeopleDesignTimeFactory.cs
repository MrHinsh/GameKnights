using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace GameKnights.People.Data;

/// <summary>
/// Lets `dotnet ef migrations add` build the context. Migrations target SQLite, the database every
/// deployment uses; Aspire's SQL Server dev database is created from the model instead.
/// </summary>
public sealed class PeopleDesignTimeFactory : IDesignTimeDbContextFactory<PeopleDbContext>
{
    public PeopleDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<PeopleDbContext>()
            .UseSqlite("Data Source=design-time.db", s => s.MigrationsHistoryTable("people___Migrations"))
            .Options);
}
