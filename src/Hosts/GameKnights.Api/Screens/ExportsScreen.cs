using System.Globalization;
using GameKnights.Api.Auth;
using GameKnights.GameNights.Contracts;
using GameKnights.Library.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.People.Contracts;
using GameKnights.Seating.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;

namespace GameKnights.Api.Screens;

/// <summary>
/// The night on paper (FR-030, US7): registrations with votes and the published tables, for the print view
/// and as CSV, so the night can run without the app. Organisers only. Composes GameNights, Selection,
/// Seating, People and Games.
/// </summary>
public sealed class ExportsScreen(
    IGameNightQueries nights,
    ISelectionQueries selection,
    ISeatingQueries seating,
    IPeopleQueries people,
    IGameQueries games,
    IMembershipQueries membership,
    CurrentMember current)
{
    private static readonly CultureInfo En = CultureInfo.GetCultureInfo("en-GB");
    private static readonly string[] RegistrationColumns = ["Name", "Registered at", "Through"];
    private static readonly string[] TableColumns = ["Table", "Game", "Host", "Player", "Role", "Teaching", "Tutorial link"];

    public Task<ApiResult<NightSheetView>> GetAsync(Guid nightId, CancellationToken ct) =>
        ReadAsync(nightId, withRegistrations: true, withTables: true, ct);

    /// <summary>The sheet, or the one part of it a CSV writes: a part not asked for is empty, and nothing is read for it.</summary>
    private async Task<ApiResult<NightSheetView>> ReadAsync(Guid nightId, bool withRegistrations, bool withTables, CancellationToken ct)
    {
        if (await current.GetPersonIdAsync() is not { } me || await membership.GetRoleAsync(me, ct) != RoleDto.Organiser)
        {
            return ApiResult<NightSheetView>.Fail("organisers-only", "Only organisers can export a night.");
        }

        var id = new GameNightId(nightId);
        if (await nights.GetAsync(id, ct) is not { } night)
        {
            return ApiResult<NightSheetView>.Fail("night-not-found", "There's no such game night.");
        }

        // The club's name and time zone go with the registrations; the tables have neither.
        var settings = withRegistrations ? await membership.GetClubSettingsAsync(ct) : null;
        var zone = settings is null ? TimeZoneInfo.Utc : TimeZoneInfo.FindSystemTimeZoneById(settings.TimeZone);
        var registrations = withRegistrations ? await nights.GetRegistrationsAsync(id, ct) : [];
        var ballots = (withRegistrations ? await selection.GetBallotsAsync(id, ct) : []).ToDictionary(b => b.PersonId);
        var tables = withTables ? await seating.GetPublishedAsync(id, ct) : null;
        var offered = withTables ? await selection.GetOfferedGamesAsync(id, ct) : [];

        var gameIds = ballots.Values.SelectMany(b => b.Ranks.Concat(b.Ok).Concat(b.No))
            .Concat(tables?.Select(t => t.GameId) ?? []).Distinct().ToList();
        var gameNames = await games.GetNamesAsync(gameIds, ct);
        var names = await people.GetManyAsync(
            registrations.Select(r => r.PersonId).Concat(tables?.SelectMany(t => t.Seats.Append(t.Host)) ?? []), ct);

        string Name(PersonId p) => names.TryGetValue(p, out var x) ? x.DisplayName : "Unknown";
        string Game(GameId g) => gameNames.GetValueOrDefault(g, "Unknown game");
        // An empty place is an empty name, so each pick stays in its own column (#113, FR-018).
        List<string> Games(IEnumerable<GameId> ids) => ids.Select(g => g.Value == Guid.Empty ? "" : Game(g)).ToList();

        OfferedHostDto? Offer(TableDto t) => offered.FirstOrDefault(o => o.GameId == t.GameId)?.Hosts.FirstOrDefault(h => h.Host == t.Host);

        string TableGame(TableDto t)
        {
            var expansions = Offer(t)?.Expansions ?? [];
            return expansions.Count == 0 ? Game(t.GameId) : $"{Game(t.GameId)} + {string.Join(" + ", expansions.Select(e => e.Name))}";
        }

        var rows = registrations
            .Select(r =>
            {
                var b = ballots.GetValueOrDefault(r.PersonId);
                return new RegistrationRowView(
                    Name(r.PersonId),
                    TimeZoneInfo.ConvertTime(r.RegisteredAt, zone).ToString("yyyy-MM-dd HH:mm", En),
                    ChannelName(r.Channel),
                    b is null ? [] : Games(b.Places ?? b.Ranks),
                    b is null ? [] : Games(b.Ok),
                    b is null ? [] : Games(b.No),
                    b?.AnyGame ?? false,
                    b?.PreferredComplexity?.ToString());
            })
            .OrderBy(r => r.Name, StringComparer.CurrentCulture)
            .ToList();

        var sheetTables = (tables ?? []).OrderBy(t => t.TableNo)
            .Select(t => new SheetTableView(t.TableNo, TableGame(t), Name(t.Host), t.Seats.Where(s => s != t.Host).Prepend(t.Host).Select(Name).ToList(),
                (Offer(t)?.Teaching ?? TeachingChoice.WatchVideo).Words(), Offer(t)?.TutorialLink ?? ""))
            .ToList();

        return ApiResult<NightSheetView>.Success(new NightSheetView(
            night.Id.Value, settings?.Name ?? "", night.Name, night.Date, night.StartTime, night.ClosingTime, night.Venue, rows, tables is not null, sheetTables));
    }

    /// <summary>Registrations with votes: one row per person, each pick in its own place's column up to the club's ranks, then OK, not for me and any game ("Yes", or how heavy where they said).</summary>
    public async Task<ApiResult<CsvFile>> RegistrationsCsvAsync(Guid nightId, CancellationToken ct)
    {
        var sheet = await ReadAsync(nightId, withRegistrations: true, withTables: false, ct);
        if (!sheet.Ok)
        {
            return sheet.As<CsvFile>();
        }

        var s = sheet.Value!;
        var ranks = Math.Max(3, s.Registrations.Select(r => r.Ranked.Count).DefaultIfEmpty(0).Max());
        var header = RegistrationColumns
            .Concat(Enumerable.Range(1, ranks).Select(Ordinal))
            .Concat(["OK", "Not for me", "Any game"]);
        var rows = s.Registrations.Select(r => new[] { r.Name, r.RegisteredAt, r.Channel }
            .Concat(Enumerable.Range(0, ranks).Select(i => i < r.Ranked.Count ? r.Ranked[i] : ""))
            .Concat([string.Join("; ", r.Ok), string.Join("; ", r.No), r.AnyGame ? r.PreferredComplexity is { } heavy ? AnyGameWords.InPlaceOfPicks(heavy) : "Yes" : ""]));
        return ApiResult<CsvFile>.Success(new CsvFile($"registrations-{s.Date:yyyy-MM-dd}.csv", Csv.Write(rows.Prepend(header))));
    }

    /// <summary>The published tables: one row per player, the host first at each table, with the game's teaching choice and tutorial link (T151, T166).</summary>
    public async Task<ApiResult<CsvFile>> TablesCsvAsync(Guid nightId, CancellationToken ct)
    {
        var sheet = await ReadAsync(nightId, withRegistrations: false, withTables: true, ct);
        if (!sheet.Ok)
        {
            return sheet.As<CsvFile>();
        }

        var s = sheet.Value!;
        var rows = s.Tables.SelectMany(t => t.Players.Select(p => new[] { t.TableNo.ToString(En), t.Game, t.Host, p, p == t.Host ? "Host" : "", t.Teaching, t.TutorialLink }));
        return ApiResult<CsvFile>.Success(new CsvFile($"tables-{s.Date:yyyy-MM-dd}.csv",
            Csv.Write(rows.Prepend(TableColumns))));
    }

    private static string Ordinal(int n) => n switch
    {
        1 => "1st",
        2 => "2nd",
        3 => "3rd",
        _ => $"{n}th",
    };

    /// <summary>How a change reached the app, in words.</summary>
    public static string ChannelName(Channel channel) => channel switch
    {
        Channel.SignedIn => "Signed in",
        Channel.OpenLink => "Club link",
        Channel.Proxy => "Organiser",
        Channel.Import => "Import",
        _ => "The app",
    };
}

/// <summary>A CSV export: its download name and text.</summary>
public sealed record CsvFile(string FileName, string Text);
