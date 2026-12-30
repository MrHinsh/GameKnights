using System.Net;
using GameKnights.GameNights.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.People.Contracts;
using GameKnights.SharedKernel;
using GameKnights.Workers.Dispatch;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Mvc.Testing.Handlers;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.Tests.Api;

/// <summary>
/// The real host in process (WebApplicationFactory, no Kestrel, no browser) over its own SQLite file, copied from a
/// sample club seeded once per test run (SampleClub: made-up names, two nights, voting open on the first). One per
/// test class, so classes run in parallel and never see each other's changes. Workers are off; every write through a
/// client delivers the outbox before it returns, so what a test reads next is settled.
/// </summary>
public sealed class ApiApp : IAsyncLifetime
{
    private static readonly Lazy<Task<string>> Template = new(SeedTemplateAsync);

    private readonly string _db = Path.Combine(Path.GetTempPath(), $"bgc-api-{Guid.NewGuid():N}.db");
    private readonly Dictionary<PersonId, HttpClient> _clients = [];
    private readonly SemaphoreSlim _dispatch = new(1, 1);
    private WebApplicationFactory<Program> _factory = null!;

    public IServiceProvider Services => _factory.Services;

    /// <summary>Selection modes this copy offers besides the club's own, for what holds on a night of any mode.</summary>
    public IReadOnlyList<GameKnights.Selection.Contracts.ISelectionMode> AlsoOffers { get; init; } = [];

    /// <summary>What this copy does differently, such as a BGG that can be held up.</summary>
    public Action<IServiceCollection>? Configure { get; init; }

    /// <summary>Organiser who set the club up.</summary>
    public PersonId Alex { get; private set; }

    /// <summary>Second organiser.</summary>
    public PersonId Blair { get; private set; }

    /// <summary>Member who offered games on the first night (a host).</summary>
    public PersonId Casey { get; private set; }

    /// <summary>Member with an account, coming and voted.</summary>
    public PersonId Dana { get; private set; }

    /// <summary>Member with an account, coming and voted.</summary>
    public PersonId Ellis { get; private set; }

    /// <summary>Name-only members: Frankie, Gus, Harper, Indy, Jo.</summary>
    public IReadOnlyDictionary<string, PersonId> NameOnly { get; private set; } = new Dictionary<string, PersonId>();

    /// <summary>The first night: host call closed, voting open, eight coming.</summary>
    public GameNightId Night { get; private set; }

    /// <summary>The second night, a week later, host call open.</summary>
    public GameNightId NextNight { get; private set; }

    public string ClubLink { get; private set; } = "";

    public HttpClient Anonymous { get; private set; } = null!;
    public HttpClient Organiser => As(Alex);
    public HttpClient Host => As(Casey);
    public HttpClient Member => As(Dana);

    /// <summary>The club's System admin (the organiser who set it up).</summary>
    public HttpClient SystemAdmin => As(Alex);

    /// <summary>An organiser who is not a System admin.</summary>
    public HttpClient PlainOrganiser => As(Blair);

    public async ValueTask InitializeAsync()
    {
        var template = await Template.Value;
        File.Copy(template, _db);
        _factory = AlsoOffers.Count == 0 && Configure is null
            ? Start(_db)
            : Start(_db).WithWebHostBuilder(b => b.ConfigureTestServices(s =>
            {
                AlsoOffers.ToList().ForEach(m => s.AddSingleton(m));
                Configure?.Invoke(s);
            }));
        _ = _factory.Services;
        using var scope = Services.CreateScope();
        var sp = scope.ServiceProvider;
        var people = sp.GetRequiredService<IPeopleQueries>();
        var accounts = await people.GetAccountsAsync(default);
        PersonId Account(string name) => accounts.Single(p => p.DisplayName == name).Id;
        Alex = Account("Alex Organiser");
        Blair = Account("Blair Organiser");
        Casey = Account("Casey Host");
        Dana = Account("Dana Player");
        Ellis = Account("Ellis Player");
        NameOnly = (await people.GetNameOnlyMembersAsync(default)).ToDictionary(p => p.DisplayName, p => p.Id);
        var nights = sp.GetRequiredService<IGameNightQueries>();
        Night = (await nights.GetCurrentAsync(default))!.Id;
        NextNight = (await nights.GetUpcomingAsync(default)).Where(n => n.Id != Night).OrderBy(n => n.Date).First().Id;
        ClubLink = await sp.GetRequiredService<IClubLink>().GetTokenAsync(default);
        Anonymous = NewClient();
    }

    /// <summary>An offered game's id on the first night, by the start of its name ("CATAN").</summary>
    public async Task<Guid> GameAsync(string name)
    {
        using var scope = Services.CreateScope();
        var sp = scope.ServiceProvider;
        var offered = (await sp.GetRequiredService<GameKnights.Selection.Contracts.ISelectionQueries>().GetOfferedGamesAsync(Night, default)).Select(o => o.GameId).ToList();
        var games = await sp.GetRequiredService<GameKnights.Library.Contracts.IGameQueries>().GetManyAsync(offered, default);
        return games.Values.First(g => g.Name.StartsWith(name, StringComparison.OrdinalIgnoreCase)).Id.Value;
    }

    /// <summary>This many games offered on the club's night, to nominate on another.</summary>
    public async Task<IReadOnlyList<Guid>> OfferedGamesAsync(int count)
    {
        using var scope = Services.CreateScope();
        var offered = await scope.ServiceProvider.GetRequiredService<GameKnights.Selection.Contracts.ISelectionQueries>().GetOfferedGamesAsync(Night, default);
        return [.. offered.Select(o => o.GameId.Value).Distinct().Take(count)];
    }

