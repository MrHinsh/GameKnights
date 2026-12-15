using System.Net;
using GameKnights.Host.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace GameKnights.Tests.Integration;

/// <summary>
/// On App Service the app answers at once and readies the database just after: meanwhile the API and MCP say
/// 503 with Retry-After, screens get a "starting up" page, /health is unhealthy and workers wait; then it serves normally.
/// </summary>
public sealed class StartingUpTests : IDisposable
{
    private readonly string _file = Path.Combine(Path.GetTempPath(), $"starting-{Guid.NewGuid():N}.db");

    [Fact]
    public async Task The_app_answers_while_preparing_and_serves_normally_after()
    {
        var ct = TestContext.Current.CancellationToken;

        // Something else holds the database while the app starts, so preparing it has to wait.
        await using var holder = new SqliteConnection($"Data Source={_file}");
        await holder.OpenAsync(ct);
        await using var held = holder.BeginTransaction(deferred: false);
        await using (var lockIt = holder.CreateCommand())
        {
            lockIt.CommandText = "CREATE TABLE hold (x INTEGER)";
            await lockIt.ExecuteNonQueryAsync(ct);
        }

        await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b
            .UseEnvironment("Testing")
            .UseSetting("Startup:PrepareInBackground", "true")
            .UseSetting("Database:Sqlite", $"Data Source={_file}")
            .UseSetting("Workers:Enabled", "false")
            .UseSetting("Seed:SampleClub", "false"));
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var api = await client.GetAsync(new Uri("/api/club/look", UriKind.Relative), ct);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, api.StatusCode);
        Assert.Equal(TimeSpan.FromSeconds(StartingUp.RetryAfterSeconds), api.Headers.RetryAfter?.Delta);
        Assert.Equal("application/problem+json", api.Content.Headers.ContentType?.MediaType);

        var mcp = await client.PostAsync(new Uri("/mcp", UriKind.Relative), new StringContent("{}"), ct);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, mcp.StatusCode);
        Assert.NotNull(mcp.Headers.RetryAfter);

        var screen = await client.GetAsync(new Uri("/", UriKind.Relative), ct);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, screen.StatusCode);
        Assert.Equal("text/html", screen.Content.Headers.ContentType?.MediaType);
        var page = await screen.Content.ReadAsStringAsync(ct);
        Assert.Contains("Starting up", page, StringComparison.Ordinal);
        Assert.Contains("/_content/Web/app.css", page, StringComparison.Ordinal);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.GetAsync(new Uri("/health", UriKind.Relative), ct)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(new Uri("/alive", UriKind.Relative), ct)).StatusCode);
        Assert.False(factory.Services.GetRequiredService<DatabasePreparation>().IsReady);

        // Let go: preparation finishes and the app serves as usual.
        await held.CommitAsync(ct);
        await factory.Services.GetRequiredService<DatabasePreparation>().Ready.WaitAsync(TimeSpan.FromSeconds(60), ct);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(new Uri("/health", UriKind.Relative), ct)).StatusCode);
        var after = await client.GetAsync(new Uri("/api/club/look", UriKind.Relative), ct);
        Assert.NotEqual(HttpStatusCode.ServiceUnavailable, after.StatusCode);
    }

    [Fact]
    public async Task A_worker_starts_only_once_the_database_is_ready()
    {
        var ct = TestContext.Current.CancellationToken;
        var preparation = new DatabasePreparation();
        var worker = new CountingWorker();
        using var waiting = new AfterPreparation(preparation, worker);

        await waiting.StartAsync(ct);
        await Task.Delay(100, ct);
        Assert.Equal(0, worker.Starts);

        await preparation.RunAsync(_ => Task.CompletedTask, ct);
        await worker.Started.Task.WaitAsync(TimeSpan.FromSeconds(10), ct);
        Assert.Equal(1, worker.Starts);
        await waiting.StopAsync(ct);
        Assert.True(worker.Stopped);
    }

    [Fact]
    public async Task A_worker_never_starts_if_the_app_stops_first()
    {
        var ct = TestContext.Current.CancellationToken;
        var worker = new CountingWorker();
        using var waiting = new AfterPreparation(new DatabasePreparation(), worker);

        await waiting.StartAsync(ct);
        await waiting.StopAsync(ct);

        Assert.Equal(0, worker.Starts);
        Assert.False(worker.Stopped);
    }

    [Fact]
    public async Task A_stop_after_the_host_disposed_the_waiting_worker_does_not_throw()
    {
        var ct = TestContext.Current.CancellationToken;
        var worker = new CountingWorker();
        var waiting = new AfterPreparation(new DatabasePreparation(), worker);

        await waiting.StartAsync(ct);
        waiting.Dispose();
        await waiting.StopAsync(ct);

        Assert.Equal(0, worker.Starts);
        Assert.False(worker.Stopped);
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        foreach (var f in new[] { _file, _file + "-journal", _file + "-wal", _file + "-shm" })
        {
            if (File.Exists(f))
            {
                File.Delete(f);
            }
        }
    }

    private sealed class CountingWorker : IHostedService
    {
        public int Starts { get; private set; }
        public bool Stopped { get; private set; }
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task StartAsync(CancellationToken cancellationToken)
        {
            Starts++;
            Started.TrySetResult();
            return Task.CompletedTask;
        }

        public Task StopAsync(CancellationToken cancellationToken)
        {
            Stopped = true;
            return Task.CompletedTask;
        }
    }
}
