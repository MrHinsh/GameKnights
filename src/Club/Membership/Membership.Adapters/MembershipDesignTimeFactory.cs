using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace BoardGameClub.Membership.Adapters;

/// <summary>
/// Lets `dotnet ef migrations add` build the context. Migrations target SQLite, the database every
/// deployment uses; Aspire's SQL Server dev database is created from the model instead.
/// </summary>
public sealed class MembershipDesignTimeFactory : IDesignTimeDbContextFactory<MembershipDbContext>
{
    public MembershipDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<MembershipDbContext>()
            .UseSqlite("Data Source=design-time.db", s => s.MigrationsHistoryTable(MembershipDbContext.MigrationsTable))
            .Options);
}
