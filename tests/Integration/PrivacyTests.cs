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

/// <summary>The sample club (made-up names) in process, on its own SQLite file, for the privacy matrix.</summary>
public sealed class PrivacyApp : IAsyncLifetime
{
    private readonly string _db = Path.Combine(Path.GetTempPath(), $"bgc-privacy-{Guid.NewGuid():N}.db");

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
            .UseSetting("Logging:LogLevel:Default", "Warning"));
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

    public Task DeliverAsync() => Services.GetRequiredService<OutboxDispatcher>().DispatchPendingAsync(default);

    public async ValueTask DisposeAsync()
    {
        await Factory.DisposeAsync();
        SqliteConnection.ClearAllPools();
        foreach (var f in new[] { _db, _db + "-wal", _db + "-shm" })
        {
            try { File.Delete(f); } catch (IOException) { }
        }

        try { if (Directory.Exists(_db + ".backups")) Directory.Delete(_db + ".backups", true); } catch (IOException) { }
    }
}

/// <summary>
/// T077, FR-032, Q24, FR-046: the privacy matrix for the club link, over HTTP as anyone holding the link would.
/// Everyone's picks are visible with first names, and with a surname's initial where two share a first name; an
/// account holder's entries (picks and registration) cannot be changed through the link; the published tables show
/// first names; Keep-apart pairs are never readable without an organiser and nothing on the link names one.
/// (tests/E2E/PrivacyTests.cs covers first names only and the picks refusal against a running app.)
/// </summary>
[Trait("Category", "Integration")]
public class PrivacyTests(PrivacyApp app) : IClassFixture<PrivacyApp>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    // People show by their "Your name" (rules.md, Your name; #42), so names are not secret; emails are.
    internal static void NoEmails(string json) => Assert.DoesNotContain("@example", json, StringComparison.Ordinal);

    private async Task<Guid> RegisterAsync(HttpClient http, string name)
    {
        var r = await http.PostAsJsonAsync($"{app.NightPath}/registrations", new { name }, Ct);
        Assert.True(r.IsSuccessStatusCode, await r.Content.ReadAsStringAsync(Ct));
        await app.DeliverAsync();
        using var scope = app.Services.CreateScope();
        return (await scope.ServiceProvider.GetRequiredService<IPeopleQueries>().GetNameOnlyMembersAsync(Ct)).Single(p => p.DisplayName == name).Id.Value;
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task Two_people_sharing_a_first_name_show_by_their_own_names_as_typed()
    {
        using var http = app.Client();
        var north = await RegisterAsync(http, "Bellamy Northcott");
        var south = await RegisterAsync(http, "Bellamy Southwell");
        foreach (var id in new[] { north, south })
        {
            // Each person changes only their own picks (FR-305-9): this browser says who it is first.
            await http.GetAsync($"/attend/remember?link={Uri.EscapeDataString(app.Link)}&person={id}", Ct);
            var saved = await http.PutAsJsonAsync($"{app.NightPath}/ballots/{id}", new { ranks = new[] { app.Offered[0].Value }, ok = Array.Empty<Guid>(), no = Array.Empty<Guid>() }, Ct);
            Assert.True(saved.IsSuccessStatusCode, await saved.Content.ReadAsStringAsync(Ct));
        }

        await app.DeliverAsync();
        var json = await http.GetStringAsync(app.NightPath, Ct);
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        // Everyone's picks (participants, and each game's pickedBy) show each person by their "Your name" (#42).
        var participants = root.GetProperty("participants").EnumerateArray().Select(p => p.GetProperty("name").GetString()).ToList();
        var pickedBy = root.GetProperty("offeredGames").EnumerateArray()
            .SelectMany(g => g.GetProperty("pickedBy").EnumerateArray()).Select(p => p.GetProperty("name").GetString()).ToList();
        foreach (var shown in new[] { participants, pickedBy })
        {
            Assert.Contains("Bellamy Northcott", shown);
            Assert.Contains("Bellamy Southwell", shown);
        }

        NoEmails(json);
    }
    [Fact]
    [Trait("Category", "Integration")]
    public async Task An_account_holders_picks_and_registration_cannot_be_changed_through_the_club_link()
    {
        var dana = app.Accounts["Dana Player"];
        using var http = app.Client();
        IReadOnlyList<GameId>? before;
        using (var scope = app.Services.CreateScope())
        {
            before = (await scope.ServiceProvider.GetRequiredService<ISelectionQueries>().GetBallotAsync(app.Night, dana, Ct))?.Ranks?.ToList();
        }

        var put = await http.PutAsJsonAsync($"{app.NightPath}/ballots/{dana.Value}", new { ranks = new[] { app.Offered[^1].Value }, ok = Array.Empty<Guid>(), no = Array.Empty<Guid>() }, Ct);
        var withdraw = await http.DeleteAsync($"{app.NightPath}/registrations/{dana.Value}", Ct);
        await app.DeliverAsync();

        Assert.False(put.IsSuccessStatusCode, "The club link changed an account holder's picks.");
        Assert.False(withdraw.IsSuccessStatusCode, "The club link withdrew an account holder from the night.");
        using var after = app.Services.CreateScope();
        var sp = after.ServiceProvider;
        Assert.Equal(before, (await sp.GetRequiredService<ISelectionQueries>().GetBallotAsync(app.Night, dana, Ct))?.Ranks?.ToList());
        var json = await http.GetStringAsync(app.NightPath, Ct);
        Assert.Contains("Dana", json, StringComparison.Ordinal);
    }
}

