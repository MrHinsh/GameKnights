using System.Text.Json;
using System.Text.Json.Serialization;
using GameKnights.GameNights.Contracts;
using GameKnights.Library.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.People.Contracts;
using GameKnights.Seating.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel.Events;

namespace GameKnights.Api.Screens;

/// <summary>
/// The club import (contracts/club-import.md): brings a club data file into the running club, adding only
/// what is missing. It never changes or removes anything already there: accounts, sign-in identities,
/// roles, the club link, people, games and nights stay as they are. People are matched by display name
/// (ignoring case, spacing and accents) against everyone, account holders and merged names included; anyone
/// else becomes a name-only member.
/// Past nights are written straight as closed nights with their tables, so nobody is told and no phase
/// opens. The night in the file's current field gets the nominations, registrations and ballots of name-only people only.
/// Every addition is audited with the Import channel and the organiser who ran it. A dry run reads the
/// same way and changes nothing.
/// </summary>
public sealed class ClubImport(
    CurrentMember current,
    IMembershipQueries membership,
    IActAsImporter importer,
    IPeopleQueries people,
    IAddNameOnlyMember addName,
    IJoinTheClub join,
    IRecordGames recordGames,
    IFindAGame findGame,
    IRecordPastNights pastNights,
    PastNightsHistory history,
    IGameNightQueries nights,
    IScheduleGameNight schedule,
    IScheduleNights scheduling,
    IRegister register,
    ISelectionQueries selection,
    INominate nominate,
    IRankOfferedGames rank,
    IImportBggUsernames bggUsernames,
    IRecordPastSelection pastSelection,
    TimeProvider clock)
{
    public static readonly JsonSerializerOptions FileJson = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    /// <summary>
    /// Delivers what the import has raised so far, for a caller with no background dispatcher (the build-time seed,
    /// which runs before the app starts). Null in the running app, where the import waits for delivery instead.
    /// </summary>
    public Func<CancellationToken, Task>? Settle { get; set; }

    /// <summary>Read a club import file from its text; null when it is not one.</summary>
    public static ClubFile? Read(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<ClubFile>(json, FileJson);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// The newest file format this app writes and reads (T257). A file without one is format 1, from before formats
    /// were written, and is read as before; a newer file than this is refused rather than half read. Format 3 (#113) has a
    /// game's number, each choice in its own place and any game. Format 4 (#113, FR-027) says how heavy with any game.
    /// </summary>
    public const int CurrentFormatVersion = 4;

    // The file's shape (contracts/club-import.md); unknown properties are ignored. FormatVersion and ExportedAt (UTC)
    // are written by the export (T257).
    public sealed record ClubFile(
        ClubData? Club, string[]? Members, GameData[]? Games, NightData[]? History, CurrentData? Current,
        SeriesData[]? Series = null, OneOffData[]? OneOffs = null, Dictionary<string, string>? BggUsernames = null,
        int? FormatVersion = null, DateTimeOffset? ExportedAt = null, AppFeedbackData[]? AppFeedback = null);

    /// <summary>Feedback about the app (#113), by the giver's name; written by the export, not read by the import.</summary>
    public sealed record AppFeedbackData(string Person, string Question, string Moment, string Answer, bool MayContact, DateTimeOffset GivenAt);

    /// <summary>A weekly series; the file's past nights and the night in its current field, when on its weekday, are its nights.</summary>
    public sealed record SeriesData(string Name, DayOfWeek Weekday, TimeOnly Start, TimeOnly Close, string? Venue);

    /// <summary>A one-off night outside any series.</summary>
    public sealed record OneOffData(DateOnly Date, string? Name, TimeOnly Start, TimeOnly? Close, string? Venue);

    public sealed record ClubData(
        string Name, string Venue, DayOfWeek? MeetingDay, TimeOnly? Start, TimeOnly Close, string TimeZone, int Tables,
        int? AverageTableSize = null, string? SelectionMode = null, BordaData? Borda = null,
        int? MaxNominationsPerHost = null, int? MaxRanks = null,
        string? NightPresentation = null, bool? OfferNightPresentationChoice = null);

    public sealed record BordaData(decimal First, decimal Second, decimal Third, decimal Ok);

    public sealed record GameData(
        int BggId, string Name, string? ImageUrl, int MinPlayers, int MaxPlayers, int? BestPlayers, int PlayingTimeMinutes, decimal Weight, decimal BggRating);

    /// <summary>
    /// A past night; its start, close and venue, when given, are the night's own (the club's otherwise). Its nominations
    /// and ballots, when given, are what was offered and how people voted that night.
    /// </summary>
    public sealed record NightData(
        DateOnly Date, int? Attendees, int? Cancelled, TableData[]? Tables, TimeOnly? Start = null, TimeOnly? Close = null, string? Venue = null,
        PastNominationData[]? Nominations = null, BallotData[]? Ballots = null);

    /// <summary>A host's nominations on a past night, by BGG id; the first game is their preferred one.</summary>
    public sealed record PastNominationData(string Host, NominatedGame[]? Games);

    /// <summary>
    /// A nominated game: its BGG id and which of its host's games it is (#113, FR-019). In the file, <c>{ "bggId", "number" }</c>,
    /// or the id alone where it has no number (every file before format 3).
    /// </summary>
    [JsonConverter(typeof(NominatedGameJson))]
    public sealed record NominatedGame(int BggId, int? Number = null);

    private sealed class NominatedGameJson : JsonConverter<NominatedGame>
    {
        public override NominatedGame Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType == JsonTokenType.Number)
            {
                return new NominatedGame(reader.GetInt32());
            }

            using var game = JsonDocument.ParseValue(ref reader);
            var root = game.RootElement;
            return root.ValueKind == JsonValueKind.Object && root.TryGetProperty("bggId", out var id) && id.TryGetInt32(out var bgg)
                ? new NominatedGame(bgg, root.TryGetProperty("number", out var n) && n.ValueKind == JsonValueKind.Number && n.TryGetInt32(out var number) ? number : null)
                : throw new JsonException("A nominated game is a BGG id, or an object with a bggId and a number.");
        }

        public override void Write(Utf8JsonWriter writer, NominatedGame value, JsonSerializerOptions options)
        {
            if (value.Number is not { } number)
            {
                writer.WriteNumberValue(value.BggId);
                return;
            }

            writer.WriteStartObject();
            writer.WriteNumber("bggId", value.BggId);
            writer.WriteNumber("number", number);
            writer.WriteEndObject();
        }
    }

    public sealed record TableData(string? Game, int? BggId, string? Host, string[]? Players);

    /// <summary>
    /// The file's own night, in its current field: its hosts' nominations, ballots and everyone registered. Date and Start, when given, say which
    /// night it is; otherwise it is the next on the club's meeting day, at the club's start time.
    /// </summary>
    public sealed record CurrentData(
        string? Organiser, HostData[]? Hosts, BallotData[]? Ballots, DateOnly? Date = null, TimeOnly? Start = null, string[]? Registered = null);

    public sealed record HostData(string Name, NominatedGame[]? Games);

    /// <summary>
    /// A ballot by BGG id: Top holds each choice in its own place, null where a place is empty (#113, FR-018); AnyGame is true
    /// for any game in place of picks, and a ballot with both is reported and left out (FR-021). PreferredComplexity is how heavy
    /// ("Light", "Medium" or "Heavy"), with any game only: anything else is reported and that value alone left out (FR-027).
    /// </summary>
    public sealed record BallotData(string Voter, int?[]? Top, int[]? Happy, bool? AnyGame = null, string? PreferredComplexity = null)
    {
        internal bool HasPicks => (Top ?? []).Any(g => g is not null) || Happy is { Length: > 0 };

        internal bool HasBoth => AnyGame == true && HasPicks;
    }

    private sealed class Tally
    {
        public int Added;
        public int Skipped;
    }

    /// <summary>Read the file from the request body; null when it is not a club data file.</summary>
    public static ClubFile? Read(JsonElement body)
    {
        try
        {
            return body.Deserialize<ClubFile>(FileJson);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>The import is on the Admin pages, for system admins only (T193; NM-2, NM-3, NM-38): the signed-in
    /// system admin, organiser or not, or null for anyone else.</summary>
    public async Task<PersonId?> SystemAdminAsync(CancellationToken ct) =>
        await current.GetPersonIdAsync() is { } me && await membership.IsSystemAdminAsync(me, ct) ? me : null;

    public async Task<ApiResult<ImportSummaryView>> ImportAsync(ClubFile? file, bool dryRun, CancellationToken ct) =>
        await SystemAdminAsync(ct) is { } organiser
            ? await ImportAsync(organiser, file, dryRun, ct)
            : ApiResult<ImportSummaryView>.Fail("not-system-admin", "Only system admins can import club data.");

    /// <summary>The import run for an organiser named outright: the background run (<see cref="ImportRuns"/>) has no request to read them from.</summary>
    public async Task<ApiResult<ImportSummaryView>> ImportAsync(PersonId organiser, ClubFile? file, bool dryRun, CancellationToken ct)
    {
        // The system admin acts with an organiser's rights for this run only, so the modules take what it adds.
        if (!await importer.BeginAsync(organiser, ct))
        {
            return ApiResult<ImportSummaryView>.Fail("not-system-admin", "Only system admins can import club data.");
        }

        if (file?.Club is null)
        {
            return ApiResult<ImportSummaryView>.Fail("file-invalid", "That is not a club data file: it has no club.");
        }

        if (file.FormatVersion is > CurrentFormatVersion or < 1)
        {
            return ApiResult<ImportSummaryView>.Fail("file-format-unsupported",
                $"That file is format {file.FormatVersion}; this site reads formats 1 to {CurrentFormatVersion}. Update the site, or export the file again from a site of this version.");
        }

        var tallies = new Dictionary<string, Tally>();
        Tally T(string kind) => tallies.TryGetValue(kind, out var t) ? t : tallies[kind] = new Tally();
        var warnings = new List<string>();
        var dry = dryRun;

        // The file's club settings are never applied: the club's settings are changed in the app (Club defaults).
        var settings = await membership.GetClubSettingsAsync(ct);
        var club = file.Club;

        if (club.Borda is not null)
        {
            warnings.Add("The file's Borda weights are for reference only: club settings cannot change them, so the club's weights stay as they are.");
        }

        var clubMode = await selection.GetClubSelectionModeAsync(ct);
        if (!string.IsNullOrEmpty(club.SelectionMode) && !string.Equals(club.SelectionMode, clubMode, StringComparison.OrdinalIgnoreCase))
        {
            warnings.Add($"The file's selection mode {club.SelectionMode} is not applied; the club keeps {clubMode}.");
        }

        // People: everyone already known is reused; anyone else becomes a name-only member. Names are matched by
        // PersonNames.MatchKey: the database's own rule (spaces collapsed, case ignored) and accents ignored too, so a
        // name the club already holds, a merged name-only member's included, is never added again.
        var known = new Dictionary<string, (PersonId Id, bool NameOnly)>(StringComparer.Ordinal);
        foreach (var a in await people.GetAccountsAsync(ct))
        {
            known.TryAdd(PersonNames.MatchKey(a.DisplayName), (a.Id, false));
        }

        foreach (var n in await people.GetNameOnlyMembersAsync(ct))
        {
            known.TryAdd(PersonNames.MatchKey(n.DisplayName), (n.Id, true));
        }

        foreach (var m in await people.GetMergedNamesAsync(ct))
        {
            known.TryAdd(PersonNames.MatchKey(m.DisplayName), (m.Into, false));
        }

        var spellings = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        var names = (file.Members ?? [])
            .Concat((file.History ?? []).SelectMany(h => (h.Tables ?? []).SelectMany(t => (t.Players ?? []).Prepend(t.Host ?? ""))))
            .Concat((file.History ?? []).SelectMany(h => (h.Nominations ?? []).Select(n => n.Host).Concat((h.Ballots ?? []).Select(b => b.Voter))))
            .Concat((file.Current?.Hosts ?? []).Select(h => h.Name))
            .Concat((file.Current?.Ballots ?? []).Select(b => b.Voter))
            .Concat(file.Current?.Registered ?? [])
            .Append(file.Current?.Organiser ?? "")
            .Select(PersonNames.Clean)
            .Where(n => n.Length > 0)
            .ToList();
        foreach (var name in names)
        {
            (spellings.TryGetValue(PersonNames.MatchKey(name), out var s) ? s : spellings[PersonNames.MatchKey(name)] = new(StringComparer.Ordinal)).Add(name);
        }

        // Two spellings of one name in the file (case, spacing or accents) are one person, under the first spelling.
        var alike = spellings.Values.Count(v => v.Count > 1);
        if (alike > 0)
        {
            warnings.Add($"{alike} names appear in the file in more than one spelling (case, spacing or accents); each is taken as one person.");
        }

        foreach (var name in names.DistinctBy(PersonNames.MatchKey))
        {
            var key = PersonNames.MatchKey(name);
            if (known.ContainsKey(key))
            {
                T("Members").Skipped++;
                continue;
            }

            if (dry)
            {
                known[key] = (PersonId.New(), true);
            }
            else
            {
                var added = await addName.AddAsync(name, organiser, Channel.Import, ct);
                if (!added.IsSuccess)
                {
                    warnings.Add($"Could not add {name}: {added.Refusal!.Message}");
                    continue;
                }

                // Membership follows the added event; join now so the person can host and register straight away.
                await join.JoinAsync(added.Value!.Id, ct);
                known[key] = (added.Value!.Id, true);
            }

            T("Members").Added++;
        }

        PersonId? Who(string? name) => name is not null && known.TryGetValue(PersonNames.MatchKey(name), out var p) ? p.Id : null;
        bool IsNameOnly(PersonId id) => known.Values.Any(v => v.Id == id && v.NameOnly);

        await ImportBggUsernamesAsync(file, organiser, dry, Who, T, warnings, ct);

        // Games: from the details the file carries, without calling BGG; any other id the file uses is looked up.
        var games = new Dictionary<int, GameDto>();
        foreach (var g in (file.Games ?? []).DistinctBy(g => g.BggId))
        {
            if (await recordGames.FindAsync(g.BggId, ct) is { } cached)
            {
                games[g.BggId] = cached;
                T("Games").Skipped++;
                continue;
            }

            var data = new GameReferenceData(g.BggId, g.Name, g.ImageUrl, g.MinPlayers, g.MaxPlayers, g.BestPlayers, g.PlayingTimeMinutes, g.Weight, g.BggRating);
            games[g.BggId] = dry
                ? new GameDto(GameId.New(), g.BggId, g.Name, g.ImageUrl, g.MinPlayers, g.MaxPlayers, g.BestPlayers, g.PlayingTimeMinutes, g.Weight, g.BggRating)
                : (await recordGames.AddAsync(data, organiser, ct)).Game;
            T("Games").Added++;
        }

        var used = (file.History ?? []).SelectMany(h => h.Tables ?? []).Select(t => t.BggId).OfType<int>()
            .Concat((file.Current?.Hosts ?? []).SelectMany(h => h.Games ?? []).Select(g => g.BggId))
            .Concat((file.History ?? []).SelectMany(h => (h.Nominations ?? []).SelectMany(n => n.Games ?? []).Select(g => g.BggId)))
            .Distinct()
            .Where(id => !games.ContainsKey(id))
            .ToList();
        foreach (var id in used)
        {
            if (await recordGames.FindAsync(id, ct) is { } cached)
            {
                games[id] = cached;
                T("Games").Skipped++;
            }
            else if (dry)
            {
                warnings.Add($"BGG id {id} is not in the file's games: the import will look it up on BoardGameGeek.");
            }
            else if (await findGame.GetOrFetchAsync(id, ct) is { IsSuccess: true } fetched)
            {
                games[id] = fetched.Value!;
                T("Games").Added++;
            }
            else
            {
                warnings.Add($"BGG id {id} is not in the file's games and BoardGameGeek did not give it; its tables and nominations are left out.");
            }
        }

        var zone = TimeZoneInfo.FindSystemTimeZoneById(settings.TimeZone);
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(), zone).DateTime);

        await SettleAsync(dry, ct);
        var seriesByDay = await ImportSeriesAsync(file, today, organiser, dry, T, warnings, ct);
        await SettleAsync(dry, ct);
        await ImportHistoryAsync(file, settings, today, organiser, dry, Who, games, seriesByDay, T, warnings, ct);
        await SettleAsync(dry, ct);
        await ImportPastSelectionAsync(file, today, organiser, dry, Who, games, T, warnings, ct);
        await SettleAsync(dry, ct);

        // The one-off nights first: the file's night may be one of them, and only its own entry says its name, venue and closing time.
        await ImportOneOffsAsync(file, today, organiser, dry, T, warnings, ct);
        await SettleAsync(dry, ct);

        Guid? fileNightId = null;
        DateOnly? fileNightDate = null;
        if (file.Current is { } week)
        {
            // A dry run adds nothing, so the file's night is not there to be found when one of its one-offs would have made it.
            var oneOffs = dry ? (file.OneOffs ?? []).Select(o => o.Date).Where(d => d >= today).ToHashSet() : [];
            (fileNightId, fileNightDate) = await ImportCurrentAsync(week, club, settings, today, organiser, dry, oneOffs, Who, IsNameOnly, games, seriesByDay, T, warnings, ct);
            await SettleAsync(dry, ct);
        }

        var order = new[] { "Members", "BGG usernames", "Games", "Series", "Past nights", "Past tables", "Past nominations", "Past ballots", "This week's night", "One-off nights", "Nominations", "Registrations", "Ballots" };
        var counts = order.Where(tallies.ContainsKey).Select(k => new ImportCountView(k, tallies[k].Added, tallies[k].Skipped)).ToList();
        return ApiResult<ImportSummaryView>.Success(new ImportSummaryView(dry, counts, warnings, fileNightId, fileNightDate));
    }

    private async Task SettleAsync(bool dry, CancellationToken ct)
    {
        if (!dry && Settle is not null)
        {
            await Settle(ct);
        }
    }

    /// <summary>
    /// The file's BoardGameGeek usernames, by member name: each is set as on My account, queuing the member's collection
    /// sync. A member who already has one keeps it. No username is ever shown back: warnings give counts only.
    /// </summary>
    private async Task ImportBggUsernamesAsync(
        ClubFile file, PersonId organiser, bool dry, Func<string?, PersonId?> who, Func<string, Tally> t, List<string> warnings, CancellationToken ct)
    {
        var nobody = 0;
        var refused = 0;
        foreach (var (name, username) in file.BggUsernames ?? [])
        {
            if (string.IsNullOrWhiteSpace(username))
            {
                continue;
            }

            if (who(name) is not { } person)
            {
                nobody++;
                continue;
            }

            var set = await bggUsernames.ImportAsync(person, username, organiser, dry, ct);
            if (!set.IsSuccess)
            {
                refused++;
            }
            else if (set.Value)
            {
                t("BGG usernames").Added++;
            }
            else
            {
                t("BGG usernames").Skipped++;
            }
        }

        if (nobody > 0)
        {
            warnings.Add($"{nobody} BGG usernames name nobody in the club; left out.");
        }

        if (refused > 0)
        {
            warnings.Add($"{refused} BGG usernames are not valid BoardGameGeek usernames; left out.");
        }
    }

    /// <summary>
    /// The file's weekly series, by weekday; a series already in the club (same name, ignoring case) is kept as it is.
    /// A new series starts on the first of the file's nights on its weekday, and opens its next night straight away.
    /// </summary>
    private async Task<Dictionary<DayOfWeek, (Guid Id, string Name)>> ImportSeriesAsync(
        ClubFile file, DateOnly today, PersonId organiser, bool dry, Func<string, Tally> t, List<string> warnings, CancellationToken ct)
    {
        var byDay = new Dictionary<DayOfWeek, (Guid Id, string Name)>();
        if (file.Series is not { Length: > 0 } wanted)
        {
            return byDay;
        }

        var existing = await nights.GetAllSeriesAsync(ct);
        foreach (var s in wanted)
        {
            if (existing.FirstOrDefault(e => string.Equals(e.Name, s.Name.Trim(), StringComparison.OrdinalIgnoreCase)) is { } kept)
            {
                byDay.TryAdd(kept.Weekday, (kept.Id, kept.Name));
                t("Series").Skipped++;
                continue;
            }

            var first = (file.History ?? []).Select(n => n.Date).Where(d => d.DayOfWeek == s.Weekday).DefaultIfEmpty(today).Min();
            while (first.DayOfWeek != s.Weekday)
            {
                first = first.AddDays(1);
            }

            if (dry)
            {
                byDay.TryAdd(s.Weekday, (Guid.NewGuid(), s.Name));
                t("Series").Added++;
                continue;
            }

            var created = await scheduling.CreateSeriesAsync(
                new SeriesRequest(s.Name, s.Weekday, 1, s.Start, s.Close, s.Venue, null, first, null, null), organiser, ct);
            if (!created.IsSuccess)
            {
                warnings.Add($"The series {s.Name} could not be created: {created.Refusal!.Message}");
                continue;
            }

            byDay.TryAdd(s.Weekday, (created.Value!.Id, created.Value.Name));
            t("Series").Added++;
        }

        return byDay;
    }

    /// <summary>The file's one-off nights; one in the past, or on a date that already has a night, is left out.</summary>
    private async Task ImportOneOffsAsync(
        ClubFile file, DateOnly today, PersonId organiser, bool dry, Func<string, Tally> t, List<string> warnings, CancellationToken ct)
    {
        foreach (var o in file.OneOffs ?? [])
        {
            if (o.Date < today)
            {
                warnings.Add($"The one-off night on {o.Date:yyyy-MM-dd} is in the past; left out.");
                continue;
            }

            if ((await pastNights.GetOnDateAsync(o.Date, ct)).Any(n => n.Status != GameNightStatusDto.Cancelled))
            {
                t("One-off nights").Skipped++;
                continue;
            }

            if (!dry)
            {
                var created = await scheduling.CreateOneOffAsync(new OneOffNightRequest(o.Date, o.Start, o.Close, o.Name, o.Venue, null), organiser, ct);
                if (!created.IsSuccess)
                {
                    warnings.Add($"The one-off night on {o.Date:yyyy-MM-dd} could not be created: {created.Refusal!.Message}");
                    continue;
                }
            }

            t("One-off nights").Added++;
        }
    }

    /// <summary>The dates a kind of table was left out on, each once, with how many when more than one.</summary>
    private static string OnDates(IEnumerable<DateOnly> dates) =>
        string.Join(", ", dates.GroupBy(d => d).OrderBy(g => g.Key).Select(g => g.Count() > 1 ? $"{g.Key:yyyy-MM-dd} ({g.Count()})" : $"{g.Key:yyyy-MM-dd}"));

    private async Task ImportHistoryAsync(
        ClubFile file, ClubSettingsDto settings, DateOnly today, PersonId organiser, bool dry,
        Func<string?, PersonId?> who, Dictionary<int, GameDto> games, Dictionary<DayOfWeek, (Guid Id, string Name)> seriesByDay, Func<string, Tally> t, List<string> warnings, CancellationToken ct)
    {
        var noGame = new List<DateOnly>();
        var noHost = new List<DateOnly>();
        var empty = new List<DateOnly>();
        var counted = 0;
        var nights = new List<PastNightsHistory.Night>();
        foreach (var night in (file.History ?? []).OrderBy(n => n.Date))
        {
            if (night.Attendees is not null || night.Cancelled is not null)
            {
                counted++;
            }

            var tables = new List<PastTable>();
            foreach (var table in night.Tables ?? [])
            {
                if (table.BggId is not { } bgg || !games.TryGetValue(bgg, out var game))
                {
                    noGame.Add(night.Date);
                    continue;
                }

                if (string.IsNullOrWhiteSpace(table.Host) && (table.Players ?? []).All(string.IsNullOrWhiteSpace))
                {
                    empty.Add(night.Date);
                    continue;
                }

                var players = (table.Players ?? []).Select(who).OfType<PersonId>().ToList();
                if ((who(table.Host) ?? (players.Count > 0 ? players[0] : null)) is not { } host)
                {
                    noHost.Add(night.Date);
                    continue;
                }

                tables.Add(new PastTable(game.Id, host, game.MinPlayers, game.MaxPlayers, players.Where(p => p != host).Prepend(host).ToList()));
            }

            var inSeries = seriesByDay.TryGetValue(night.Date.DayOfWeek, out var series);
            var start = night.Start ?? file.Club!.Start ?? settings.StartTime
                ?? (file.Series ?? []).FirstOrDefault(s => s.Weekday == night.Date.DayOfWeek)?.Start;
            if (start is not { } nightStart)
            {
                warnings.Add($"{night.Date:yyyy-MM-dd} has no start time (not in the file, the club or a series on its weekday); left out.");
                continue;
            }

            nights.Add(new PastNightsHistory.Night(night.Date, tables, inSeries ? series.Id : null, inSeries ? series.Name : null,
                nightStart, night.Close, night.Venue));
        }

        // Idempotent: a date that has a night keeps it, and gets the file's tables only when it has none published.
        var outcome = await history.WriteAsync(nights, settings.ClosingTime, settings.Venue, today, organiser, dry, ct);
        t("Past nights").Added += outcome.NightsAdded;
        t("Past nights").Skipped += outcome.NightsSkipped;
        if (outcome.TablesAdded + outcome.TablesSkipped > 0)
        {
            t("Past tables").Added += outcome.TablesAdded;
            t("Past tables").Skipped += outcome.TablesSkipped;
        }

        warnings.AddRange(outcome.Warnings);

        if (noGame.Count > 0)
        {
            warnings.Add($"{noGame.Count} past tables have no BGG game (for example \"Random Games\") and were left out, on {OnDates(noGame)}.");
        }

        if (empty.Count > 0)
        {
            warnings.Add($"{empty.Count} past tables in the file have a game but no host and no players, so there is nobody to record; left out, on {OnDates(empty)}.");
        }

        if (noHost.Count > 0)
        {
            warnings.Add($"{noHost.Count} past tables name a host and players none of whom could be added to the club; left out, on {OnDates(noHost)}.");
        }

        if (counted > 0)
        {
            warnings.Add($"{counted} past nights carry participant and cancellation counts; the app has nowhere to keep those counts, so only who sat at each table is recorded.");
        }
    }

    /// <summary>
    /// Each past night's nominations and ballots, written to the night the history step recorded or kept, so the stats
    /// count them as they count any night's offers and votes. Only what is missing is added; a dry run counts a night
    /// not there yet as all new. A ballot keeps only the games nominated that night.
    /// </summary>
    private async Task ImportPastSelectionAsync(
        ClubFile file, DateOnly today, PersonId organiser, bool dry,
        Func<string?, PersonId?> who, Dictionary<int, GameDto> games, Func<string, Tally> t, List<string> warnings, CancellationToken ct)
    {
        var unknownGames = 0;
        var nobody = 0;
        foreach (var night in (file.History ?? []).Where(n => n.Date < today && (n.Nominations is { Length: > 0 } || n.Ballots is { Length: > 0 })).OrderBy(n => n.Date))
        {
            var nominations = new List<PastNomination>();
            foreach (var n in night.Nominations ?? [])
            {
                if (who(n.Host) is not { } host)
                {
                    nobody++;
                    continue;
                }

                foreach (var offered in n.Games ?? [])
                {
                    if (games.TryGetValue(offered.BggId, out var g))
                    {
                        nominations.Add(new PastNomination(host, g.Id, g.MinPlayers, g.MaxPlayers, offered.Number));
                    }
                    else
                    {
                        unknownGames++;
                    }
                }
            }

            List<GameId> Ids(int[]? bgg) => [.. (bgg ?? []).Where(games.ContainsKey).Select(b => games[b].Id).Distinct()];
            var ballots = new List<PastBallot>();
            foreach (var b in night.Ballots ?? [])
            {
                if (b.HasBoth)
                {
                    warnings.Add(BothWarning(b.Voter, night.Date));
                    continue;
                }

                if (!b.HasPicks && b.AnyGame != true)
                {
                    continue;
                }

                if (who(b.Voter) is not { } voter)
                {
                    nobody++;
                    continue;
                }

                ballots.Add(new PastBallot(voter, Places(b.Top, games, _ => true), Ids(b.Happy), b.AnyGame == true, HowHeavy(b, night.Date, warnings)));
            }

            var kept = (await pastNights.GetOnDateAsync(night.Date, ct)).FirstOrDefault(n => n.Status != GameNightStatusDto.Cancelled);
            if (kept is null)
            {
                if (dry)
                {
                    t("Past nominations").Added += nominations.DistinctBy(n => (n.Host, n.GameId)).Count();
                    t("Past ballots").Added += ballots.DistinctBy(b => b.Voter).Count(b => b.AnyGame || b.Happy.Count > 0 || b.Top.Any(g => g.Value != Guid.Empty));
                }
                else
                {
                    warnings.Add($"{night.Date:yyyy-MM-dd} has no night to hold its nominations and ballots; left out.");
                }

                continue;
            }

            var recorded = await pastSelection.RecordAsync(kept.Id, nominations, ballots, organiser, dry, ct);
            if (!recorded.IsSuccess)
            {
                warnings.Add($"The nominations and ballots of {night.Date:yyyy-MM-dd} were left out: {recorded.Refusal!.Message}");
                continue;
            }

            t("Past nominations").Added += recorded.Value!.NominationsAdded;
            t("Past nominations").Skipped += recorded.Value.NominationsSkipped;
            t("Past ballots").Added += recorded.Value.BallotsAdded;
            t("Past ballots").Skipped += recorded.Value.BallotsSkipped;
        }

        if (unknownGames > 0)
        {
            warnings.Add($"{unknownGames} past nominations name a BGG id with no game; left out.");
        }

        if (nobody > 0)
        {
            warnings.Add($"{nobody} past nominations or ballots name nobody who could be added to the club; left out.");
        }
    }

    /// <summary>A ballot's games, each in its own place: a place whose game isn't known, isn't wanted or is there twice is left empty.</summary>
    private static List<GameId> Places(int?[]? top, Dictionary<int, GameDto> games, Func<GameId, bool> wanted)
    {
        var places = new List<GameId>();
        foreach (var bgg in top ?? [])
        {
            places.Add(bgg is { } id && games.TryGetValue(id, out var g) && wanted(g.Id) && !places.Contains(g.Id) ? g.Id : new GameId(Guid.Empty));
        }

        return places;
    }

    private static string BothWarning(string voter, DateOnly date) =>
        $"{voter}'s ballot for {date:yyyy-MM-dd} holds both any game and picks, so it was left out: someone has one or the other.";

    /// <summary>How heavy a ballot on any game says (FR-027); none, with a warning, for a value it can't hold.</summary>
    private static PreferredComplexity? HowHeavy(BallotData ballot, DateOnly date, List<string> warnings)
    {
        var (heavy, unknown) = PreferredComplexities.Read(ballot.PreferredComplexity);
        if (unknown is null && (heavy is null || ballot.AnyGame == true))
        {
            return heavy;
        }

        warnings.Add($"{ballot.Voter}'s ballot for {date:yyyy-MM-dd} says how heavy ({ballot.PreferredComplexity}), but {(unknown is null ? "not any game" : "that is not Light, Medium or Heavy")}, so that was left out; the rest of the ballot was kept.");
        return null;
    }

    private async Task<(Guid?, DateOnly?)> ImportCurrentAsync(
        CurrentData week, ClubData club, ClubSettingsDto settings, DateOnly today, PersonId organiser, bool dry, HashSet<DateOnly> addedAsOneOffs,
        Func<string?, PersonId?> who, Func<PersonId, bool> isNameOnly, Dictionary<int, GameDto> games,
        Dictionary<DayOfWeek, (Guid Id, string Name)> seriesByDay, Func<string, Tally> t,
        List<string> warnings, CancellationToken ct)
    {
        // The night the file names (an export does), or else the next on the file's meeting day.
        DateOnly date;
        if (week.Date is { } named)
        {
            date = named;
        }
        else if (club.MeetingDay is { } day)
        {
            date = today;
            while (date.DayOfWeek != day)
            {
                date = date.AddDays(1);
            }
        }
        else
        {
            warnings.Add("The file's active night has no date and the club no meeting day, so its nominations, registrations and ballots were left out.");
            return (null, null);
        }

        var existing = (await pastNights.GetOnDateAsync(date, ct)).FirstOrDefault(n => n.Status != GameNightStatusDto.Cancelled);
        GameNightId? nightId = existing?.Id;
        if (existing is not null || addedAsOneOffs.Contains(date))
        {
            t("This week's night").Skipped++;
        }
        else if ((week.Start ?? club.Start ?? settings.StartTime) is not { } start)
        {
            warnings.Add($"This week's night ({date:yyyy-MM-dd}) has no start time in the file or the club, so it was not created.");
            return (null, date);
        }
        else
        {
            t("This week's night").Added++;
            if (!dry)
            {
                var scheduled = await schedule.ScheduleAsync(
                    new ScheduleGameNight(date, start, settings.ClosingTime, settings.Venue, settings.Tables, null,
                        seriesByDay.TryGetValue(date.DayOfWeek, out var series) ? series.Id : null, series.Name), organiser, ct);
                if (!scheduled.IsSuccess)
                {
                    warnings.Add($"This week's night ({date:yyyy-MM-dd}) could not be created: {scheduled.Refusal!.Message}");
                    return (null, date);
                }

                nightId = scheduled.Value!.Id;
            }
        }

        // Selection sets up the night's phases as the night's opening is delivered (a series created by this import may have just opened it).
        for (var i = 0; !dry && nightId is { } opening && i < 80 && (await selection.GetPhasesAsync(opening, ct)).Count == 0; i++)
        {
            if (Settle is not null)
            {
                await Settle(ct);
                continue;
            }

            await Task.Delay(250, ct);
        }

        var accountsLeftOut = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        PersonId? NameOnly(string name)
        {
            if (who(name) is not { } id)
            {
                return null;
            }

            if (!isNameOnly(id))
            {
                accountsLeftOut.Add(name);
                return null;
            }

            return id;
        }

        // On a dry run a night that does not exist yet has nothing in it.
        var offered = nightId is { } n0 ? await selection.GetOfferedGamesAsync(n0, ct) : [];
        var phases = nightId is { } n1 ? await selection.GetPhasesAsync(n1, ct) : [];
        // The nominations phase, by the purpose the night's mode gives it.
        var hostCallOpen = (dry && existing is null) || phases.Any(p => p.Purpose == PhasePurpose.HostCall && p.State == PhaseStateDto.Open);
        var registered = nightId is { } n2 ? (await nights.GetRegistrationsAsync(n2, ct)).Select(r => r.PersonId).ToHashSet() : [];

        // Nominations, the first game the host's preferred one.
        var willOffer = offered.Select(o => o.GameId).ToHashSet();
        var hostCallClosedSkips = 0;
        foreach (var host in week.Hosts ?? [])
        {
            if (NameOnly(host.Name) is not { } hostId)
            {
                continue;
            }

            var gamesOfHost = (host.Games ?? []).Where(g => games.ContainsKey(g.BggId)).ToList();
            var hasAny = offered.Any(o => o.Hosts.Any(h => h.Host == hostId));
            // An import only adds: a number in use, or beyond what this club allows, is left to be the lowest free one, so no game is replaced.
            var used = offered.SelectMany(o => o.Hosts).Where(h => h.Host == hostId).Select(h => h.Number).ToHashSet();
            foreach (var (nominatedGame, i) in gamesOfHost.Select((g, i) => (g, i)))
            {
                var game = games[nominatedGame.BggId];
                var number = nominatedGame.Number is { } n4 && n4 >= 1 && n4 <= settings.MaxNominationsPerHost && !used.Contains(n4) ? n4 : (int?)null;
                if (offered.Any(o => o.GameId == game.Id && o.Hosts.Any(h => h.Host == hostId)))
                {
                    t("Nominations").Skipped++;
                    continue;
                }

                if (!hostCallOpen)
                {
                    hostCallClosedSkips++;
                    continue;
                }

                if (!dry)
                {
                    var nominated = await nominate.NominateAsync(new NominateRequest(nightId!.Value, game.Id, i == 0 && !hasAny, null, null, number), hostId, organiser, Channel.Import, ct);
                    if (!nominated.IsSuccess)
                    {
                        warnings.Add($"{host.Name} could not nominate {game.Name}: {nominated.Refusal!.Message}");
                        continue;
                    }

                    used.Add(nominated.Value!.Number);
                }

                willOffer.Add(game.Id);
                t("Nominations").Added++;
            }
        }

        if (hostCallClosedSkips > 0)
        {
            warnings.Add($"The host call for {date:yyyy-MM-dd} is not open, so {hostCallClosedSkips} nominations were left out (the night's phases are not changed by an import).");
        }

        // Registrations: hosts and everyone with a ballot, an empty ballot included.
        var comers = (week.Hosts ?? []).Select(h => h.Name).Concat((week.Ballots ?? []).Select(b => b.Voter)).Concat(week.Registered ?? [])
            .DistinctBy(PersonNames.MatchKey).ToList();
        foreach (var name in comers)
        {
            if (NameOnly(name) is not { } id)
            {
                continue;
            }

            if (registered.Contains(id))
            {
                t("Registrations").Skipped++;
                continue;
            }

            if (!dry)
            {
                var r = await register.RegisterAsync(nightId!.Value, id, organiser, Channel.Import, ct);
                if (!r.IsSuccess)
                {
                    warnings.Add($"{name} could not be registered: {r.Refusal!.Message}");
                    continue;
                }
            }

            registered.Add(id);
            t("Registrations").Added++;
        }

        // Ballots: only ids offered this week count; an empty ballot is someone who came without voting.
        foreach (var ballot in week.Ballots ?? [])
        {
            if (ballot.HasBoth)
            {
                warnings.Add(BothWarning(ballot.Voter, date));
                continue;
            }

            var anyGame = ballot.AnyGame == true;
            if ((!ballot.HasPicks && !anyGame) || NameOnly(ballot.Voter) is not { } id)
            {
                continue;
            }

            // A host's default of their own nominations (FR-016a) is not a cast ballot: the file's ballot replaces it.
            if (nightId is { } n3 && await selection.GetBallotAsync(n3, id, ct) is { IsDefault: false })
            {
                t("Ballots").Skipped++;
                continue;
            }

            List<GameId> Ids(int[]? bgg) => [.. (bgg ?? []).Where(games.ContainsKey).Select(b => games[b].Id).Where(willOffer.Contains).Distinct()];
            var top = Places(ballot.Top, games, willOffer.Contains);
            var happy = Ids(ballot.Happy).Where(g => !top.Contains(g)).ToList();
            if (!anyGame && happy.Count == 0 && top.All(g => g.Value == Guid.Empty))
            {
                continue;
            }

            var heavy = HowHeavy(ballot, date, warnings);
            if (!dry)
            {
                var cast = await rank.CastAsync(nightId!.Value, id, top, happy, [], organiser, Channel.Import, ct, anyGame: anyGame, preferredComplexity: heavy);
                if (!cast.IsSuccess)
                {
                    warnings.Add($"{ballot.Voter}'s ballot was left out: {cast.Refusal!.Message}");
                    continue;
                }
            }

            t("Ballots").Added++;
        }

        if (accountsLeftOut.Count > 0)
        {
            warnings.Add($"This week's nominations, registrations and ballots of account holders are theirs to make, so they were left out: {string.Join(", ", accountsLeftOut.Order())}.");
        }

        return (nightId?.Value, date);
    }
}
