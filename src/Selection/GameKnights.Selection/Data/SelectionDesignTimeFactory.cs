using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace GameKnights.Selection.Data;

/// <summary>
/// Lets `dotnet ef migrations add` build the context. Migrations target SQLite, the database every
/// deployment uses; Aspire's SQL Server dev database is created from the model instead.
/// </summary>
public sealed class SelectionDesignTimeFactory : IDesignTimeDbContextFactory<SelectionDbContext>
{
    public SelectionDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<SelectionDbContext>()
            .UseSqlite("Data Source=design-time.db", s => s.MigrationsHistoryTable("selection___Migrations"))
            .Options);
}
