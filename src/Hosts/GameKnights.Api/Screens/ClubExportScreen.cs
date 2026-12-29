using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using GameKnights.Api.Auth;
using GameKnights.Api.Client.Screens;
using GameKnights.GameNights.Contracts;
using GameKnights.Library.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.People.Contracts;
using GameKnights.Seating.Contracts;
using GameKnights.SharedKernel;
using static GameKnights.Api.Screens.ClubImport;

namespace GameKnights.Api.Screens;

/// <summary>
/// The club export (FR-053, T194; board 28): the whole club's data as one JSON file in the shape of
/// contracts/club-import.md, so the import reads what the export writes. The club's settings, everyone by
/// name, every game in its library, each past night with its published tables, its running series, its other nights
/// to come and, in current, one night's nominations, registrations and ballots. System admins only, organisers or not (NM-38); each download is audited.
/// </summary>
public sealed class ClubExportScreen(
    CurrentMember current,
    IMembershipQueries membership,
    IRecordClubExport record,
    IPeopleQueries people,
    IGameNightQueries nights,
    ISeatingQueries seating,
    IGameQueries games,
    IListClubGames library,
    GameKnights.Selection.Contracts.ISelectionQueries selection,
    IAppFeedbackQueries feedback,
    TimeProvider clock)
{
    private static readonly JsonSerializerOptions Json = new(FileJson)
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new HourMinute() },
    };

    public async Task<ApiResult<ClubExportSummaryView>> GetSummaryAsync(CancellationToken ct)
    {
        if (await AdminAsync(ct) is not { } me)
        {
            return ApiResult<ClubExportSummaryView>.Fail("not-system-admin", "Only system admins can export the club's data.");
        }

        // What the file will hold, counted in the database; the file itself is built only when it is downloaded.
        var club = await membership.GetClubSettingsAsync(ct);
        return ApiResult<ClubExportSummaryView>.Success(new ClubExportSummaryView(
            FileName(club.Name, ExportedAt()), await people.CountPeopleAsync(ct), await nights.CountNightsAsync(ct), await nights.CountSeriesAsync(ct),
            await games.CountGamesAsync(ct)));
    }

    /// <summary>Now in UTC, to the second (T257): the name says when, so two exports a day never share one.</summary>
    private DateTimeOffset ExportedAt()
    {
        var now = clock.GetUtcNow().UtcDateTime;
        return new DateTimeOffset(now.Ticks - (now.Ticks % TimeSpan.TicksPerSecond), TimeSpan.Zero);
    }

    private static string FileName(string club, DateTimeOffset at) =>
        $"{Slug(club)}-{at.UtcDateTime.ToString("yyyy-MM-dd-HHmmss", CultureInfo.InvariantCulture)}Z.json";

    /// <summary>The file and its name; the download is recorded in the audit trail.</summary>
    public async Task<ApiResult<(string FileName, string Json)>> ExportAsync(CancellationToken ct)
    {
        if (await AdminAsync(ct) is not { } me)
        {
            return ApiResult<(string, string)>.Fail("not-system-admin", "Only system admins can export the club's data.");
        }

        var (file, name) = await BuildAsync(ct);
        var recorded = await record.RecordAsync(me, name, ct);
        return recorded.IsSuccess
            ? ApiResult<(string, string)>.Success((name, ToJson(file)))
            : ApiResult<(string, string)>.Fail(recorded.Refusal!);
    }

    /// <summary>The file as it is downloaded: indented JSON, times as HH:mm, empty values left out.</summary>
    public static string ToJson(ClubFile file) => JsonSerializer.Serialize(file, Json);

    private async Task<PersonId?> AdminAsync(CancellationToken ct) =>
        await current.GetPersonIdAsync() is { } me && await membership.IsSystemAdminAsync(me, ct) ? me : null;

    /// <summary>
    /// The whole club as the import reads it (FR-053): settings as they are (an unset meeting day or start time stays
    /// unset), everyone, every game in the library whether played or not, each past night with its own times and
    /// published tables, the running series, the nights to come that are in none of them, and, in current, one night's
    /// nominations, registrations and ballots.
    /// </summary>
    public async Task<(ClubFile File, string Name)> BuildAsync(CancellationToken ct)
    {
        var s = await membership.GetClubSettingsAsync(ct);
        // The mode is Selection's and the points Seating's (#117); the rest Membership's.
        var points = (await seating.GetClubTableBuildingDefaultsAsync(ct)).Points;
        var club = new ClubData(
            s.Name, s.Venue, s.MeetingDay, s.StartTime, s.ClosingTime, s.TimeZone, s.Tables ?? 0,
            s.AverageTableSize, await selection.GetClubSelectionModeAsync(ct), new BordaData(points.First, points.Second, points.Third, points.Ok),
            s.MaxNominationsPerHost, s.MaxRanks, NightPresentationName.Of(s.NightPresentation), s.OfferNightPresentationChoice);

        var everyone = (await people.GetAccountsAsync(ct)).Concat(await people.GetNameOnlyMembersAsync(ct)).ToList();
        var names = everyone.ToDictionary(p => p.Id, p => p.DisplayName);
        string? Name(PersonId id) => names.TryGetValue(id, out var name) ? name : null;

        var known = (await library.GetAllAsync(ct)).ToDictionary(g => g.Id);
        var history = new List<(GameNightDto Night, IReadOnlyList<TableDto> Tables, IReadOnlyList<GameKnights.Selection.Contracts.OfferedGameDto> Offered, IReadOnlyList<GameKnights.Selection.Contracts.BallotDto> Ballots)>();
        var held = (await nights.GetPastAsync(ct)).Where(n => n.Status != GameNightStatusDto.Cancelled).OrderBy(n => n.Date).ToList();
        var heldIds = held.Select(n => n.Id).ToList();
        var published = await seating.GetPublishedAsync(heldIds, ct);
        var offeredThen = await selection.GetOfferedGamesAsync(heldIds, ct);
        var ballotsThen = await selection.GetBallotsAsync(heldIds, ct);
        foreach (var n in held)
        {
            // A host's untouched default ballot is not a vote (FR-016a), so only cast ballots go in the file.
            history.Add((n, published.GetValueOrDefault(n.Id, []), offeredThen[n.Id], [.. ballotsThen[n.Id].Where(b => !b.IsDefault)]));
        }

        var current = await CurrentAsync(Name, known, ct);

        // Games a night used that the library list missed (none expected) are read one by one.
        var used = history.SelectMany(h => h.Tables.Select(t => t.GameId).Concat(h.Offered.Select(o => o.GameId)).Concat(h.Ballots.SelectMany(b => b.Ranks.Concat(b.Ok))))
            .Concat(current.Games).Where(id => !known.ContainsKey(id)).Distinct().ToList();
        foreach (var (id, game) in await games.GetManyAsync(used, ct))
        {
            known[id] = game;
        }

        int? Bgg(GameId id) => known.TryGetValue(id, out var g) ? g.BggId : null;
        var nightData = history.Select(h => new NightData(h.Night.Date, null, null, [.. h.Tables.OrderBy(t => t.TableNo).Select(t => new TableData(
            known.TryGetValue(t.GameId, out var g) ? g.Name : null, Bgg(t.GameId),
            Name(t.Host), [.. t.Seats.Select(Name).OfType<string>()]))],
            h.Night.StartTime, h.Night.ClosingTime, h.Night.Venue,
            PastNominations(h.Offered, Name, Bgg), PastBallots(h.Ballots, Name, Bgg))).ToArray();

        // An ended series is left out, so a night of it still to come (someone has signed up) goes in as a night of its own.
        var running = (await nights.GetAllSeriesAsync(ct)).Where(x => !x.Ended).ToList();
        var seriesData = running.Select(x => new SeriesData(x.Name, x.Weekday, x.StartTime, x.ClosingTime, x.Venue)).ToArray();
        var oneOffs = (await nights.GetUpcomingAsync(ct)).Where(n => running.All(x => x.Id != n.SeriesId) && n.Status != GameNightStatusDto.Cancelled)
            .Select(n => new OneOffData(n.Date, n.Name, n.StartTime, n.ClosingTime, n.Venue)).ToArray();

        var gameData = known.Values.Where(g => g.BggId is not null).DistinctBy(g => g.BggId).OrderBy(g => g.Name, StringComparer.OrdinalIgnoreCase)
            .Select(g => new GameData(g.BggId!.Value, g.Name, g.ImageUrl, g.MinPlayers, g.MaxPlayers, g.BestPlayers, g.PlayingTimeMinutes, g.Weight, g.BggRating))
            .ToArray();

        var at = ExportedAt();
        var file = new ClubFile(club, [.. everyone.Select(p => p.DisplayName).Order(StringComparer.OrdinalIgnoreCase)], gameData, nightData,
            current.Data, seriesData, oneOffs, FormatVersion: CurrentFormatVersion, ExportedAt: at,
            // #113: feedback about the app goes with the club's data, oldest first.
            AppFeedback: [.. (await feedback.ListAsync(null, null, ct)).OrderBy(f => f.GivenAt).Select(f => new AppFeedbackData(f.Person.DisplayName, f.Question, f.Moment, f.Answer, f.MayContact, f.GivenAt))]);
        return (file, FileName(s.Name, at));
    }

    /// <summary>
    /// The night the file's current field holds: the soonest upcoming night with nominations, ballots or registrations, else the next not
    /// closed or cancelled (an empty one-off before the weekly night must not leave the week's entries out). Who
    /// nominated what (the preferred game first), everyone registered, and each ballot by BGG id. Null when there is none.
    /// The night is found first, and only its own nominations and ballots are read. A ballot is always someone's who is
    /// registered (it goes when they withdraw), so a night with neither registrations nor hosts has none.
    /// </summary>
    private async Task<(CurrentData? Data, IReadOnlyList<GameId> Games)> CurrentAsync(
        Func<PersonId, string?> name, Dictionary<GameId, GameDto> known, CancellationToken ct)
    {
        var upcoming = (await nights.GetUpcomingAsync(ct)).Where(n => n.Status != GameNightStatusDto.Cancelled).ToList();
        var ofNights = upcoming.Select(n => n.Id).ToList();
        var comingTo = await nights.GetRegistrationsAsync(ofNights, ct);
        var hostsOf = await selection.GetHostsAsync(ofNights, ct);
        var night = upcoming.FirstOrDefault(n => comingTo[n.Id].Count > 0 || hostsOf[n.Id].Count > 0)
            ?? await nights.GetCurrentAsync(ct);
        if (night is null)
        {
            return (null, []);
        }

        var offered = await selection.GetOfferedGamesAsync(night.Id, ct);
        var ballots = await selection.GetBallotsAsync(night.Id, ct);
        var coming = comingTo.GetValueOrDefault(night.Id) ?? await nights.GetRegistrationsAsync(night.Id, ct);

        var ids = offered.Select(o => o.GameId).Concat(ballots.SelectMany(b => b.Ranks.Concat(b.Ok))).Distinct().ToList();
        foreach (var (id, game) in await games.GetManyAsync(ids.Where(id => !known.ContainsKey(id)).ToList(), ct))
        {
            known[id] = game;
        }

        int? BggOf(GameId id) => known.TryGetValue(id, out var d) ? d.BggId : null;
        var hosts = offered.SelectMany(o => o.Hosts.Select(h => (o.GameId, h)))
            .GroupBy(x => x.h.Host)
            .Select(g => (Name: name(g.Key), Games: Nominated(g.Select(x => (x.GameId, x.h)), BggOf)))
            .Where(h => h.Name is not null)
            .OrderBy(h => h.Name, StringComparer.OrdinalIgnoreCase)
            .Select(h => new HostData(h.Name!, h.Games)).ToArray();
        var cast = ballots.Where(b => !b.IsDefault).Select(b => (Name: name(b.PersonId), b))
            .Where(b => b.Name is not null)
            .OrderBy(b => b.Name, StringComparer.OrdinalIgnoreCase)
            .Select(b => Cast(b.Name!, b.b, BggOf)).ToArray();
        var registered = coming.Select(r => name(r.PersonId)).OfType<string>()
            .Order(StringComparer.OrdinalIgnoreCase).ToArray();
        return (new CurrentData(null, hosts, cast, night.Date, night.StartTime, registered), ids);
    }

    /// <summary>A past night's nominations by host, preferred game first; null when it has none, so the file leaves it out.</summary>
    private static PastNominationData[]? PastNominations(
        IReadOnlyList<GameKnights.Selection.Contracts.OfferedGameDto> offered, Func<PersonId, string?> name, Func<GameId, int?> bgg)
    {
        var hosts = offered.SelectMany(o => o.Hosts.Select(h => (o.GameId, h)))
            .GroupBy(x => x.h.Host)
            .Select(g => (Name: name(g.Key), Games: Nominated(g.Select(x => (x.GameId, x.h)), bgg)))
            .Where(h => h.Name is not null && h.Games.Length > 0)
            .OrderBy(h => h.Name, StringComparer.OrdinalIgnoreCase)
            .Select(h => new PastNominationData(h.Name!, h.Games)).ToArray();
        return hosts.Length == 0 ? null : hosts;
    }

    /// <summary>A past night's cast ballots by voter; null when it has none.</summary>
    private static BallotData[]? PastBallots(
        IReadOnlyList<GameKnights.Selection.Contracts.BallotDto> ballots, Func<PersonId, string?> name, Func<GameId, int?> bgg)
    {
        var cast = ballots.Select(b => (Name: name(b.PersonId), b))
            .Where(b => b.Name is not null && (b.b.HasChosen || b.b.Ok.Count > 0))
            .OrderBy(b => b.Name, StringComparer.OrdinalIgnoreCase)
            .Select(b => Cast(b.Name!, b.b, bgg)).ToArray();
        return cast.Length == 0 ? null : cast;
    }

    /// <summary>A host's games by BGG id, the preferred one first, each with its number (#113, FR-019); one that isn't on BGG is left out.</summary>
    private static NominatedGame[] Nominated(
        IEnumerable<(GameId Game, GameKnights.Selection.Contracts.OfferedHostDto Host)> games, Func<GameId, int?> bgg) =>
        [.. games.OrderByDescending(x => x.Host.Preferred).ThenBy(x => x.Host.Number)
            .Select(x => bgg(x.Game) is { } id ? new NominatedGame(id, x.Host.Number) : null).OfType<NominatedGame>()];

    /// <summary>A ballot by BGG id, each choice in its own place: null where a place is empty, or its game isn't on BGG (#113, FR-018); or any game, and how heavy.</summary>
    private static BallotData Cast(string voter, GameKnights.Selection.Contracts.BallotDto b, Func<GameId, int?> bgg)
    {
        var top = (b.Places ?? b.Ranks).Select(g => g.Value == Guid.Empty ? null : bgg(g)).ToList();
        while (top.Count > 0 && top[^1] is null)
        {
            top.RemoveAt(top.Count - 1);
        }

        return new BallotData(voter, [.. top], [.. b.Ok.Select(bgg).OfType<int>()], b.AnyGame ? true : null, b.PreferredComplexity?.ToString());
    }

    private static string Slug(string name)
    {
        var b = new StringBuilder();
        foreach (var c in name.ToLowerInvariant())
        {
            b.Append(char.IsAsciiLetterOrDigit(c) ? c : '-');
        }

        var slug = string.Join('-', b.ToString().Split('-', StringSplitOptions.RemoveEmptyEntries));
        return slug.Length == 0 ? "club" : slug;
    }

    /// <summary>Times as the file writes them: HH:mm (contracts/club-import.md).</summary>
    private sealed class HourMinute : JsonConverter<TimeOnly>
    {
        public override TimeOnly Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            TimeOnly.Parse(reader.GetString()!, CultureInfo.InvariantCulture);

        public override void Write(Utf8JsonWriter writer, TimeOnly value, JsonSerializerOptions options) =>
            writer.WriteStringValue(value.ToString("HH:mm", CultureInfo.InvariantCulture));
    }
}
