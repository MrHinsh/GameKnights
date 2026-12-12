using System.Text.Json;
using GameKnights.Membership.Contracts;
using GameKnights.People.Contracts;
using GameKnights.People.SignIn.Development;
using GameKnights.SharedKernel;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace GameKnights.Tests.E2E;

/// <summary>
/// Going live: a fresh database (no seed), the first account sets the club up, and the import of the club's file
/// through the MCP tool (POST /api/import) brings in everything: members, BGG usernames, series, past nights and
/// one-off nights. Each test has a database of its own.
/// </summary>
public sealed class EmptyClubApp : IAsyncDisposable
{
    private readonly string _db = Path.Combine(Path.GetTempPath(), $"bgc-golive-{Guid.NewGuid():N}.db");
    private readonly WebApplicationFactory<Program> _factory;

    public string BaseUrl { get; }
    public IServiceProvider Services => _factory.Services;
    public PersonId Admin { get; private set; }

    private EmptyClubApp()
    {
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b
            .UseEnvironment("Development")
            .UseSetting("urls", "http://127.0.0.1:0")
            .UseSetting("Seed:SampleClub", "false")
            .UseSetting("Database:Sqlite", $"Data Source={_db}"));
        _factory.UseKestrel(0);
        _factory.StartServer();
        BaseUrl = _factory.ClientOptions.BaseAddress.ToString().TrimEnd('/');
    }

    /// <summary>An empty club, set up by its first account, who is its organiser and system admin.</summary>
    public static async Task<EmptyClubApp> StartAsync(CancellationToken ct)
    {
        var app = new EmptyClubApp();
        using var scope = app.Services.CreateScope();
        var sp = scope.ServiceProvider;
        const string email = "golive.admin@example.test";
        app.Admin = (await sp.GetRequiredService<ISignIn>().SignInAsync(DevelopmentSignIn.Provider, email, SignInEmail.Verified(email), "Go Live Admin", ct)).Value!.Id;
        sp.GetRequiredService<DevAccounts>().All.Add(app.Admin);
        var setUp = await sp.GetRequiredService<ISetUpTheClub>().SetUpAsync(app.Admin, new ClubSettingsChange(
            Name: "Go Live Club", Venue: "Go Live Hall", MeetingDay: DayOfWeek.Monday, StartTime: new TimeOnly(18, 30),
            ClosingTime: new TimeOnly(22, 30), TimeZone: "Europe/London", Tables: 14, AverageTableSize: 4), ct);
        Assert.True(setUp.IsSuccess, setUp.Refusal?.Message);
        Assert.True(await sp.GetRequiredService<IMembershipQueries>().IsSystemAdminAsync(app.Admin, ct));
        return app;
    }

    public async Task<McpClient> ConnectAsync(CancellationToken ct)
    {
        var transport = new HttpClientTransport(new HttpClientTransportOptions
        {
            Endpoint = new Uri(BaseUrl + "/mcp"),
            TransportMode = HttpTransportMode.StreamableHttp,
            AdditionalHeaders = new Dictionary<string, string> { ["Authorization"] = "Bearer " + DevelopmentToken.For(Admin) },
        });
        return await McpClient.CreateAsync(transport, cancellationToken: ct);
    }

    /// <summary>The import through the MCP tool: the summary as JSON, and its text as the person would see it.</summary>
    public static async Task<(JsonElement Summary, string Text)> ImportAsync(McpClient client, string fileJson, bool dryRun, CancellationToken ct)
    {
        var result = await client.CallToolAsync("import_club_data", new Dictionary<string, object?> { ["fileJson"] = fileJson, ["confirm"] = !dryRun },
            cancellationToken: ct);
        var text = string.Concat(result.Content.OfType<TextContentBlock>().Select(t => t.Text));
        Assert.True(result.IsError != true, "The import was refused.");
        return (JsonDocument.Parse(text).RootElement, text);
    }

    public static (int Added, int Skipped) Count(JsonElement summary, string kind)
    {
        var c = summary.GetProperty("counts").EnumerateArray().FirstOrDefault(x => x.GetProperty("kind").GetString() == kind);
        return c.ValueKind == JsonValueKind.Undefined ? (0, 0) : (c.GetProperty("added").GetInt32(), c.GetProperty("skipped").GetInt32());
    }

    /// <summary>Everyone in the club, and how many of them have a BGG username.</summary>
    public async Task<(int People, int WithUsername, IReadOnlyList<PersonSummary> All)> PeopleAsync(CancellationToken ct)
    {
        using var scope = Services.CreateScope();
        var sp = scope.ServiceProvider;
        var queries = sp.GetRequiredService<IPeopleQueries>();
        var all = (await queries.GetAccountsAsync(ct)).Concat(await queries.GetNameOnlyMembersAsync(ct)).ToList();
        var usernames = sp.GetRequiredService<IImportBggUsernames>();
        var with = 0;
        foreach (var p in all)
        {
            if (await usernames.HasBggUsernameAsync(p.Id, ct))
            {
                with++;
            }
        }

        return (all.Count, with, all);
    }

    public async Task<bool> HasUsernameAsync(string name, CancellationToken ct)
    {
        var (_, _, all) = await PeopleAsync(ct);
        using var scope = Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IImportBggUsernames>().HasBggUsernameAsync(all.Single(p => p.DisplayName == name).Id, ct);
    }

    public async ValueTask DisposeAsync()
    {
        await _factory.DisposeAsync();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        File.Delete(_db);
    }
}

