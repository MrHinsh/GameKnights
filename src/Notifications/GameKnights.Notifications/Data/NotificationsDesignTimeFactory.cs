using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace GameKnights.Notifications.Data;

/// <summary>
/// Lets `dotnet ef migrations add` build the context. Migrations target SQLite, the database every
/// deployment uses; Aspire's SQL Server dev database is created from the model instead.
/// </summary>
public sealed class NotificationsDesignTimeFactory : IDesignTimeDbContextFactory<NotificationsDbContext>
{
    public NotificationsDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<NotificationsDbContext>()
            .UseSqlite("Data Source=design-time.db", s => s.MigrationsHistoryTable("notifications___Migrations"))
            .Options);
}
