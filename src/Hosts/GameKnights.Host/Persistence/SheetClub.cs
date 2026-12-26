using System.Text.Json;
using GameKnights.Api.Auth;
using GameKnights.Api.Screens;
using GameKnights.Api.Client.Screens;
using GameKnights.Workers.Dispatch;
using GameKnights.GameNights.Contracts;
using GameKnights.Library.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.People.Contracts;
using GameKnights.Seating.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;

namespace GameKnights.Host.Persistence;

/// <summary>
/// Seeds a development club from a private file of club data: the club, its past nights (who hosted
/// and played what), then this week's hosts and their games with everyone registered, the host call
/// closed and voting open. The file never goes in the repository: it lives in the git-ignored
/// private/ folder, and Aspire passes its path as Seed:SheetFile. Every person is a dev account, so
/// the dev sign-in page lists them all. Uses the real use cases.
/// </summary>
public static class SheetClub
{
    private sealed record Data(
        ClubData Club, CurrentData? Current, string? Organiser, HostData[]? Hosts, BallotData? Ballot, VoteData[]? Ballots,
        GameData[]? Games, NightData[]? History, SeriesData[]? Series = null, OneOffData[]? OneOffs = null, string[]? Members = null);

    /// <summary>One tester's entry from the test-accounts source: a scenario person, linked by sub now or by verified email later.</summary>
    public sealed record TestAccount(string Person, string? Email, string? Sub, IReadOnlyList<string> Roles);

    /// <summary>
    /// The test-accounts source (private/test-accounts.json, or the Seed:TestAccounts setting from Key Vault):
    /// { "scenario person": { "email": "...", "sub": "...", "role": "organiser" | ["organiser", "systemAdmin"] } }.
    /// </summary>
    public static IReadOnlyList<TestAccount> ParseTestAccounts(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var list = new List<TestAccount>();
        foreach (var entry in doc.RootElement.EnumerateObject())
        {
            string? Text(string name) => entry.Value.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
            var roles = new List<string>();
            foreach (var name in new[] { "role", "roles" })
            {
                if (entry.Value.TryGetProperty(name, out var r))
                {
                    if (r.ValueKind == JsonValueKind.String)
                    {
                        roles.Add(r.GetString()!);
                    }
                    else if (r.ValueKind == JsonValueKind.Array)
                    {
                        roles.AddRange(r.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()!));
                    }
                }
            }

            list.Add(new TestAccount(entry.Name, Text("email"), Text("sub"), roles));
        }