public class GoLiveImportTests
{
    private const string File = """
        {
          "club": { "name": "Invented Club", "venue": "Invented Hall", "meetingDay": "Monday", "start": "18:30", "close": "22:30",
                    "timeZone": "Europe/London", "tables": 14 },
          "series": [ { "name": "Invented Mondays", "weekday": "Monday", "start": "18:30", "close": "22:30", "venue": "Invented Hall" } ],
          "oneOffs": [ { "name": "Invented Festival", "date": "2031-06-07", "start": "12:00", "close": "22:00", "venue": "Invented Hall" } ],
          "members": [ "Quill Ambersmith", "Rook Vantablack", "Sorrel Pebbleworth" ],
          "games": [ { "bggId": 13, "name": "Catan", "imageUrl": null, "minPlayers": 3, "maxPlayers": 4, "bestPlayers": 4,
                       "playingTimeMinutes": 90, "weight": 2.3, "bggRating": 7.1 } ],
          "history": [
            { "date": "2026-11-02", "attendees": 3, "cancelled": 0,
              "tables": [ { "game": "Catan", "bggId": 13, "host": "Quill Ambersmith", "players": [ "Quill Ambersmith", "Rook Vantablack", "Sorrel Pebbleworth" ] } ] }
          ],
          "bggUsernames": { "Quill Ambersmith": "quill_invented", "Rook Vantablack": "rook-invented", "Nobody Atall": "nobody_invented", "Sorrel Pebbleworth": "bad/name" }
        }
        """;

    [Fact]
    public async Task On_an_empty_database_the_import_brings_in_members_usernames_series_and_one_offs_and_never_shows_a_username()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var app = await EmptyClubApp.StartAsync(ct);
        await using var client = await app.ConnectAsync(ct);

        var (preview, previewText) = await EmptyClubApp.ImportAsync(client, File, dryRun: true, ct);
        Assert.Equal((2, 0), EmptyClubApp.Count(preview, "BGG usernames"));
        Assert.Equal((1, 0), EmptyClubApp.Count(preview, "Series"));
        Assert.Equal((1, 0), EmptyClubApp.Count(preview, "One-off nights"));
        Assert.Equal((0, 0, 1), await PeopleCountAsync(app, ct));

        var (done, text) = await EmptyClubApp.ImportAsync(client, File, dryRun: false, ct);
        Assert.Equal((3, 0), EmptyClubApp.Count(done, "Members"));
        Assert.Equal((2, 0), EmptyClubApp.Count(done, "BGG usernames"));
        Assert.Equal((1, 0), EmptyClubApp.Count(done, "Series"));
        Assert.Equal((1, 0), EmptyClubApp.Count(done, "One-off nights"));
        Assert.Equal(1, EmptyClubApp.Count(done, "Past nights").Added);
        Assert.Equal((3, 2, 1), await PeopleCountAsync(app, ct));
        Assert.True(await app.HasUsernameAsync("Quill Ambersmith", ct));
        Assert.True(await app.HasUsernameAsync("Rook Vantablack", ct));
        Assert.False(await app.HasUsernameAsync("Sorrel Pebbleworth", ct));
        foreach (var report in new[] { previewText, text })
        {
            Assert.DoesNotContain("invented", report.Replace("Invented Mondays", "").Replace("Invented Festival", ""), StringComparison.Ordinal);
            Assert.DoesNotContain("bad/name", report, StringComparison.Ordinal);
        }

