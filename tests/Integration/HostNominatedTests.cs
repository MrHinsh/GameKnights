using GameKnights.GameNights.Contracts;
using GameKnights.GameNights.Data;
using GameKnights.Membership.Contracts;
using GameKnights.People.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.Selection.Data;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Application;
using GameKnights.SharedKernel.Events;
using GameKnights.Workers.Dispatch;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.Tests.Integration;

/// <summary>
/// #120: a host who nominates is signed up by GameNights from Selection's HostNominated, raised in the same save as
/// GamesOffered, with GameNights' inbox holding the record (SC-001); redelivery signs them up once (AS-5). A
/// GamesOffered left pending by the old code gets its HostNominated from Selection's upgrade step, once (FR-006).
/// </summary>
public sealed class HostNominatedTests : IAsyncLifetime
{
    private const string Offered = "GameKnights.Selection.Contracts.GamesOffered,";
    private const string HostNominated = "GameKnights.Selection.Contracts.HostNominated,";
    private const string Handler = "GameKnights.GameNights.Application.SignUpNominatedHost";
    private const string UpgradeStep = "GameKnights.Selection.Data.RaisePendingHostNominated";

    private readonly string _file = Path.Combine(Path.GetTempPath(), $"host-nominated-{Guid.NewGuid():N}.db");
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