        return list;
    }

    /// <summary>A weekly series: every past and current night on its weekday is one of its nights.</summary>
    private sealed record SeriesData(string Name, DayOfWeek Weekday, TimeOnly Start, TimeOnly Close, string? Venue);

    /// <summary>A one-off night outside any series; a date before today is left out.</summary>
    private sealed record OneOffData(DateOnly Date, string? Name, TimeOnly Start, TimeOnly? Close, string? Venue);

    /// <summary>The club's settings. Selection mode and Borda weights are recorded for reference: the seed uses the app's defaults (Democracy, 3/2/1/0.5).</summary>
    private sealed record ClubData(
        string Name, string Venue, DayOfWeek MeetingDay, TimeOnly Start, TimeOnly Close, string TimeZone, int Tables,
        int? AverageTableSize = null, int? MaxNominationsPerHost = null, int? MaxRanks = null);

    private sealed record CurrentData(string Organiser, HostData[] Hosts, BallotData? Ballot, VoteData[]? Ballots);

    private sealed record HostData(string Name, int[] Games);

    private sealed record BallotData(string Voter, string[] Top, string[] Happy);

    /// <summary>A ballot by BGG id; an empty one is someone who signed up without voting.</summary>
    private sealed record VoteData(string Voter, int[] Top, int[] Happy);

    private sealed record GameData(
        int BggId, string Name, string? ImageUrl, int MinPlayers, int MaxPlayers, int? BestPlayers,
        int PlayingTimeMinutes, decimal Weight, decimal BggRating);

    private sealed record NightData(DateOnly Date, TableData[] Tables);

    private sealed record TableData(string Game, int? BggId, string? Host, string[] Players);

    private static readonly JsonSerializerOptions Json =
        new(JsonSerializerDefaults.Web) { Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() } };

    private static Data Read(string file) =>
        File.Exists(file)
            ? JsonSerializer.Deserialize<Data>(File.ReadAllText(file), Json)!
            : throw new FileNotFoundException($"Seed:Club is Sheet, but the private club data file is missing: {file}", file);

    /// <summary>The games the file carries, for the recorded BGG stub.</summary>
    public static IReadOnlyList<GameReferenceData> RecordedGames(string? file) =>
        file is null || !File.Exists(file)
            ? []
            : [.. (Read(file).Games ?? []).Select(g => new GameReferenceData(
                g.BggId, g.Name, g.ImageUrl, g.MinPlayers, g.MaxPlayers, g.BestPlayers, g.PlayingTimeMinutes, g.Weight, g.BggRating))];

    public static async Task<SampleClub.Seeded?> SeedAsync(
        IServiceProvider services, string file, IReadOnlyList<TestAccount>? testAccounts = null,
        IReadOnlyDictionary<string, string>? bggUsernames = null, CancellationToken ct = default)
    {
        var data = Read(file);
        var current = data.Current ?? new CurrentData(data.Organiser!, data.Hosts!, data.Ballot, data.Ballots);
        var votes = current.Ballots ?? [];

        // Every test account names a scenario person; the error names the key, never its values.
        var scenarioNames = (data.Members ?? [])
            .Concat((data.History ?? []).SelectMany(n => n.Tables.SelectMany(t => t.Players.Append(t.Host ?? ""))))
            .Concat(current.Hosts.Select(h => h.Name)).Concat(votes.Select(v => v.Voter)).Append(current.Organiser)
            .Where(n => n.Length > 0).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var t in testAccounts ?? [])
        {
            if (!scenarioNames.Contains(t.Person))
            {
                throw new InvalidOperationException($"The test accounts name \"{t.Person}\", who is not a person in the scenario {Path.GetFileName(file)}.");
            }

            if (string.IsNullOrWhiteSpace(t.Sub) && string.IsNullOrWhiteSpace(t.Email))
            {
                throw new InvalidOperationException($"The test account \"{t.Person}\" has neither a sub nor an email.");
            }
        }

        // The file in the club import's shape (contracts/club-import.md), read by the same import as the Import page (FR-052).
        var clubFile = ImportFile(file, current);

        using var scope = services.CreateScope();
        var sp = scope.ServiceProvider;
        var membership = sp.GetRequiredService<IMembershipQueries>();
        var accounts = sp.GetRequiredService<DevAccounts>();
        if ((await membership.GetClubSettingsAsync(ct)).SetUpComplete)
        {
            // A club seeded before: its history is topped up, adding only what it lacks.
            await TopUpHistoryAsync(sp, clubFile, ct);
            await SetBggUsernamesAsync(sp, bggUsernames, ct);
            return null;
        }

        var signIn = sp.GetRequiredService<ISignIn>();
        var dispatcher = sp.GetRequiredService<OutboxDispatcher>();

        // Only the organiser has an account; everyone else comes in through the import as a name-only member.
        var club = data.Club;
        var email = $"{current.Organiser.Replace(" ", ".").ToLowerInvariant()}@example.test";
        var signedIn = await signIn.SignInAsync(DevelopmentSignIn.Provider, email, SignInEmail.Verified(email), current.Organiser, ct);
        var organiser = signedIn.Value!.Id;
        accounts.All.Add(organiser);
        await sp.GetRequiredService<ISetUpTheClub>().SetUpAsync(organiser, new ClubSettingsChange(
            Name: club.Name, Venue: club.Venue,
            MeetingDay: club.MeetingDay, StartTime: club.Start, ClosingTime: club.Close, TimeZone: club.TimeZone, Tables: club.Tables,
            AverageTableSize: club.AverageTableSize,
            MaxNominationsPerHost: club.MaxNominationsPerHost, MaxRanks: club.MaxRanks), ct);
        await dispatcher.DispatchPendingAsync(ct);

        // The import: members, games, series, past nights, one-off nights, and this week's night with its nominations
        // and registrations. Ballots wait until the host call is closed, below.
        var imported = await ImportAsync(sp, organiser, clubFile with { Current = clubFile.Current! with { Ballots = null } }, ct);
        var thisWeekId = imported.CurrentNightId is { } id ? new GameNightId(id)
            : throw new InvalidOperationException($"The seed's import made no night for this week: {string.Join(" ", imported.Warnings)}");

        var people = await PeopleByNameAsync(sp, ct);

        // The import leaves an account holder's nominations to them; the seed makes the organiser's.
        var find = sp.GetRequiredService<IFindAGame>();
        var nominate = sp.GetRequiredService<INominate>();
        var offeredNow = await sp.GetRequiredService<ISelectionQueries>().GetOfferedGamesAsync(thisWeekId, ct);
        foreach (var host in current.Hosts.Where(h => people.TryGetValue(h.Name, out var p) && p == organiser))
        {
            for (var i = 0; i < host.Games.Length; i++)
            {
                var game = await find.GetOrFetchAsync(host.Games[i], ct);
                if (game.Value is { } g && !offeredNow.Any(o => o.GameId == g.Id && o.Hosts.Any(h2 => h2.Host == organiser)))
                {
                    await nominate.NominateAsync(new NominateRequest(thisWeekId, g.Id, i == 0, null, null), organiser, null, Channel.System, ct);
                }
            }
        }

        // The nominations phase, by the purpose the night's mode gives it.
        var nominating = ModePhase.WithPurpose(await sp.GetRequiredService<ISelectionQueries>().GetPhaseListAsync(thisWeekId, ct), PhasePurpose.HostCall)
            ?? throw new InvalidOperationException("The night's mode has no nominations phase.");
        await sp.GetRequiredService<IControlPhases>().CloseAsync(thisWeekId, nominating, organiser, ct);
        await dispatcher.DispatchPendingAsync(ct);

        var register = sp.GetRequiredService<IRegister>();
        var thisWeeksPeople = current.Hosts.Select(h => people[h.Name]).Concat(votes.Select(v => people[v.Voter])).Append(organiser).Distinct().ToList();
        foreach (var p in thisWeeksPeople)
        {
            await register.RegisterAsync(thisWeekId, p, organiser, Channel.Proxy, ct);
        }

        if (current.Ballot is { } ballot)
        {
            var offered = (await sp.GetRequiredService<ISelectionQueries>().GetOfferedGamesAsync(thisWeekId, ct)).Select(o => o.GameId).ToList();
            var byName = await sp.GetRequiredService<IGameQueries>().GetManyAsync(offered, ct);
            GameId G(string name) => byName.Values.First(g => g.Name.StartsWith(name, StringComparison.OrdinalIgnoreCase)).Id;
            await sp.GetRequiredService<IRankOfferedGames>().CastAsync(thisWeekId, people[ballot.Voter],
                [.. ballot.Top.Select(G)], [.. ballot.Happy.Select(G)], [], organiser, Channel.Proxy, ct);
        }

        if (votes.Length > 0)
        {
            var games = sp.GetRequiredService<IGameQueries>();
            var offered = (await sp.GetRequiredService<ISelectionQueries>().GetOfferedGamesAsync(thisWeekId, ct)).Select(o => o.GameId).ToList();
            var byBgg = (await games.GetManyAsync(offered, ct)).Values.Where(g => g.BggId is not null).ToDictionary(g => g.BggId!.Value, g => g.Id);
            List<GameId> Ids(int[] bgg) => [.. bgg.Where(byBgg.ContainsKey).Select(b => byBgg[b])];
            foreach (var v in votes.Where(v => v.Top.Length + v.Happy.Length > 0))
            {
                await sp.GetRequiredService<IRankOfferedGames>().CastAsync(thisWeekId, people[v.Voter], Ids(v.Top), Ids(v.Happy), [], organiser, Channel.Proxy, ct);
            }
        }

        await dispatcher.DispatchPendingAsync(ct);

        // Test seeding: each listed person is set aside for a tester, linked now by sub or on a verified sign-in by email.
        var links = sp.GetRequiredService<ITestAccountLinks>();
        foreach (var t in testAccounts ?? [])
        {
            var linked = await links.PreLinkAsync(people[t.Person], t.Email, GameKnights.People.SignIn.Auth0.Auth0SignIn.Provider, t.Sub, t.Roles, ct);
            if (!linked.IsSuccess)
            {
                throw new InvalidOperationException($"The test account \"{t.Person}\" could not be set up: {linked.Refusal!.Message}");
            }

            await dispatcher.DispatchPendingAsync(ct);
        }

        await SetBggUsernamesAsync(sp, bggUsernames, ct);

        var link = await sp.GetRequiredService<IClubLink>().GetTokenAsync(ct);
        return new SampleClub.Seeded(thisWeekId, link, organiser, organiser, thisWeeksPeople, []);
    }

    /// <summary>The scenario as a club import file; an older file's top-level organiser, hosts and ballots are this week's.</summary>
    private static ClubImport.ClubFile ImportFile(string file, CurrentData current)
    {
        var read = ClubImport.Read(File.ReadAllText(file)) ?? throw new InvalidOperationException($"{Path.GetFileName(file)} is not a club data file.");
        return read with
        {
            Current = new ClubImport.CurrentData(current.Organiser,
                [.. current.Hosts.Select(h => new ClubImport.HostData(h.Name, [.. h.Games.Select(g => new ClubImport.NominatedGame(g))]))],
                [.. (current.Ballots ?? []).Select(v => new ClubImport.BallotData(v.Voter, [.. v.Top.Select(g => (int?)g)], v.Happy))]),
        };
    }

    /// <summary>Runs the club import (the one the Import page uses) for the seed, delivering its events as it goes.</summary>
    private static async Task<ImportSummaryView> ImportAsync(IServiceProvider sp, PersonId organiser, ClubImport.ClubFile file, CancellationToken ct)
    {
        var dispatcher = sp.GetRequiredService<OutboxDispatcher>();
        var import = sp.GetRequiredService<ClubImport>();
        import.Settle = dispatcher.DispatchPendingAsync;
        var result = await import.ImportAsync(organiser, file, false, ct);
        await dispatcher.DispatchPendingAsync(ct);
        return result.Ok ? result.Value! : throw new InvalidOperationException($"The seed's import failed: {result.Message}");
    }

    private static async Task<Dictionary<string, PersonId>> PeopleByNameAsync(IServiceProvider sp, CancellationToken ct)
    {
        var peopleQueries = sp.GetRequiredService<IPeopleQueries>();
        var byName = new Dictionary<string, PersonId>(StringComparer.OrdinalIgnoreCase);
        foreach (var a in await peopleQueries.GetAccountsAsync(ct))
        {
            byName.TryAdd(a.DisplayName.Trim(), a.Id);
        }

        foreach (var n in await peopleQueries.GetNameOnlyMembersAsync(ct))
        {
            byName.TryAdd(n.DisplayName.Trim(), n.Id);
        }

        return byName;
    }

    /// <summary>
    /// The private BGG usernames source (private/test-bgg-usernames.json): { "scenario person": "BGG username" }.
    /// A missing file is no usernames, not an error.
    /// </summary>
    public static IReadOnlyDictionary<string, string> ReadBggUsernames(string? file)
    {
        if (file is null || !File.Exists(file))
        {
            return new Dictionary<string, string>();
        }

        var map = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(file)) ?? [];
        return map.Where(e => !string.IsNullOrWhiteSpace(e.Key) && !string.IsNullOrWhiteSpace(e.Value))
            .ToDictionary(e => e.Key.Trim(), e => e.Value.Trim(), StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Each listed scenario person gets their BGG username and a queued collection sync, as if set on My account (J30).
    /// Unlisted people get none; a name that is not in the club is skipped. Runs on every seed, so a re-seed keeps it.
    /// </summary>
    private static async Task SetBggUsernamesAsync(IServiceProvider sp, IReadOnlyDictionary<string, string>? usernames, CancellationToken ct)
    {
        if (usernames is not { Count: > 0 })
        {
            return;
        }

        var peopleQueries = sp.GetRequiredService<IPeopleQueries>();
        var byName = new Dictionary<string, PersonId>(StringComparer.OrdinalIgnoreCase);
        foreach (var a in await peopleQueries.GetAccountsAsync(ct))
        {
            byName.TryAdd(a.DisplayName.Trim(), a.Id);
        }

        foreach (var n in await peopleQueries.GetNameOnlyMembersAsync(ct))
        {
            byName.TryAdd(n.DisplayName.Trim(), n.Id);
        }

        var links = sp.GetRequiredService<ITestAccountLinks>();
        foreach (var (name, username) in usernames)
        {
            if (byName.TryGetValue(name, out var person))
            {
                await links.SetBggUsernameAsync(person, username, ct);
            }
        }

        await sp.GetRequiredService<OutboxDispatcher>().DispatchPendingAsync(ct);
    }

    /// <summary>
    /// A club seeded before: the file goes through the club import again, which adds only the members, games, series,
    /// past nights and tables the club lacks and changes nothing already there (FR-052). This week's night is left alone.
    /// </summary>
    private static async Task TopUpHistoryAsync(IServiceProvider sp, ClubImport.ClubFile file, CancellationToken ct)
    {
        var membership = sp.GetRequiredService<IMembershipQueries>();
        PersonId? admin = null;
        foreach (var o in await membership.GetOrganisersAsync(ct))
        {
            if (await membership.IsSystemAdminAsync(o, ct))
            {
                admin = o;
                break;
            }
        }

        if (admin is { } runner)
        {
            await ImportAsync(sp, runner, file with { Current = null, OneOffs = null }, ct);
        }
    }
}
