using GameKnights.GameNights.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.Notifications.Data;
using GameKnights.People.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.Selection.Data;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;
using GameKnights.Workers.Dispatch;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.Tests.Integration;

/// <summary>
/// #120 FR-008, SC-006: a restored backup that holds pending messages keeps them. A GamesOffered from the older
/// version still signs its host up (FR-006's step runs while it is pending), a pending GameNightOpened still sets up
/// the night's phases, and a handler that messages people is marked handled at the restore, so nobody is told twice.
/// The restore's readying runs on the club's data as it stands, as it does on the restored file.
/// </summary>
public sealed class RestoreKeepsPendingMessagesTests : IAsyncLifetime
{
    private const string HostNominated = "GameKnights.Selection.Contracts.HostNominated,";
    private const string TellCancelled = "GameKnights.Notifications.Application.TellRegisteredNightCancelled";

    private readonly string _file = Path.Combine(Path.GetTempPath(), $"restore-pending-{Guid.NewGuid():N}.db");
    private WebApplicationFactory<Program> _factory = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b
            .UseEnvironment("Development")
            .UseSetting("Database:Sqlite", $"Data Source={_file}")
            .UseSetting("Backups:Folder", _file + ".backups")
            .UseSetting("Workers:Enabled", "false")
            .UseSetting("Logging:LogLevel:Default", "Warning"));
        await DispatchAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await _factory.DisposeAsync();
        SqliteConnection.ClearAllPools();
        foreach (var f in new[] { _file, _file + "-wal", _file + "-shm" })
        {
            try { File.Delete(f); } catch (IOException) { }
        }

        try { if (Directory.Exists(_file + ".backups")) Directory.Delete(_file + ".backups", true); } catch (IOException) { }
    }

    private Task<int> DispatchAsync() => _factory.Services.GetRequiredService<OutboxDispatcher>().DispatchPendingAsync(Ct);

    private async Task<T> UseAsync<T>(Func<IServiceProvider, Task<T>> use)
    {
        using var scope = _factory.Services.CreateScope();
        return await use(scope.ServiceProvider);
    }

    [Fact]
    public async Task A_restored_backup_keeps_pending_messages_signs_up_the_old_versions_host_and_emails_nobody()
    {
        var day = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(200);
        var (night, host, opened, cancelled, admin) = await UseAsync(async sp =>
        {
            var organiser = (await sp.GetRequiredService<IMembershipQueries>().GetOrganisersAsync(Ct))[0];
            var membership = sp.GetRequiredService<IMembershipQueries>();
            PersonId? systemAdmin = null;
            foreach (var account in await sp.GetRequiredService<IPeopleQueries>().GetAccountsAsync(Ct))
            {
                if (await membership.IsSystemAdminAsync(account.Id, Ct)) { systemAdmin = account.Id; break; }
            }

            var schedule = sp.GetRequiredService<IScheduleGameNight>();
            var kept = (await schedule.ScheduleAsync(new ScheduleGameNight(day, new TimeOnly(19, 0), new TimeOnly(23, 0), "Hall", null, null), organiser, Ct)).Value!;
            var gone = (await schedule.ScheduleAsync(new ScheduleGameNight(day.AddDays(7), new TimeOnly(19, 0), new TimeOnly(23, 0), "Hall", null, null), organiser, Ct)).Value!;
            // Someone with an email address is coming, so the cancellation tells them: a pending Notifications message.
            Assert.True((await sp.GetRequiredService<IRegister>().RegisterAsync(gone.Id, organiser, organiser, Channel.SignedIn, Ct)).IsSuccess);
            Assert.True((await sp.GetRequiredService<IScheduleNights>().CancelAsync(gone.Id, organiser, Ct)).IsSuccess);

            // A nomination saved by the older version: GamesOffered pending, with no HostNominated.
            var member = (await sp.GetRequiredService<IAddNameOnlyMember>().AddAsync($"Old {Guid.NewGuid():N}"[..13], null, Channel.OpenLink, Ct)).Value!;
            var nominated = await NominateOnAnOpenNightAsync(sp, member.Id, organiser);
            await sp.GetRequiredService<SelectionDbContext>().Outbox
                .Where(m => EF.Functions.Like(m.Type, HostNominated + "%") && m.Payload.Contains(member.Id.Value.ToString()))
                .ExecuteDeleteAsync(Ct);
            return (nominated, member.Id, kept.Id, gone.Id, systemAdmin!.Value);
        });

        // The backup is taken while those messages are pending, through the app's own backups.
        var backup = (await UseAsync(sp => sp.GetRequiredService<IManageBackups>().TakeAsync(admin, Ct))).Value!;

        // The site then delivers them: the people coming are told, after the backup.
        await DispatchAsync();
        Assert.True(await MessagesForAsync(cancelled) > 0, "The cancellation should tell the person coming.");

        var run = (await UseAsync(sp => sp.GetRequiredService<IManageBackups>().RestoreAsync(backup.Id, "Sample Board Game Club", admin, Ct))).Value!;
        Assert.Equal(RecoveryState.Ready, run.State);
        Assert.Contains("held back from people", run.Readiness, StringComparison.Ordinal);
        Assert.Contains("will still be delivered", run.Readiness, StringComparison.Ordinal);
        Assert.Equal(0, await MessagesForAsync(cancelled));

        await DispatchAsync();

        Assert.Single(await UseAsync(sp => sp.GetRequiredService<IGameNightQueries>().GetRegistrationsAsync(night, Ct)), r => r.PersonId == host);
        Assert.True(await UseAsync(sp => sp.GetRequiredService<SelectionDbContext>().Phases.AnyAsync(p => p.GameNightId == opened, Ct)));
        // Nobody is told of the cancellation again: the restored site queues no message for it.
        Assert.Equal(0, await MessagesForAsync(cancelled));
        Assert.Equal(1, await UseAsync(sp => sp.GetRequiredService<NotificationsDbContext>().Inbox.CountAsync(r => r.Handler == TellCancelled, Ct)));
    }

    private Task<int> MessagesForAsync(GameNightId night) =>
        UseAsync(sp => sp.GetRequiredService<NotificationsDbContext>().Messages.CountAsync(m => m.GameNightId == night, Ct));

    /// <summary>Every Notifications handler tells people, so each is held back on a restore.</summary>
    [Fact]
    public void Every_handler_that_tells_people_is_marked()
    {
        var unmarked = typeof(NotificationsDbContext).Assembly.GetTypes()
            .Where(t => !t.IsAbstract && t.GetInterfaces().Any(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IDomainEventHandler<>)))
            .Where(t => !typeof(IMessagesPeople).IsAssignableFrom(t))
            .Select(t => t.FullName)
            .ToList();
        Assert.Empty(unmarked);
    }

    private static async Task<GameNightId> NominateOnAnOpenNightAsync(IServiceProvider sp, PersonId host, PersonId organiser)
    {
        var phases = sp.GetRequiredService<IControlPhases>();
        foreach (var night in (await sp.GetRequiredService<IGameNightQueries>().GetOpenAsync(Ct)).OrderBy(n => n.Date))
        {
            if (!(await phases.OpenAsync(night.Id, "HostCall", organiser, Ct)).IsSuccess
                && !(await phases.ReopenAsync(night.Id, "HostCall", null, organiser, Ct)).IsSuccess)
            {
                continue;
            }

            var game = (await sp.GetRequiredService<ISelectionQueries>().GetOfferedGamesAsync(night.Id, Ct))[0].GameId;
            var nominated = await sp.GetRequiredService<INominate>()
                .NominateForAsync(new NominateRequest(night.Id, game, false, null, null), host, organiser, Channel.SignedIn, Ct);
            Assert.True(nominated.IsSuccess, nominated.Refusal?.Message);
            return night.Id;
        }

        throw new InvalidOperationException("No open night's host call could be opened.");
    }
}