    /// <summary>A name-only member not on the list nominates a game, by an organiser, in an open host call.</summary>
    private Task<(GameNightId Night, PersonId Host)> NominateAsync() => UseAsync(async sp =>
    {
        var host = (await sp.GetRequiredService<IAddNameOnlyMember>().AddAsync($"Host {Guid.NewGuid():N}"[..14], null, Channel.OpenLink, Ct)).Value!;
        var organiser = (await sp.GetRequiredService<IMembershipQueries>().GetOrganisersAsync(Ct))[0];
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
                .NominateForAsync(new NominateRequest(night.Id, game, false, null, null), host.Id, organiser, Channel.SignedIn, Ct);
            Assert.True(nominated.IsSuccess, nominated.Refusal?.Message);
            return (night.Id, host.Id);
        }

        throw new InvalidOperationException("No open night's host call could be opened.");
    });

    private Task<List<string>> PendingTypesAsync(PersonId host) => UseAsync(async sp =>
        (await sp.GetRequiredService<SelectionDbContext>().Outbox
            .Where(m => m.DispatchedAt == null && m.Payload.Contains(host.Value.ToString()))
            .Select(m => m.Type).ToListAsync(Ct)).ToList());

    private Task<List<RegistrationDto>> RegistrationsAsync(GameNightId night, PersonId host) => UseAsync(async sp =>
        (await sp.GetRequiredService<IGameNightQueries>().GetRegistrationsAsync(night, Ct)).Where(r => r.PersonId == host).ToList());

    [Fact]
    public async Task A_nominating_host_is_signed_up_once_by_GameNights_with_its_own_inbox_record()
    {
        var (night, host) = await NominateAsync();

        var pending = await PendingTypesAsync(host);
        Assert.Single(pending, t => t.StartsWith(Offered, StringComparison.Ordinal));
        Assert.Single(pending, t => t.StartsWith(HostNominated, StringComparison.Ordinal));

        await DispatchAsync();

        var registered = Assert.Single(await RegistrationsAsync(night, host));
        Assert.Equal(Channel.OpenLink, registered.Channel);
        Assert.True(await UseAsync(sp => sp.GetRequiredService<GameNightsDbContext>().Inbox.AnyAsync(r => r.Handler == Handler, Ct)));
        Assert.False(await UseAsync(sp => sp.GetRequiredService<SelectionDbContext>().Inbox.AnyAsync(r => r.Handler.Contains("SignUpNominat"), Ct)));

        // Delivered again (a crash before it was marked sent): GameNights' inbox skips it.
        await UseAsync(sp => sp.GetRequiredService<SelectionDbContext>().Outbox
            .Where(m => EF.Functions.Like(m.Type, HostNominated + "%") && m.Payload.Contains(host.Value.ToString()))
            .ExecuteUpdateAsync(s => s.SetProperty(m => m.DispatchedAt, (DateTimeOffset?)null), Ct));
        await DispatchAsync();

        Assert.Single(await RegistrationsAsync(night, host));
    }

    [Fact]
    public async Task A_GamesOffered_pending_from_the_old_code_gets_one_HostNominated_and_signs_its_host_up()
    {
        var (night, host) = await NominateAsync();
        // As the old code saved it: GamesOffered with no HostNominated.
        await UseAsync(sp => sp.GetRequiredService<SelectionDbContext>().Outbox
            .Where(m => EF.Functions.Like(m.Type, HostNominated + "%") && m.Payload.Contains(host.Value.ToString()))
            .ExecuteDeleteAsync(Ct));
        Assert.DoesNotContain(await PendingTypesAsync(host), t => t.StartsWith(HostNominated, StringComparison.Ordinal));

        for (var run = 0; run < 2; run++)
        {
            using var scope = _factory.Services.CreateScope();
            await scope.ServiceProvider.GetServices<IUpgradeStep>().Single(s => s.GetType().FullName == UpgradeStep).RunAsync(Ct);
        }

        Assert.Single(await PendingTypesAsync(host), t => t.StartsWith(HostNominated, StringComparison.Ordinal));
        await DispatchAsync();
        Assert.Single(await RegistrationsAsync(night, host));
    }

    /// <summary>
    /// #113, FR-008: an organiser's sign-up is never held to the limit, so the upgrade keeps an organiser's offer as an
    /// organiser's (for a member, or their own), and nobody else's.
    /// </summary>
    [Theory]
    [InlineData("for a member", true)]
    [InlineData("an organiser's own", true)]
    [InlineData("a member's own", false)]
    public async Task The_upgrade_keeps_an_organisers_offer_as_an_organisers(string offer, bool byOrganiser)
    {
        var (night, member) = await NominateAsync();
        var organiser = await UseAsync(async sp => (await sp.GetRequiredService<IMembershipQueries>().GetOrganisersAsync(Ct))[0]);
        var host = offer == "an organiser's own" ? organiser : member;
        // As the old code saved it, whether or not the audit trail has had its own event already.
        await UseAsync(async sp =>
        {
            var db = sp.GetRequiredService<SelectionDbContext>();
            await db.Outbox.ExecuteDeleteAsync(Ct);
            var game = (await sp.GetRequiredService<ISelectionQueries>().GetOfferedGamesAsync(night, Ct))[0].GameId;
            var outbox = (IOutbox)db;
            outbox.Add(new GamesOffered(night, game, host));
            outbox.Add(offer switch
            {
                "for a member" => new NominatedForMember(night, game, host, organiser),
                "an organiser's own" => new Nominated(night, game, host, organiser, Channel.SignedIn),
                _ => new Nominated(night, game, host, null, Channel.OpenLink),
            });
            await db.SaveChangesAsync(Ct);
            // Saved by an earlier release, so under its own assembly version.
            foreach (var row in await db.Outbox.ToListAsync(Ct))
            {
                db.Entry(row).Property(m => m.Type).CurrentValue = System.Text.RegularExpressions.Regex.Replace(row.Type, "Version=[0-9.]+", "Version=0.0.1.0");
                db.Entry(row).Property(m => m.DispatchedAt).CurrentValue = row.Type.StartsWith(Offered, StringComparison.Ordinal) ? null : DateTimeOffset.UtcNow;
            }

            return await db.SaveChangesAsync(Ct);
        });

        await UseAsync(async sp =>
        {
            await sp.GetServices<IUpgradeStep>().Single(s => s.GetType().FullName == UpgradeStep).RunAsync(Ct);
            return true;
        });

        var payload = await UseAsync(sp => sp.GetRequiredService<SelectionDbContext>().Outbox.Where(m => EF.Functions.Like(m.Type, HostNominated + "%")).Select(m => m.Payload).SingleAsync(Ct));
        var raised = System.Text.Json.JsonSerializer.Deserialize<HostNominated>(payload, GameKnights.SharedKernel.Data.OutboxDbContextBase.JsonOptions)!;
        Assert.Equal((night, host, byOrganiser), (raised.GameNightId, raised.Host, raised.ByOrganiser));
    }
}