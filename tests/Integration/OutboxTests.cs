using GameKnights.Workers.Dispatch;
using GameKnights.Membership.Contracts;
using GameKnights.People.Data;
using GameKnights.People.Contracts;
using GameKnights.SharedKernel.Events;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.Tests.Integration;

/// <summary>
/// The app in process over its own new SQLite file, the one database every deployment uses, so tests run what is
/// deployed and need no containers. The app creates the file and applies every module's migrations on start.
/// </summary>
public sealed class SqliteApp : IAsyncLifetime
{
    private readonly string _file = Path.Combine(Path.GetTempPath(), $"bgc-integration-{Guid.NewGuid():N}.db");

    public WebApplicationFactory<Program> Factory { get; private set; } = null!;

    public ValueTask InitializeAsync()
    {
        Factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b
            .UseEnvironment("Testing")
            .UseSetting("Database:Sqlite", $"Data Source={_file}")
            .UseSetting("Workers:Enabled", "false")
            .UseSetting("Seed:SampleClub", "false"));
        _ = Factory.Server; // start the app, which creates the database
        return ValueTask.CompletedTask;
    }

    public async ValueTask DisposeAsync()
    {
        await Factory.DisposeAsync();
        SqliteConnection.ClearAllPools();
        foreach (var file in new[] { _file, _file + "-wal", _file + "-shm" })
        {
            try { File.Delete(file); } catch (IOException) { }
        }
    }
}
public class OutboxTests(SqliteApp app) : IClassFixture<SqliteApp>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task An_event_is_delivered_once_even_when_dispatched_again()
    {
        var name = $"Outbox {Guid.NewGuid():N}"[..20];
        using (var scope = app.Factory.Services.CreateScope())
        {
            var added = await scope.ServiceProvider.GetRequiredService<IAddNameOnlyMember>()
                .AddAsync(name, null, Channel.OpenLink, Ct);
            Assert.True(added.IsSuccess);
        }

        var dispatcher = app.Factory.Services.GetRequiredService<OutboxDispatcher>();
        await dispatcher.DispatchPendingAsync(Ct);
        Assert.Equal(1, await AuditEntriesFor(name));

        // Simulate a crash after the handler ran but before the message was marked sent.
        using (var scope = app.Factory.Services.CreateScope())
        {
            var people = scope.ServiceProvider.GetRequiredService<PeopleDbContext>();
            var resent = await people.Outbox.Where(m => m.Payload.Contains(name)).ExecuteUpdateAsync(s => s.SetProperty(m => m.DispatchedAt, (DateTimeOffset?)null), Ct);
            Assert.Equal(1, resent);
        }

        await dispatcher.DispatchPendingAsync(Ct);

        Assert.Equal(1, await AuditEntriesFor(name));
        using var check = app.Factory.Services.CreateScope();
        Assert.False(await check.ServiceProvider.GetRequiredService<PeopleDbContext>().Outbox.AnyAsync(m => m.DispatchedAt == null, Ct));
    }

    private async Task<int> AuditEntriesFor(string name)
    {
        using var scope = app.Factory.Services.CreateScope();
        var trail = await scope.ServiceProvider.GetRequiredService<IMembershipQueries>().GetAuditTrailAsync(1000, Ct);
        return trail.Count(e => e.Action == nameof(NameOnlyMemberAdded) && (e.After ?? "").Contains(name, StringComparison.Ordinal));
    }
}
