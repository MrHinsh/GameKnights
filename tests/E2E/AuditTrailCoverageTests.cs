using GameKnights.GameNights.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.People.Contracts;
using GameKnights.Seating.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;
using GameKnights.Workers.Dispatch;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.Tests.E2E;

/// <summary>The sample club on its own database, so these changes don't touch the shared app's night.</summary>
public sealed class AuditApp : IAsyncLifetime
{
    private readonly string _db = Path.Combine(Path.GetTempPath(), $"bgc-e2e-audit-{Guid.NewGuid():N}.db");
    private WebApplicationFactory<Program> _factory = null!;

    public IServiceProvider Services => _factory.Services;
    public string BaseUrl { get; private set; } = "";

    public ValueTask InitializeAsync()
    {
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b
            .UseEnvironment("Development")
            .UseSetting("urls", "http://127.0.0.1:0")
            .UseSetting("Database:Sqlite", $"Data Source={_db}"));
        _factory.UseKestrel(0);
        _factory.StartServer();
        BaseUrl = _factory.ClientOptions.BaseAddress.ToString().TrimEnd('/');
        return ValueTask.CompletedTask;
    }

    public async ValueTask DisposeAsync()
    {
        await _factory.DisposeAsync();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        File.Delete(_db);
    }
}

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class AuditAppCollection : ICollectionFixture<AuditApp>
{
    public const string Name = "audit-app";
}

/// <summary>
/// SC-006: every club link change, proxy action and organiser override reaches the audit trail, with who did
/// it and how. Each change goes through the app's own use cases and its outbox, then is read back from
/// Membership's audit trail.
/// </summary>
// Its own app: it votes, and PrivacyTests publishes tables, which closes voting (FR-010).
public class AuditTrailCoverageTests(AuditApp app) : IClassFixture<AuditApp>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Club_link_votes_proxy_changes_and_seat_overrides_all_reach_the_audit_trail()
    {
        using var scope = app.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var night = (await sp.GetRequiredService<IGameNightQueries>().GetCurrentAsync(Ct))!.Id;
        var people = sp.GetRequiredService<IPeopleQueries>();
        var alex = (await people.GetAccountsAsync(Ct)).Single(p => p.DisplayName == "Alex Organiser").Id;
        var nameOnly = await people.GetNameOnlyMembersAsync(Ct);
        var gus = nameOnly.Single(p => p.DisplayName == "Jo").Id;
        var indy = nameOnly.Single(p => p.DisplayName == "Indy").Id;
        var offered = (await sp.GetRequiredService<ISelectionQueries>().GetOfferedGamesAsync(night, Ct)).Select(o => o.GameId).ToList();

        // Through the club link: Jo registers and votes as himself, with no account.
        var registered = await sp.GetRequiredService<IRegister>().RegisterAsync(night, gus, null, Channel.OpenLink, Ct);
        Assert.True(registered.IsSuccess, registered.Refusal?.Message);
        var voted = await sp.GetRequiredService<IRankOfferedGames>().CastAsync(night, gus, [offered[0]], [], [], null, Channel.OpenLink, Ct);
        Assert.True(voted.IsSuccess, voted.Refusal?.Message);

        // By proxy: the organiser registers Indy and enters Indy's picks for them.
        var proxyRegistered = await sp.GetRequiredService<IRegister>().RegisterAsync(night, indy, alex, Channel.Proxy, Ct);
        Assert.True(proxyRegistered.IsSuccess, proxyRegistered.Refusal?.Message);
        var proxyVoted = await sp.GetRequiredService<IRankOfferedGames>().CastAsync(night, indy, [offered[1]], [], [], alex, Channel.Proxy, Ct);
        Assert.True(proxyVoted.IsSuccess, proxyVoted.Refusal?.Message);

        // An organiser override: tables are built, then the organiser seats Jo by hand.
        var arrange = sp.GetRequiredService<IArrangeSeating>();
        var built = await arrange.BuildAsync(night, "Borda", null, alex, Ct);
        Assert.True(built.IsSuccess, built.Refusal?.Message);
        var table = built.Value!.Draft.First(t => !t.Seats.Contains(gus)).TableNo;
        var seated = await arrange.SeatAsync(night, gus, table, alex, Ct);
        Assert.True(seated.IsSuccess, seated.Refusal?.Message);

        await sp.GetRequiredService<OutboxDispatcher>().DispatchPendingAsync(Ct);
        await sp.GetRequiredService<OutboxDispatcher>().DispatchPendingAsync(Ct);
        var trail = (await sp.GetRequiredService<IMembershipQueries>().FindAuditAsync(
            new AuditFilter(night.ToString(), null, null, null, null, 0, 500), Ct)).Entries;

        bool Has(string action, PersonId subjectPerson, Channel channel, PersonId? actor) =>
            trail.Any(e => e.Action == action && e.Subject.Contains(subjectPerson.ToString(), StringComparison.Ordinal) && e.Channel == channel && e.Actor == actor);

        Assert.True(Has(nameof(VotesChanged), gus, Channel.OpenLink, null), "Jo's club link vote is not in the audit trail.");
        Assert.True(Has(nameof(VotesChanged), indy, Channel.Proxy, alex), "The organiser's proxy vote for Indy is not in the audit trail.");
        Assert.Contains(trail, e => e.Channel == Channel.OpenLink && e.Action != nameof(VotesChanged) && e.Subject.Contains(gus.ToString(), StringComparison.Ordinal));
        Assert.Contains(trail, e => e.Channel == Channel.Proxy && e.Actor == alex && e.Action != nameof(VotesChanged) && e.Subject.Contains(indy.ToString(), StringComparison.Ordinal));
        Assert.True(Has(nameof(SeatChanged), gus, Channel.SignedIn, alex), "The organiser's seat override is not in the audit trail.");
    }
}
