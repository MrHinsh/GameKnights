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
/// name, the games its past nights played, each past night with its published tables, its series and its
/// one-off nights to come. System admins who organise the club only; each download is audited.
/// </summary>
public sealed class ClubExportScreen(
    CurrentMember current,
    IMembershipQueries membership,
    IRecordClubExport record,
    IPeopleQueries people,
    IGameNightQueries nights,
    IScheduleNights scheduling,
    ISeatingQueries seating,
    IGameQueries games,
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
            return ApiResult<ClubExportSummaryView>.Fail("not-system-admin", "Only system admins who organise the club can export its data.");
        }

        var (file, name) = await BuildAsync(me, ct);
        return ApiResult<ClubExportSummaryView>.Success(new ClubExportSummaryView(
            name, file.Members?.Length ?? 0, (file.History?.Length ?? 0) + (file.OneOffs?.Length ?? 0), file.Series?.Length ?? 0, file.Games?.Length ?? 0));
    }

    /// <summary>The file and its name; the download is recorded in the audit trail.</summary>
    public async Task<ApiResult<(string FileName, string Json)>> ExportAsync(CancellationToken ct)
    {
        if (await AdminAsync(ct) is not { } me)
        {
            return ApiResult<(string, string)>.Fail("not-system-admin", "Only system admins who organise the club can export its data.");
        }

        var (file, name) = await BuildAsync(me, ct);
        var recorded = await record.RecordAsync(me, name, ct);
        return recorded.IsSuccess
            ? ApiResult<(string, string)>.Success((name, JsonSerializer.Serialize(file, Json)))
            : ApiResult<(string, string)>.Fail(recorded.Refusal!);
    }

    private async Task<PersonId?> AdminAsync(CancellationToken ct) =>
        await current.GetPersonIdAsync() is { } me && await membership.IsSystemAdminAsync(me, ct) && await membership.GetRoleAsync(me, ct) == RoleDto.Organiser ? me : null;

    private async Task<(ClubFile File, string Name)> BuildAsync(PersonId me, CancellationToken ct)
    {
        var s = await membership.GetClubSettingsAsync(ct);
        var club = new ClubData(
            s.Name, s.Venue, s.MeetingDay ?? DayOfWeek.Monday, s.StartTime ?? new TimeOnly(19, 0), s.ClosingTime, s.TimeZone, s.Tables ?? 0,
            s.AverageTableSize, s.SelectionMode, new BordaData(s.Borda.First, s.Borda.Second, s.Borda.Third, s.Borda.Ok),
            s.MaxNominationsPerHost, s.MaxRanks);

        var everyone = (await people.GetAccountsAsync(ct)).Concat(await people.GetNameOnlyMembersAsync(ct)).ToList();
        var names = everyone.ToDictionary(p => p.Id, p => p.DisplayName);

        var played = new Dictionary<GameId, GameDto>();
        var history = new List<(DateOnly Date, IReadOnlyList<TableDto> Tables)>();
        foreach (var n in (await nights.GetPastAsync(ct)).Where(n => n.Status != GameNightStatusDto.Cancelled).OrderBy(n => n.Date))
        {
            var tables = await seating.GetPublishedAsync(n.Id, ct) ?? [];
            history.Add((n.Date, tables));
        }

        foreach (var (id, game) in await games.GetManyAsync(history.SelectMany(h => h.Tables).Select(t => t.GameId).Distinct().ToList(), ct))
        {
            played[id] = game;
        }

        string? Name(PersonId id) => names.TryGetValue(id, out var name) ? name : null;
        var nightData = history.Select(h => new NightData(h.Date, null, null, [.. h.Tables.OrderBy(t => t.TableNo).Select(t => new TableData(
            played.TryGetValue(t.GameId, out var g) ? g.Name : null, played.TryGetValue(t.GameId, out var bg) ? bg.BggId : null,
            Name(t.Host), [.. t.Seats.Select(Name).OfType<string>()]))])).ToArray();

        var series = await scheduling.ListSeriesAsync(me, ct);
        var seriesData = (series.Value ?? []).Select(x => new SeriesData(x.Name, x.Weekday, x.StartTime, x.ClosingTime, x.Venue)).ToArray();
        var oneOffs = (await nights.GetUpcomingAsync(ct)).Where(n => n.SeriesId is null && n.Status != GameNightStatusDto.Cancelled)
            .Select(n => new OneOffData(n.Date, n.Name, n.StartTime, n.ClosingTime, n.Venue)).ToArray();

        var gameData = played.Values.Where(g => g.BggId is not null).OrderBy(g => g.Name, StringComparer.OrdinalIgnoreCase)
            .Select(g => new GameData(g.BggId!.Value, g.Name, g.ImageUrl, g.MinPlayers, g.MaxPlayers, g.BestPlayers, g.PlayingTimeMinutes, g.Weight, g.BggRating))
            .ToArray();

        var file = new ClubFile(club, [.. everyone.Select(p => p.DisplayName).Order(StringComparer.OrdinalIgnoreCase)], gameData, nightData, null, seriesData, oneOffs);
        return (file, $"{Slug(s.Name)}-{DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime):yyyy-MM-dd}.json");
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
