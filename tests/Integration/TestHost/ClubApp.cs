using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using GameKnights.GameNights.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.People.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;
using GameKnights.Workers.Dispatch;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Mvc.Testing.Handlers;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.Tests.Integration;

/// <summary>The sample club (made-up names) in process, on its own SQLite file. A subclass adds services through <see cref="ConfigureServices"/>.</summary>
public class ClubApp : IAsyncLifetime
{
    private readonly string _db = Path.Combine(Path.GetTempPath(), $"bgc-club-{Guid.NewGuid():N}.db");

    public WebApplicationFactory<Program> Factory { get; private set; } = null!;
    public IServiceProvider Services => Factory.Services;
    public string Link { get; private set; } = "";
    public GameNightId Night { get; private set; }
    public IReadOnlyDictionary<string, PersonId> Accounts { get; private set; } = new Dictionary<string, PersonId>();
    public IReadOnlyList<GameId> Offered { get; private set; } = [];

    public async ValueTask InitializeAsync()
    {
        Factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b
            .UseEnvironment("Development")
            .UseSetting("Database:Sqlite", $"Data Source={_db}")
            .UseSetting("Backups:Folder", _db + ".backups")
            .UseSetting("Workers:Enabled", "false")
            .UseSetting("Logging:LogLevel:Default", LogLevel)
            .ConfigureServices(ConfigureServices));
        using var scope = Factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        Night = (await sp.GetRequiredService<IGameNightQueries>().GetCurrentAsync(default))!.Id;
        Accounts = (await sp.GetRequiredService<IPeopleQueries>().GetAccountsAsync(default)).ToDictionary(p => p.DisplayName, p => p.Id);
        Offered = [.. (await sp.GetRequiredService<ISelectionQueries>().GetOfferedGamesAsync(Night, default)).Select(o => o.GameId)];
        Link = await sp.GetRequiredService<IClubLink>().GetTokenAsync(default);
    }

    public HttpClient Client() => Factory.CreateDefaultClient(new Uri("http://localhost"), new CookieContainerHandler());

    /// <summary>A client signed in through the development sign-in.</summary>
    public async Task<HttpClient> SignedInAsync(string displayName)
    {
        var client = Client();
        var signIn = await client.PostAsync(new Uri($"/dev/sign-in/{Accounts[displayName].Value}", UriKind.Relative), null);
        Assert.Equal(HttpStatusCode.Redirect, signIn.StatusCode);
        return client;
    }

    public string NightPath => $"/api/n/{Uri.EscapeDataString(Link)}/nights/{Night.Value}";

    /// <summary>The night with every part given only when asked for, so a privacy check misses none.</summary>
    public string WholeNightPath => $"{NightPath}?includeWaitingList=true&includeTables=true&includeShownMarks=true&includeNightPresentation=true";

    public Task DeliverAsync() => Services.GetRequiredService<OutboxDispatcher>().DispatchPendingAsync(default);

    /// <summary>The host's default log level; Warning keeps test output short.</summary>
    protected virtual string LogLevel => "Warning";

    /// <summary>Extra service registration for a test host; the default adds nothing.</summary>
    protected virtual void ConfigureServices(IServiceCollection services) { }

    public async ValueTask DisposeAsync()
    {
        await Factory.DisposeAsync();
        SqliteConnection.ClearAllPools();
        foreach (var f in new[] { _db, _db + "-wal", _db + "-shm" })
        {
            try { File.Delete(f); } catch (IOException) { }
        }

        try { if (Directory.Exists(_db + ".backups")) Directory.Delete(_db + ".backups", true); } catch (IOException) { }

        GC.SuppressFinalize(this);
    }
}