    /// <summary>
    /// Moves when a night's host call opens, saying nothing: in the past it is open and no free place has been given yet (the
    /// moment before the event is handled); in the future it waits for its time.
    /// </summary>
    public async Task HostCallOpensAsync(GameNightId night, DateTimeOffset at)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<GameKnights.Selection.Data.SelectionDbContext>();
        var phase = await db.Set<GameKnights.Selection.Domain.Phases.Phase>().SingleAsync(p => p.GameNightId == night && p.Kind == "HostCall");
        db.Entry(phase).Property(p => p.OpensAt).CurrentValue = at;
        await db.SaveChangesAsync();
    }

    /// <summary>A client signed in as this person through the development sign-in, the scheme the E2E tests use.</summary>
    public HttpClient As(PersonId person)
    {
        lock (_clients)
        {
            if (_clients.TryGetValue(person, out var known))
            {
                return known;
            }
        }

        var client = NewClient();
        var signIn = client.PostAsync(new Uri($"/dev/sign-in/{person.Value}", UriKind.Relative), null).GetAwaiter().GetResult();
        if (signIn.StatusCode != HttpStatusCode.Redirect)
        {
            throw new InvalidOperationException($"Could not sign in as {person}: {signIn.StatusCode}.");
        }

        lock (_clients)
        {
            _clients[person] = client;
        }

        return client;
    }

    /// <summary>Someone new signing in for the first time, as the identity provider would let them (development sign-in).</summary>
    public async Task<(HttpClient Client, Guid Id)> NewAccountAsync(string email, string name)
    {
        var client = NewClient();
        using var form = new FormUrlEncodedContent(new Dictionary<string, string> { ["email"] = email, ["name"] = name });
        using var signedIn = await client.PostAsync(new Uri("/dev/sign-in/new", UriKind.Relative), form);
        if (signedIn.StatusCode != HttpStatusCode.Redirect)
        {
            throw new InvalidOperationException($"Could not sign in as {email}: {signedIn.StatusCode}.");
        }

        using var me = await client.GetAsync(new Uri("/api/me", UriKind.Relative));
        using var doc = System.Text.Json.JsonDocument.Parse(await me.Content.ReadAsStringAsync());
        return (client, doc.RootElement.GetProperty("id").GetGuid());
    }

    /// <summary>A browser that came through the club link: no account, the attendee cookie only.</summary>
    public async Task<HttpClient> AttendeeAsync()
    {
        var client = NewClient();
        await client.GetAsync(new Uri($"/n/{ClubLink}", UriKind.Relative));
        return client;
    }

    /// <summary>A browser that came through the club link and gave this name-only member's name: it is them (FR-305-9).</summary>
    public async Task<HttpClient> AttendeeAsAsync(PersonId person)
    {
        var client = await AttendeeAsync();
        await client.GetAsync(new Uri($"/attend/remember?link={Uri.EscapeDataString(ClubLink)}&person={person.Value}", UriKind.Relative));
        return client;
    }

    public HttpClient NewClient() =>
        _factory.CreateDefaultClient(new Uri("http://localhost"), new CookieContainerHandler(), new DeliverOutbox(Services, _dispatch));

    public async ValueTask DisposeAsync()
    {
        foreach (var c in _clients.Values)
        {
            c.Dispose();
        }

        await _factory.DisposeAsync();
        SqliteConnection.ClearAllPools();
        Delete(_db);
    }

    private static WebApplicationFactory<Program> Start(string db) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(b => b
            .UseEnvironment("Development")
            .UseSetting("Database:Sqlite", $"Data Source={db}")
            .UseSetting("Backups:Folder", db + ".backups")
            .UseSetting("Workers:Enabled", "false")
            .UseSetting("Logging:LogLevel:Default", "Warning")
            .UseSetting("Logging:LogLevel:Microsoft.EntityFrameworkCore", "None")
            .UseSetting("Logging:LogLevel:Microsoft.AspNetCore.HttpsPolicy", "None")
            .UseSetting("Logging:LogLevel:GameKnights.Host", "Error"));

    private static async Task<string> SeedTemplateAsync()
    {
        var file = Path.Combine(Path.GetTempPath(), $"bgc-api-template-{Guid.NewGuid():N}.db");
        await using (var factory = Start(file))
        {
            _ = factory.Services; // starting the host seeds the sample club
        }

        SqliteConnection.ClearAllPools();
        AppDomain.CurrentDomain.ProcessExit += (_, _) => Delete(file);
        return file;
    }

    private static void Delete(string db)
    {
        foreach (var f in new[] { db, db + "-journal", db + "-wal", db + "-shm" })
        {
            try { File.Delete(f); } catch (IOException) { }
        }

        try { if (Directory.Exists(db + ".backups")) Directory.Delete(db + ".backups", true); } catch (IOException) { }
    }

    /// <summary>After a write, delivers the outbox (what the workers do in production) so the next read is settled.</summary>
    private sealed class DeliverOutbox(IServiceProvider services, SemaphoreSlim gate) : DelegatingHandler
    {
        private static readonly SemaphoreSlim Gate = new(1, 1);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var response = await base.SendAsync(request, cancellationToken);
            if (request.Method != HttpMethod.Get)
            {
                await gate.WaitAsync(cancellationToken);
                try
                {
                    await services.GetRequiredService<OutboxDispatcher>().DispatchPendingAsync(cancellationToken);
                }
                finally
                {
                    gate.Release();
                }
            }

            return response;
        }
    }
}