        Assert.Contains(done.GetProperty("warnings").EnumerateArray(), w => w.GetString() == "1 BGG usernames name nobody in the club; left out.");
        Assert.Contains(done.GetProperty("warnings").EnumerateArray(), w => w.GetString() == "1 BGG usernames are not valid BoardGameGeek usernames; left out.");

        // A second import changes nobody's username.
        var (again, _) = await EmptyClubApp.ImportAsync(client, File, dryRun: false, ct);
        Assert.Equal((0, 2), EmptyClubApp.Count(again, "BGG usernames"));
        Assert.Equal((0, 1), EmptyClubApp.Count(again, "Series"));
    }

    /// <summary>
    /// The go-live rehearsal (tools/club-import/Test-GoLive.ps1): the real file (GK_GOLIVE_FILE, under private/) into a
    /// fresh database, a dry run and then the import, as on go-live day. Writes counts only to GK_GOLIVE_REPORT, never a
    /// name or a username. Skipped unless GK_GOLIVE_FILE is set, so a normal run never needs the private file.
    /// </summary>
    [Fact]
    public async Task Go_live_rehearsal_imports_the_real_file_into_a_fresh_database()
    {
        var path = Environment.GetEnvironmentVariable("GK_GOLIVE_FILE");
        if (string.IsNullOrWhiteSpace(path))
        {
            Assert.Skip("Set GK_GOLIVE_FILE to rehearse going live (tools/club-import/Test-GoLive.ps1).");
        }

        var ct = TestContext.Current.CancellationToken;
        var json = await System.IO.File.ReadAllTextAsync(path, ct);
        await using var app = await EmptyClubApp.StartAsync(ct);
        await using var client = await app.ConnectAsync(ct);

        var (preview, _) = await EmptyClubApp.ImportAsync(client, json, dryRun: true, ct);
        var (done, _) = await EmptyClubApp.ImportAsync(client, json, dryRun: false, ct);
        var (people, withUsername, _) = await app.PeopleAsync(ct);
        using var file = JsonDocument.Parse(json);
        int Length(string name) => file.RootElement.TryGetProperty(name, out var v) ? v.ValueKind == JsonValueKind.Array ? v.GetArrayLength() : v.EnumerateObject().Count() : 0;

        var report = new Dictionary<string, object>
        {
            ["file"] = new Dictionary<string, int>
            {
                ["members"] = Length("members"), ["nights"] = Length("history"),
                ["tables"] = file.RootElement.TryGetProperty("history", out var h) ? h.EnumerateArray().Sum(n => n.GetProperty("tables").GetArrayLength()) : 0,
                ["bggUsernames"] = Length("bggUsernames"), ["series"] = Length("series"), ["oneOffs"] = Length("oneOffs"),
            },
            ["preview"] = Counts(preview),
            ["import"] = Counts(done),
            ["warnings"] = done.GetProperty("warnings").GetArrayLength(),
            ["database"] = new Dictionary<string, int> { ["people (besides the admin who imported)"] = people - 1, ["people with a BGG username"] = withUsername },
        };
        if (Environment.GetEnvironmentVariable("GK_GOLIVE_REPORT") is { Length: > 0 } reportPath)
        {
            await System.IO.File.WriteAllTextAsync(reportPath, JsonSerializer.Serialize(report, Indented), ct);
        }

        Assert.Equal(EmptyClubApp.Count(done, "BGG usernames").Added, withUsername);
        Assert.True(people > 1);
    }

    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

    private static Dictionary<string, string> Counts(JsonElement summary) =>
        summary.GetProperty("counts").EnumerateArray().ToDictionary(
            c => c.GetProperty("kind").GetString()!, c => $"{c.GetProperty("added").GetInt32()} added, {c.GetProperty("skipped").GetInt32()} skipped");

    private static async Task<(int People, int WithUsername, int Accounts)> PeopleCountAsync(EmptyClubApp app, CancellationToken ct)
    {
        var (people, with, all) = await app.PeopleAsync(ct);
        return (people - 1, with, all.Count(p => p.Kind == PersonKindDto.Account));
    }
}
