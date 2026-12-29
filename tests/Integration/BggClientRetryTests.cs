using System.Net;
using GameKnights.Library.Contracts;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.Tests.Integration;

/// <summary>The host's own BGG client: a failed call is not made again behind BGG's gate, as every other client's would be.</summary>
public sealed class BggClientRetryTests : IAsyncLifetime
{
    private sealed class Down : HttpMessageHandler
    {
        public int Requests { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        }
    }

    private readonly string _db = Path.Combine(Path.GetTempPath(), $"bgc-bgg-{Guid.NewGuid():N}.db");
    private readonly Down _bgg = new();
    private WebApplicationFactory<Program> _app = null!;

    public async ValueTask InitializeAsync()
    {
        // Seeded with the recorded games, then started again on the same club with BGG's own client.
        await using (var seeding = Start(recorded: true))
        {
            _ = seeding.Services;
        }

        _app = Start(recorded: false);
    }

    private WebApplicationFactory<Program> Start(bool recorded) => new WebApplicationFactory<Program>().WithWebHostBuilder(b => b
        .UseEnvironment("Development")
        .UseSetting("Database:Sqlite", $"Data Source={_db}")
        .UseSetting("Backups:Folder", _db + ".backups")
        .UseSetting("Workers:Enabled", "false")
        .UseSetting("Logging:LogLevel:Default", "Error")
        .UseSetting("Bgg:UseRecordedStub", recorded ? "true" : "false")
        .UseSetting("Bgg:MinimumInterval", "00:00:00")
        .ConfigureTestServices(s =>
        {
            if (!recorded)
            {
                s.AddHttpClient(nameof(IGameReference)).ConfigurePrimaryHttpMessageHandler(() => _bgg);
            }
        }));

    [Fact]
    public async Task A_failed_BGG_call_is_made_once()
    {
        using var scope = _app.Services.CreateScope();

        await Assert.ThrowsAsync<BggUnavailableException>(() => scope.ServiceProvider.GetRequiredService<IGameReference>().GetAsync(1, TestContext.Current.CancellationToken));

        Assert.Equal(1, _bgg.Requests);
    }

    public async ValueTask DisposeAsync()
    {
        await _app.DisposeAsync();
        _bgg.Dispose();
        SqliteConnection.ClearAllPools();
        foreach (var f in new[] { _db, _db + "-wal", _db + "-shm" })
        {
            try { File.Delete(f); } catch (IOException) { }
        }

        try { if (Directory.Exists(_db + ".backups")) Directory.Delete(_db + ".backups", true); } catch (IOException) { }
    }
}
