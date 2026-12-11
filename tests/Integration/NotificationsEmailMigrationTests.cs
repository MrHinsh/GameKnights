using GameKnights.Host.Persistence;
using GameKnights.People.Application;
using GameKnights.People.Contracts;
using GameKnights.People.Data;
using GameKnights.People.Domain;
using GameKnights.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace GameKnights.Tests.Integration;

/// <summary>
/// FR-027b (T251): people who were in the club before the notifications email keep getting emails where
/// they did, through a migration that keeps all their data; a new account's notifications email starts as
/// the verified email from first sign-in.
/// </summary>
public sealed class NotificationsEmailMigrationTests : IDisposable
{
    private readonly string _file = Path.Combine(Path.GetTempPath(), $"notifications-email-{Guid.NewGuid():N}.db");

    private PeopleDbContext People() => new(new DbContextOptionsBuilder<PeopleDbContext>()
        .UseSqlite($"Data Source={_file}", s => s.MigrationsHistoryTable("people___Migrations"))
        .Options);

    [Fact]
    public async Task Existing_people_get_their_email_as_their_notifications_email_and_keep_everything_else()
    {
        var ct = TestContext.Current.CancellationToken;
        Guid account = Guid.NewGuid(), nameOnly = Guid.NewGuid();
        await using (var old = People())
        {
            await old.GetService<IMigrator>().MigrateAsync("ClaimName", ct);
            await old.Database.ExecuteSqlRawAsync(
                "INSERT INTO people_Person (Id, DisplayName, NormalizedName, Kind, Email, CreatedAt, BggUsername, ClaimNoticeDismissed) " +
                "VALUES ({0}, 'Sam', 'sam', 'Account', 'sam@example.com', '2026-01-01 00:00:00+00:00', 'sambgg', 0)",
                [account.ToString().ToUpperInvariant()], ct);
            await old.Database.ExecuteSqlRawAsync(
                "INSERT INTO people_Person (Id, DisplayName, NormalizedName, Kind, CreatedAt, ClaimNoticeDismissed) " +
                "VALUES ({0}, 'Alex', 'alex', 'NameOnly', '2026-01-01 00:00:00+00:00', 0)",
                [nameOnly.ToString().ToUpperInvariant()], ct);
        }

        await using (var db = People())
        {
            await Database.PrepareAsync(db, ct);
        }

        await using var after = People();
        var sam = await after.People.AsNoTracking().SingleAsync(p => p.Id == new PersonId(account), ct);
        Assert.Equal("sam@example.com", sam.NotificationsEmail);
        Assert.True(sam.NotificationsEmailConfirmed);
        Assert.Equal("sam@example.com", sam.Email);
        Assert.Equal("Sam", sam.DisplayName);
        Assert.Equal("sambgg", sam.BggUsername);
        var alex = await after.People.AsNoTracking().SingleAsync(p => p.Id == new PersonId(nameOnly), ct);
        Assert.Null(alex.NotificationsEmail);
        Assert.False(alex.NotificationsEmailConfirmed);
    }

    [Fact]
    public async Task First_sign_in_with_a_verified_email_sets_the_notifications_email_and_a_later_sign_in_leaves_it()
    {
        var ct = TestContext.Current.CancellationToken;
        await using (var db = People())
        {
            await Database.PrepareAsync(db, ct);
            var signIn = new SignIn(new PeopleRepository(db), TimeProvider.System);
            var first = await signIn.SignInAsync("auth0", "google-oauth2|1", SignInEmail.Verified("kim@example.com"), "Kim", ct);
            Assert.True(first.IsSuccess);

            var mine = new MyAccount(new PeopleRepository(db), TimeProvider.System);
            Assert.True((await mine.SetNotificationsEmailAsync(first.Value!.Id, "kim.games@example.net", ct)).IsSuccess);

            // Kim changes her email at Auth0: she is still found by her identity, and her notifications email stays.
            var again = await signIn.SignInAsync("auth0", "google-oauth2|1", SignInEmail.Verified("kim@new.example.com"), "Kim", ct);
            Assert.Equal(first.Value.Id, again.Value!.Id);
        }

        await using var after = People();
        var kim = await after.People.AsNoTracking().SingleAsync(ct);
        Assert.Equal("kim.games@example.net", kim.NotificationsEmail);
        Assert.False(kim.NotificationsEmailConfirmed);
        Assert.Equal("kim@example.com", kim.Email);
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        File.Delete(_file);
    }
}
