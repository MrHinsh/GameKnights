extern alias apphost;

using GameKnights.Workers.Dispatch;
using GameKnights.Membership.Contracts;
using GameKnights.People.Data;
using GameKnights.People.Contracts;
using GameKnights.SharedKernel.Events;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Testing;

namespace GameKnights.Tests.Integration;

/// <summary>
/// The AppHost's own SQL resource (Azure SQL, run as a container on WSL Containers), with the app
/// in process so tests can reach its services. Only the database starts; the app and mail don't.
/// </summary>
public sealed class SqlServerApp : IAsyncLifetime
{
    private DistributedApplication _aspire = null!;

    public WebApplicationFactory<Program> Factory { get; private set; } = null!;

    public async ValueTask InitializeAsync()
    {
        // WSL Containers on Windows; elsewhere (CI's Linux runners) Aspire's default, Docker.
        if (OperatingSystem.IsWindows())
        {
            Environment.SetEnvironmentVariable("ASPIRE_CONTAINER_RUNTIME", "wslc");
        }
        var ct = TestContext.Current.CancellationToken;
        var builder = await DistributedApplicationTestingBuilder.CreateAsync<apphost::Projects.GameKnights_AppHost>(ct);
        foreach (var resource in builder.Resources.Where(r => r.Name is "app" or "mail").ToList())
        {
            builder.Resources.Remove(resource);
        }

        // The AppHost keeps its SQL container for local runs (Persistent), and Aspire names a persistent
        // container after the AppHost's folder, so every clean export left one more SQL Server running.
        // Tests use a container that lives only as long as the run.
        foreach (var resource in builder.Resources.Where(r => r.Annotations.OfType<ContainerLifetimeAnnotation>().Any()))
        {
            foreach (var lifetime in resource.Annotations.OfType<ContainerLifetimeAnnotation>().ToList())
            {
                resource.Annotations.Remove(lifetime);
            }
            resource.Annotations.Add(new ContainerLifetimeAnnotation { Lifetime = ContainerLifetime.Session });
        }

        _aspire = await builder.BuildAsync(ct);
        await _aspire.StartAsync(ct);
        await _aspire.ResourceNotifications.WaitForResourceHealthyAsync("club", ct);
        // The SQL container is persistent and shared with local runs, so an earlier schema may still be
        // there: each run gets its own new database, which the app creates from the current model.
        var connection = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(await _aspire.GetConnectionStringAsync("club", ct))
        {
            InitialCatalog = $"club_test_{Guid.NewGuid():N}",
        }.ConnectionString;
        Factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b
            .UseEnvironment("Testing")
            .UseSetting("ConnectionStrings:club", connection)
            .UseSetting("Workers:Enabled", "false")
            .UseSetting("Seed:SampleClub", "false"));
        _ = Factory.Server; // start the app, which creates the database
    }

    public async ValueTask DisposeAsync()
    {
        await Factory.DisposeAsync();
        await _aspire.DisposeAsync();
    }
}

public class OutboxTests(SqlServerApp app) : IClassFixture<SqlServerApp>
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