/// <summary>
/// T077, FR-032, FR-046: the published tables on the club link, on their own club (publishing closes the night's
/// phases, which would refuse the other privacy cases' registrations).
/// </summary>
[Trait("Category", "Integration")]
public class PublishedTablesPrivacyTests(PrivacyApp app) : IClassFixture<PrivacyApp>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    [Trait("Category", "Integration")]
    public async Task Keep_apart_pairs_are_never_readable_without_an_organiser_and_the_published_tables_name_none_and_show_names_as_typed()
    {
        var organiser = await app.SignedInAsync("Alex Organiser");
        var member = await app.SignedInAsync("Dana Player");
        var pair = await organiser.PostAsJsonAsync("/api/seating/placement-rules/KeepApart/pairs",
            new { personA = app.Accounts["Dana Player"].Value, personB = app.Accounts["Ellis Player"].Value }, Ct);
        Assert.True(pair.IsSuccessStatusCode, await pair.Content.ReadAsStringAsync(Ct));
        var on = await organiser.PutAsJsonAsync("/api/seating/placement-rules", new { rules = new[] { new { name = "KeepApart", on = true } } }, Ct);
        Assert.True(on.IsSuccessStatusCode, await on.Content.ReadAsStringAsync(Ct));

        using var anonymous = app.Client();
        Assert.False((await anonymous.GetAsync("/api/seating/placement-rules/KeepApart/pairs", Ct)).IsSuccessStatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await member.GetAsync("/api/seating/placement-rules/KeepApart/pairs", Ct)).StatusCode);

        // The organiser builds and publishes the night's tables with the pair applied.
        using (var scope = app.Services.CreateScope())
        {
            var arrange = scope.ServiceProvider.GetRequiredService<GameKnights.Seating.Contracts.IArrangeSeating>();
            var result = await arrange.BuildAsync(app.Night, "Borda", null, app.Accounts["Alex Organiser"], Ct);
            Assert.True(result.IsSuccess, result.Refusal?.Message);
            var published = await arrange.PublishAsync(app.Night, app.Accounts["Alex Organiser"], Ct);
            Assert.True(published.IsSuccess, published.Refusal?.Message);
        }

        await app.DeliverAsync();
        var json = await anonymous.GetStringAsync(app.NightPath, Ct);
        Assert.Contains("Casey", json, StringComparison.Ordinal);
        using (var scope = app.Services.CreateScope())
        {
            var tables = await scope.ServiceProvider.GetRequiredService<GameKnights.Seating.Contracts.ISeatingQueries>().GetPublishedAsync(app.Night, Ct);
            Assert.NotNull(tables);
        }

        Assert.DoesNotContain("keep apart", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("keepapart", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("kept apart", json, StringComparison.OrdinalIgnoreCase);
        PrivacyTests.NoEmails(json);
        organiser.Dispose();
        member.Dispose();
    }
}
