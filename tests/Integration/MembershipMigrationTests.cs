using GameKnights.Host.Persistence;
using GameKnights.Membership.Data;
using GameKnights.Membership.Domain;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace GameKnights.Tests.Integration;

/// <summary>
/// A SQLite database made from the model, with no migration history, keeps its data when the app
/// starts: it is marked as holding the initial migration, and the theme and club link defaults apply.
/// </summary>
public sealed class MembershipMigrationTests : IDisposable
{
    private readonly string _file = Path.Combine(Path.GetTempPath(), $"membership-{Guid.NewGuid():N}.db");

    private MembershipDbContext NewContext() => new(new DbContextOptionsBuilder<MembershipDbContext>()
        .UseSqlite($"Data Source={_file}", s => s.MigrationsHistoryTable(MembershipDbContext.MigrationsTable))
        .Options);

    [Fact]
    public async Task A_database_from_before_migrations_keeps_its_club()
    {
        var ct = TestContext.Current.CancellationToken;
        await using (var old = NewContext())
        {
            // The tables as the app made them before migrations: the baseline, with no history.
            await old.GetService<IMigrator>().MigrateAsync("Initial", ct);
            await old.Database.ExecuteSqlRawAsync($"DROP TABLE \"{MembershipDbContext.MigrationsTable}\"", ct);
            await old.Database.ExecuteSqlRawAsync(
                "INSERT INTO membership_ClubSettings (Id, Name, Venue, StartTime, ClosingTime, MeetingDay, TimeZone, AverageTableSize, Tables, " +
                "TeachAllowanceMinutes, ScoringMethod, BordaFirst, BordaSecond, BordaThird, BordaOk, MaxNominationsPerHost, MaxRanks, SetUpComplete) " +
                "VALUES (1, 'Test club', 'The hall', '19:00:00', '23:00:00', 'Monday', 'Europe/London', 4, 10, 15, 'Borda', 3, 2, 1, 0.5, 3, 3, 1)", ct);
        }

        await using (var db = NewContext())
        {
            await Database.PrepareAsync(db, ct);
        }

        await using var after = NewContext();
        var settings = await after.Settings.SingleAsync(ct);
        Assert.Equal("Test club", settings.Name);
        Assert.True(settings.SetUpComplete);
        Assert.Equal(ClubTheme.Neutral, settings.Theme);
        // The club's one link exists at once: version 1, the invite link already shared.
        Assert.Equal(1, settings.ClubLinkVersion);
        Assert.Empty(await after.Database.GetPendingMigrationsAsync(ct));

        settings.Theme = ClubTheme.Ssbg;
        await after.SaveChangesAsync(ct);
        await using var reread = NewContext();
        Assert.Equal(ClubTheme.Ssbg, (await reread.Settings.SingleAsync(ct)).Theme);
    }

    [Fact]
    public async Task A_new_database_is_migrated_to_the_latest()
    {
        var ct = TestContext.Current.CancellationToken;
        await using (var db = NewContext())
        {
            await Database.PrepareAsync(db, ct);
        }

        await using var after = NewContext();
        Assert.Empty(await after.Database.GetPendingMigrationsAsync(ct));
        Assert.Equal(after.Database.GetMigrations(), await after.Database.GetAppliedMigrationsAsync(ct));
    }

    [Fact]
    public async Task A_club_set_up_before_the_system_admin_role_gives_it_to_the_person_who_ran_first_run()
    {
        var ct = TestContext.Current.CancellationToken;
        var first = Guid.NewGuid();
        var later = Guid.NewGuid();
        await using (var old = NewContext())
        {
            await old.GetService<IMigrator>().MigrateAsync("NoSuspendedStatus", ct);
            var (a, b, c) = (first.ToString().ToUpperInvariant(), later.ToString().ToUpperInvariant(), Guid.NewGuid().ToString().ToUpperInvariant());
            await old.Database.ExecuteSqlAsync(
                $"INSERT INTO membership_Membership (PersonId, JoinedAt, Role) VALUES ({a}, '2026-12-09 10:00:00+00:00', 'Organiser'), ({b}, '2026-12-09 12:00:00+00:00', 'Organiser'), ({c}, '2026-12-09 09:00:00+00:00', 'Member')", ct);
        }

        await using (var db = NewContext())
        {
            await Database.PrepareAsync(db, ct);
        }

        await using var after = NewContext();
        var admins = await after.Memberships.Where(m => m.IsSystemAdmin).ToListAsync(ct);
        Assert.Equal(first, Assert.Single(admins).PersonId.Value);
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        File.Delete(_file);
    }
}
