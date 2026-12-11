using System.Text.Json;
using GameKnights.Api.Auth;
using GameKnights.Api.Screens;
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

        using var scope = services.CreateScope();
        var sp = scope.ServiceProvider;
        var membership = sp.GetRequiredService<IMembershipQueries>();
        var accounts = sp.GetRequiredService<DevAccounts>();
        if ((await membership.GetClubSettingsAsync(ct)).SetUpComplete)
        {
            // A club seeded before: its history is topped up, adding only the nights and tables it lacks.
            await TopUpHistoryAsync(sp, data, ct);
            await SetBggUsernamesAsync(sp, bggUsernames, ct);
            return null;
        }

        var signIn = sp.GetRequiredService<ISignIn>();
        var dispatcher = sp.GetRequiredService<OutboxDispatcher>();
        var people = new Dictionary<string, PersonId>(StringComparer.OrdinalIgnoreCase);

        async Task<PersonId> Account(string name)
        {
            var email = $"{name.Replace(" ", ".").ToLowerInvariant()}@example.test";
            var p = await signIn.SignInAsync(DevelopmentSignIn.Provider, email, SignInEmail.Verified(email), name, ct);
            accounts.All.Add(p.Value!.Id);
            return p.Value.Id;
        }

        // Everyone from the sheet but the organiser is a name-only member, as a club's people are before they sign up.
        var organiserId = default(PersonId?);
        async Task<PersonId> Member(string name)
        {
            if (!people.TryGetValue(name, out var id))
            {
                var added = await sp.GetRequiredService<IAddNameOnlyMember>().AddAsync(name, organiserId, Channel.Proxy, ct);
                id = added.Value!.Id;
                await dispatcher.DispatchPendingAsync(ct);
                people[name] = id;
            }

            return id;
        }

        var club = data.Club;
        var organiser = await Account(current.Organiser);
        people[current.Organiser] = organiser;
        organiserId = organiser;
        await sp.GetRequiredService<ISetUpTheClub>().SetUpAsync(organiser, new ClubSettingsChange(
            Name: club.Name, Venue: club.Venue,
            MeetingDay: club.MeetingDay, StartTime: club.Start, ClosingTime: club.Close, TimeZone: club.TimeZone, Tables: club.Tables,
            AverageTableSize: club.AverageTableSize,
            MaxNominationsPerHost: club.MaxNominationsPerHost, MaxRanks: club.MaxRanks), ct);

        // Series first: their next night opens as each is created, and past nights on their weekday join them.
        var scheduling = sp.GetRequiredService<IScheduleNights>();
        var seriesByDay = new Dictionary<DayOfWeek, GameNightSeriesDto>();
        foreach (var s in data.Series ?? [])
        {
            var first = (data.History ?? []).Select(n => n.Date).Where(d => d.DayOfWeek == s.Weekday).DefaultIfEmpty(DateOnly.FromDateTime(DateTime.Today)).Min();
            while (first.DayOfWeek != s.Weekday)
            {
                first = first.AddDays(1);
            }

            var created = await scheduling.CreateSeriesAsync(
                new SeriesRequest(s.Name, s.Weekday, 1, s.Start, s.Close, s.Venue, null, first, null, null), organiser, ct);
            seriesByDay[s.Weekday] = created.Value ?? throw new InvalidOperationException($"Could not create the series {s.Name}: {created.Refusal}");
            await dispatcher.DispatchPendingAsync(ct);
        }

        await WriteHistoryAsync(sp, data, organiser, Member, seriesByDay, ct);

        foreach (var name in current.Hosts.Select(h => h.Name).Concat(votes.Select(v => v.Voter)))
        {
            await Member(name);
        }

        var zone = TimeZoneInfo.FindSystemTimeZoneById(club.TimeZone);
        var date = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, zone).DateTime).AddDays(1);
        while (date.DayOfWeek != club.MeetingDay)
        {
            date = date.AddDays(1);
        }

        // A series on the meeting day has already opened this week's night; otherwise it is scheduled here.
        var opened = seriesByDay.GetValueOrDefault(club.MeetingDay) is { NextNight: { } next }
            ? (await sp.GetRequiredService<IRecordPastNights>().GetOnDateAsync(next, ct))
                .FirstOrDefault(n => n.SeriesId == seriesByDay[club.MeetingDay].Id && n.Status == GameNightStatusDto.Open)
            : null;
        var thisWeek = opened ?? (await sp.GetRequiredService<IScheduleGameNight>().ScheduleAsync(
            new ScheduleGameNight(date, club.Start, club.Close, club.Venue, club.Tables, null), organiser, ct)).Value!;
        await dispatcher.DispatchPendingAsync(ct);

        foreach (var o in data.OneOffs ?? [])
        {
            // A one-off in the past is refused by the use case, and so left out.
            await scheduling.CreateOneOffAsync(new OneOffNightRequest(o.Date, o.Start, o.Close, o.Name, o.Venue, null), organiser, ct);
            await dispatcher.DispatchPendingAsync(ct);
        }

        var find = sp.GetRequiredService<IFindAGame>();
        var nominate = sp.GetRequiredService<INominate>();
        foreach (var host in current.Hosts)
        {
            for (var i = 0; i < host.Games.Length; i++)
            {
                var game = await find.GetOrFetchAsync(host.Games[i], ct);
                await nominate.NominateAsync(new NominateRequest(thisWeek.Id, game.Value!.Id, i == 0, null, null), people[host.Name], ct);
            }
        }

        await sp.GetRequiredService<IControlPhases>().CloseAsync(thisWeek.Id, PhaseKindDto.HostCall, organiser, ct);

        var register = sp.GetRequiredService<IRegister>();
        var thisWeeksPeople = current.Hosts.Select(h => people[h.Name]).Concat(votes.Select(v => people[v.Voter])).Append(organiser).Distinct().ToList();
        foreach (var p in thisWeeksPeople)
        {
            await register.RegisterAsync(thisWeek.Id, p, organiser, Channel.Proxy, ct);
        }

        if (current.Ballot is { } ballot)
        {
            var offered = (await sp.GetRequiredService<ISelectionQueries>().GetOfferedGamesAsync(thisWeek.Id, ct)).Select(o => o.GameId).ToList();
            var byName = await sp.GetRequiredService<IGameQueries>().GetManyAsync(offered, ct);
            GameId G(string name) => byName.Values.First(g => g.Name.StartsWith(name, StringComparison.OrdinalIgnoreCase)).Id;
            await sp.GetRequiredService<IRankOfferedGames>().CastAsync(thisWeek.Id, people[ballot.Voter],
                [.. ballot.Top.Select(G)], [.. ballot.Happy.Select(G)], [], organiser, Channel.Proxy, ct);
        }

        if (votes.Length > 0)
        {
            var games = sp.GetRequiredService<IGameQueries>();
            var offered = (await sp.GetRequiredService<ISelectionQueries>().GetOfferedGamesAsync(thisWeek.Id, ct)).Select(o => o.GameId).ToList();
            var byBgg = (await games.GetManyAsync(offered, ct)).Values.Where(g => g.BggId is not null).ToDictionary(g => g.BggId!.Value, g => g.Id);
            List<GameId> Ids(int[] bgg) => [.. bgg.Where(byBgg.ContainsKey).Select(b => byBgg[b])];
            foreach (var v in votes.Where(v => v.Top.Length + v.Happy.Length > 0))
            {
                await sp.GetRequiredService<IRankOfferedGames>().CastAsync(thisWeek.Id, people[v.Voter], Ids(v.Top), Ids(v.Happy), [], organiser, Channel.Proxy, ct);
            }
        }

        await dispatcher.DispatchPendingAsync(ct);

        // Test seeding: each listed person is set aside for a tester, linked now by sub or on a verified sign-in by email.
        var links = sp.GetRequiredService<ITestAccountLinks>();
        foreach (var t in testAccounts ?? [])
        {
            var linked = await links.PreLinkAsync(await Member(t.Person), t.Email, GameKnights.People.SignIn.Auth0.Auth0SignIn.Provider, t.Sub, t.Roles, ct);
            if (!linked.IsSuccess)
            {
                throw new InvalidOperationException($"The test account \"{t.Person}\" could not be set up: {linked.Refusal!.Message}");
            }

            await dispatcher.DispatchPendingAsync(ct);
        }

        await SetBggUsernamesAsync(sp, bggUsernames, ct);

        var link = await sp.GetRequiredService<IClubLink>().GetTokenAsync(ct);
        return new SampleClub.Seeded(thisWeek.Id, link, organiser, organiser, thisWeeksPeople, []);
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
    /// The club's history as past nights (FR-052), through the same writer as the club import: each night is a
    /// closed night with its tables published and its people seated. A table names its game by BGG id; its host
    /// is the one named, or its first player. Idempotent: a date with a night keeps it and only gets tables it lacks.
    /// </summary>
    private static async Task WriteHistoryAsync(
        IServiceProvider sp, Data data, PersonId organiser, Func<string, Task<PersonId>> member,
        IReadOnlyDictionary<DayOfWeek, GameNightSeriesDto> seriesByDay, CancellationToken ct)
    {
        var club = data.Club;
        var find = sp.GetRequiredService<IFindAGame>();
        var games = new Dictionary<int, GameDto?>();
        var nights = new List<PastNightsHistory.Night>();
        foreach (var night in data.History ?? [])
        {
            var tables = new List<PastTable>();
            foreach (var t in night.Tables.Where(t => t.BggId is not null))
            {
                if (!games.TryGetValue(t.BggId!.Value, out var game))
                {
                    game = games[t.BggId.Value] = (await find.GetOrFetchAsync(t.BggId.Value, ct)).Value;
                }

                var players = new List<PersonId>();
                foreach (var p in t.Players.Where(p => p.Trim().Length > 0))
                {
                    players.Add(await member(p.Trim()));
                }

                PersonId? host = t.Host is { Length: > 0 } h ? await member(h.Trim()) : players.Count > 0 ? players[0] : null;
                if (game is null || host is not { } hostId)
                {
                    continue;
                }

                tables.Add(new PastTable(game.Id, hostId, game.MinPlayers, game.MaxPlayers, players.Where(p => p != hostId).Prepend(hostId).ToList()));
            }

            var series = seriesByDay.GetValueOrDefault(night.Date.DayOfWeek);
            nights.Add(new PastNightsHistory.Night(night.Date, tables, series?.Id, series?.Name));
        }

        var settings = await sp.GetRequiredService<IMembershipQueries>().GetClubSettingsAsync(ct);
        var zone = TimeZoneInfo.FindSystemTimeZoneById(settings.TimeZone);
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, zone).DateTime);
        await sp.GetRequiredService<PastNightsHistory>().WriteAsync(nights, club.Start, club.Close, club.Venue, today, organiser, false, ct);
        await sp.GetRequiredService<OutboxDispatcher>().DispatchPendingAsync(ct);
    }

    /// <summary>
    /// A club seeded before this seed wrote its history: the history's nights and tables it lacks are added,
    /// its people matched by name (anyone missing becomes a name-only member). Nothing already there changes.
    /// </summary>
    private static async Task TopUpHistoryAsync(IServiceProvider sp, Data data, CancellationToken ct)
    {
        if (data.History is not { Length: > 0 })
        {
            return;
        }

        var organisers = await sp.GetRequiredService<IMembershipQueries>().GetOrganisersAsync(ct);
        if (organisers.Count == 0)
        {
            return;
        }

        var organiser = organisers[0];
        var peopleQueries = sp.GetRequiredService<IPeopleQueries>();
        var known = new Dictionary<string, PersonId>(StringComparer.OrdinalIgnoreCase);
        foreach (var a in await peopleQueries.GetAccountsAsync(ct))
        {
            known.TryAdd(a.DisplayName.Trim(), a.Id);
        }

        foreach (var n in await peopleQueries.GetNameOnlyMembersAsync(ct))
        {
            known.TryAdd(n.DisplayName.Trim(), n.Id);
        }

        var dispatcher = sp.GetRequiredService<OutboxDispatcher>();
        async Task<PersonId> Member(string name)
        {
            if (!known.TryGetValue(name, out var id))
            {
                var added = await sp.GetRequiredService<IAddNameOnlyMember>().AddAsync(name, organiser, Channel.Proxy, ct);
                id = added.Value!.Id;
                await dispatcher.DispatchPendingAsync(ct);
                known[name] = id;
            }

            return id;
        }

        var seriesByDay = new Dictionary<DayOfWeek, GameNightSeriesDto>();
        foreach (var s in (await sp.GetRequiredService<IScheduleNights>().ListSeriesAsync(organiser, ct)).Value ?? [])
        {
            seriesByDay.TryAdd(s.Weekday, s);
        }

        await WriteHistoryAsync(sp, data, organiser, Member, seriesByDay, ct);
    }
}
