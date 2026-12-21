using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net.Http.Json;
using System.Text.Json;
using GameKnights.GameNights.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.Selection.Contracts;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.Tests.Perf;

/// <summary>
/// T081 (capacity goal in T271: about 50 voters in the 10 minutes before voting closes, pages under 1s). The sample
/// club on a real port and a SQLite file, as deployed. Fifty people, each in their own client, open the club link on
/// the night, add their name, save their picks and open the night again to see everyone's, arriving over one minute:
/// ten times the goal's rate. Every page and every call must answer in under a second.
/// </summary>
[Trait("Category", "Perf")]
public sealed class VoteCloseSpike : IAsyncLifetime
{
    private const int Voters = 50;
    private static readonly TimeSpan Budget = TimeSpan.FromSeconds(1);

    /// <summary>The window the voters arrive in; PERF_WINDOW_SECONDS changes it (0 sends everyone at once).</summary>
    private static readonly TimeSpan Window = TimeSpan.FromSeconds(
        int.TryParse(Environment.GetEnvironmentVariable("PERF_WINDOW_SECONDS"), out var s) ? s : 60);

    private readonly string _db = Path.Combine(Path.GetTempPath(), $"bgc-perf-{Guid.NewGuid():N}.db");
    private WebApplicationFactory<Program> _factory = null!;
    private string _baseUrl = "";
    private string _link = "";
    private Guid _night;
    private IReadOnlyList<Guid> _offered = [];

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b
            .UseEnvironment("Development")
            .UseSetting("urls", "http://127.0.0.1:0")
            .UseSetting("Database:Sqlite", $"Data Source={_db}")
            .UseSetting("Backups:Folder", _db + ".backups")
            .UseSetting("Logging:LogLevel:Default", "Warning"));
        _factory.UseKestrel(0);
        _factory.StartServer();
        _baseUrl = _factory.ClientOptions.BaseAddress.ToString().TrimEnd('/');
        using var scope = _factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var night = (await sp.GetRequiredService<IGameNightQueries>().GetCurrentAsync(default))!.Id;
        _night = night.Value;
        _offered = [.. (await sp.GetRequiredService<ISelectionQueries>().GetOfferedGamesAsync(night, default)).Select(o => o.GameId.Value)];
        _link = Uri.EscapeDataString(await sp.GetRequiredService<IClubLink>().GetTokenAsync(default));
    }

    public async ValueTask DisposeAsync()
    {
        await _factory.DisposeAsync();
        SqliteConnection.ClearAllPools();
        foreach (var f in new[] { _db, _db + "-wal", _db + "-shm" })
        {
            try { File.Delete(f); } catch (IOException) { }
        }

        try { if (Directory.Exists(_db + ".backups")) Directory.Delete(_db + ".backups", true); } catch (IOException) { }
    }

    private string NightPage => $"/n/{_link}/nights/{_night}";
    private string NightApi => $"/api/n/{_link}/nights/{_night}";

    [Fact]
    [Trait("Category", "Perf")]
    public async Task Fifty_voters_at_once_before_voting_closes_get_every_page_in_under_a_second()
    {
        Assert.True(_offered.Count >= 3, "The sample club's night has fewer than three games offered.");
        var timings = new ConcurrentBag<(string Step, TimeSpan Took, bool Ok, string Detail)>();

        // One person first, so start-up work (compiling, caches) is not counted against the spike.
        using (var warm = NewClient())
        {
            await Time(warm, "warm-up", HttpMethod.Get, NightPage, null, new ConcurrentBag<(string, TimeSpan, bool, string)>());
            await Time(warm, "warm-up", HttpMethod.Get, NightApi, null, new ConcurrentBag<(string, TimeSpan, bool, string)>());
        }

        var clock = Stopwatch.StartNew();
        // Arrivals spread evenly over the window: 50 in 60 seconds by default, ten times the goal's 50 in 10 minutes.
        var gap = Window / Voters;
        await Task.WhenAll(Enumerable.Range(1, Voters).Select(async i =>
        {
            await Task.Delay(gap * (i - 1), Ct);
            await VoteAsync(i, timings);
        }));
        clock.Stop();

        var failed = timings.Where(t => !t.Ok).Select(t => $"{t.Step}: {t.Detail}").ToList();
        Assert.True(failed.Count == 0, $"{failed.Count} calls failed:{Environment.NewLine}{string.Join(Environment.NewLine, failed.Take(10))}");
        Assert.Equal(Voters * 4, timings.Count);

        var report = string.Join(Environment.NewLine, timings.GroupBy(t => t.Step).Select(g =>
        {
            var ms = g.Select(t => t.Took.TotalMilliseconds).Order().ToList();
            return $"{g.Key}: median {ms[ms.Count / 2]:F0} ms, 95th {ms[(int)(ms.Count * 0.95)]:F0} ms, slowest {ms[^1]:F0} ms";
        }));
        TestContext.Current.TestOutputHelper?.WriteLine($"{Voters} voters in {clock.Elapsed.TotalSeconds:F1}s{Environment.NewLine}{report}");
        var slow = timings.Where(t => t.Took >= Budget).Select(t => $"{t.Step} {t.Took.TotalMilliseconds:F0} ms").ToList();
        Assert.True(slow.Count == 0, $"{slow.Count} calls took a second or more:{Environment.NewLine}{string.Join(Environment.NewLine, slow.Take(10))}{Environment.NewLine}{report}");

        // Everyone's picks are on the night.
        using var check = NewClient();
        using var doc = JsonDocument.Parse(await check.GetStringAsync(NightApi, Ct));
        var participants = doc.RootElement.GetProperty("participants").EnumerateArray().Select(p => p.GetProperty("name").GetString()).ToHashSet();
        Assert.All(Enumerable.Range(1, Voters), i => Assert.Contains($"Spike{i:D2}", participants));
    }

    private async Task VoteAsync(int i, ConcurrentBag<(string, TimeSpan, bool, string)> timings)
    {
        using var http = NewClient();
        await Time(http, "open the night page", HttpMethod.Get, NightPage, null, timings);
        var added = await Time(http, "add my name", HttpMethod.Post, $"{NightApi}/registrations", new { name = $"Spike{i:D2}" }, timings);
        var person = added is null ? (Guid?)null : FindId(added, $"Spike{i:D2}");
        var ranks = Enumerable.Range(0, 3).Select(k => _offered[(i + k) % _offered.Count]).ToArray();
        if (person is { } id)
        {
            // The join step remembers who this browser is; each person changes only their own picks (FR-305-9).
            await http.GetAsync(new Uri($"/attend/remember?link={_link}&person={id}", UriKind.Relative), Ct);
            await Time(http, "save my picks", HttpMethod.Put, $"{NightApi}/ballots/{id}", new { ranks, ok = Array.Empty<Guid>(), no = Array.Empty<Guid>() }, timings);
        }
        else
        {
            timings.Add(("save my picks", TimeSpan.Zero, false, "no person id in the registration answer"));
        }

        await Time(http, "see everyone's picks", HttpMethod.Get, NightApi, null, timings);
    }

    /// <summary>The new person's id from the registration answer: a top-level id, or the participant with that name.</summary>
    private static Guid? FindId(string json, string name)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        foreach (var key in new[] { "personId", "id" })
        {
            if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty(key, out var v) && v.TryGetGuid(out var g))
            {
                return g;
            }
        }

        foreach (var list in new[] { "participants", "knownNames", "registeredPeople" })
        {
            if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty(list, out var arr) && arr.ValueKind == JsonValueKind.Array)
            {
                foreach (var p in arr.EnumerateArray())
                {
                    var shown = p.TryGetProperty("name", out var n) ? n.GetString() : null;
                    if (shown == name && p.TryGetProperty("id", out var id) && id.TryGetGuid(out var g))
                    {
                        return g;
                    }
                }
            }
        }

        return null;
    }

    private static async Task<string?> Time(HttpClient http, string step, HttpMethod method, string path, object? body, ConcurrentBag<(string, TimeSpan, bool, string)> timings)
    {
        using var request = new HttpRequestMessage(method, path) { Content = body is null ? null : JsonContent.Create(body) };
        var clock = Stopwatch.StartNew();
        using var response = await http.SendAsync(request, Ct);
        var text = await response.Content.ReadAsStringAsync(Ct);
        clock.Stop();
        timings.Add((step, clock.Elapsed, response.IsSuccessStatusCode, $"{(int)response.StatusCode} {text[..Math.Min(200, text.Length)]}"));
        return response.IsSuccessStatusCode ? text : null;
    }

    private HttpClient NewClient() => new(new HttpClientHandler { UseCookies = true, CookieContainer = new System.Net.CookieContainer() })
    {
        BaseAddress = new Uri(_baseUrl),
        Timeout = TimeSpan.FromSeconds(30),
    };
}
