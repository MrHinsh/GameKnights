using System.Globalization;
using GameKnights.Api.Auth;
using GameKnights.GameNights.Contracts;
using GameKnights.Library.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.People.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;

namespace GameKnights.Api.Screens;

/// <summary>
/// The audit viewer (FR-031): who did what, when and through which channel, filtered by night, person,
/// kind and date, a page at a time. Organisers only. Membership keeps the trail; names of people, nights
/// and games are filled in from People, GameNights and Games.
/// </summary>
public sealed class AuditScreen(
    IMembershipQueries membership,
    IPeopleQueries people,
    IGameNightQueries nights,
    IGameQueries games,
    IScheduleNights schedule,
    CurrentMember current)
{
    private static readonly CultureInfo En = CultureInfo.GetCultureInfo("en-GB");

    public async Task<ApiResult<AuditView>> GetAsync(AuditQuery query, CancellationToken ct)
    {
        if (await current.GetPersonIdAsync() is not { } me || await membership.GetRoleAsync(me, ct) != RoleDto.Organiser)
        {
            return ApiResult<AuditView>.Fail("organisers-only", "Only organisers can see the audit trail.");
        }

        if (ClubDays.Refused(query.From, query.To) is { } refused)
        {
            return ApiResult<AuditView>.Fail(refused);
        }

        var settings = await membership.GetClubSettingsAsync(ct);
        var zone = TimeZoneInfo.FindSystemTimeZoneById(settings.TimeZone);
        var (from, before) = ClubDays.Between(query.From, query.To, settings);

        // The shared paging contract (FR-101-6): a page is 25 or 50 rows; with none asked for, the first 50 as before.
        var size = query.PageSize ?? 50;
        if (!Paging.IsAllowedPageSize(size))
        {
            return ApiResult<AuditView>.Fail(Paging.Page<AuditRowView>([], 1, size).Refusal!);
        }

        var kind = string.IsNullOrWhiteSpace(query.Kind) ? null : query.Kind.Trim();
        var filter = string.IsNullOrWhiteSpace(query.Filter) ? null : query.Filter.Trim();
        var search = string.IsNullOrWhiteSpace(query.Search) ? null : query.Search.Trim();
        AuditFilter Find(int skip, int take, IReadOnlyCollection<string>? searchIds) => new(
            query.NightId?.ToString(),
            query.PersonId is { } p ? new PersonId(p) : null,
            filter ?? kind,
            from,
            before,
            skip,
            take,
            search,
            searchIds,
            query.Expand,
            settings.TimeZone,
            search is not null && ClubLinkActor.Contains(search, StringComparison.CurrentCultureIgnoreCase),
            search is not null && AppActor.Contains(search, StringComparison.CurrentCultureIgnoreCase));

        // A search matches what a row shows, never inside a raw id: the ids in the searched entries whose shown text
        // (named exactly as the rows name them, or the id itself where nothing names it) contains it.
        var searchIds = search is null ? null : await ShownIdsAsync(search, Find(0, size, null) with { Search = null }, me, ct);

        // Night, person, kind and a widened date range run in the database. With no date range and no search it also
        // pages; otherwise the entries left are streamed one at a time for the exact range and the search, and only the
        // page asked for is read whole.
        var asked = Math.Max(1, query.Page ?? 1);
        var found = await membership.FindAuditAsync(
            Find((int)Math.Min((asked - 1L) * size, int.MaxValue), size, searchIds) with { IncludeActions = query.IncludeChoices }, ct);
        int total;
        int page;
        List<AuditRowView> rows;
        if (kind is not null && filter is not null && kind != filter)
        {
            // A kind and a filter that disagree match nothing.
            (total, page, rows) = (0, 1, []);
        }
        else
        {
            // A page past the end gives the last, read once the total says which that is.
            total = found.Total;
            page = Paging.Clamp(asked, total, size);
            var entries = page == asked ? found.Entries : (await membership.FindAuditAsync(Find((page - 1) * size, size, searchIds), ct)).Entries;
            rows = await RowsAsync(entries, me, zone, query.Expand, ct);
        }

        if (!query.IncludeChoices)
        {
            return ApiResult<AuditView>.Success(new AuditView(rows, total, page, size));
        }

        var upcoming = await nights.GetUpcomingAsync(ct);
        var nightChoices = upcoming.Select(n => new AuditChoiceView(n.Id.Value, NightName(n))).ToList();
        if (query.NightId is { } chosen && nightChoices.All(c => c.Id != chosen) && await nights.GetAsync(new GameNightId(chosen), ct) is { } past)
        {
            nightChoices.Insert(0, new AuditChoiceView(past.Id.Value, NightName(past)));
        }

        var everyone = (await people.GetAccountsAsync(ct)).Concat(await people.GetNameOnlyMembersAsync(ct))
            .Select(x => new AuditChoiceView(x.Id.Value, x.DisplayName))
            .OrderBy(x => x.Name, StringComparer.CurrentCulture)
            .ToList();

        return ApiResult<AuditView>.Success(new AuditView(rows, total, page, size, found.Actions, nightChoices, everyone));
    }

    /// <summary>The rows for these entries, with names for every id; a restricted entry's details only when expanded.</summary>
    private async Task<List<AuditRowView>> RowsAsync(IReadOnlyList<AuditEntryDto> entries, PersonId me, TimeZoneInfo zone, bool expand, CancellationToken ct)
    {
        var names = await NamesAsync(IdsOf(entries), me, ct);
        string Name(string part) => Guid.TryParse(part, out var g) && names.TryGetValue(g, out var n) ? n : part;
        bool Hide(AuditEntryDto e) => e.Visibility == AuditVisibility.Restricted && !expand;
        return entries.Select(e => new AuditRowView(
            e.At,
            TimeZoneInfo.ConvertTime(e.At, zone).ToString("ddd d MMM yyyy, HH:mm", En),
            e.Actor?.Value,
            e.Actor is { } a ? Name(a.ToString()) : e.Channel == Channel.OpenLink ? ClubLinkActor : AppActor,
            e.Channel.ToString(),
            e.Action,
            string.Join(" / ", e.Subject.Split('/').Select(Name)),
            Hide(e) ? null : e.Before,
            Hide(e) ? "Details hidden: a Keep-apart pair. Expand to see them." : e.After,
            OriginLabel(e.Origin),
            e.Visibility == AuditVisibility.Restricted)).ToList();
    }

    /// <summary>Readable origin (T263); entries from before origins were kept say so rather than guess.</summary>
    private static string OriginLabel(Origin? origin) => origin switch
    {
        Origin.Screen => "A screen",
        Origin.Api => "The API",
        Origin.Mcp => "An AI assistant",
        Origin.System => "The app",
        _ => "Not recorded",
    };

    private const string ClubLinkActor = "Someone on the club link";
    private const string AppActor = "The app";

    /// <summary>
    /// The ids in the searched entries whose shown text contains the search: the name <see cref="NamesAsync"/> gives
    /// it, as the rows show it, or the id's own text where nothing names it (the row shows the id then).
    /// </summary>
    private async Task<HashSet<string>> ShownIdsAsync(string search, AuditFilter searched, PersonId me, CancellationToken ct)
    {
        // Each id as its entries hold it, so an unnamed one is searched as the very text its row shows.
        var texts = await membership.FindAuditIdsAsync(searched, ct);
        var parsed = texts.Select(t => (Text: t, Ok: Guid.TryParse(t, out var g), Id: g)).Where(x => x.Ok).ToList();
        var names = await NamesAsync(parsed.Select(x => x.Id).ToHashSet(), me, ct);
        return parsed.Where(x => (names.TryGetValue(x.Id, out var n) ? n : x.Text).Contains(search, StringComparison.CurrentCultureIgnoreCase))
            .Select(x => x.Text).ToHashSet(StringComparer.Ordinal);
    }

    private static string NightName(GameNightDto n) => $"{n.Name ?? "Game night"} {n.Date.ToString("ddd d MMM yyyy", En)}";

    private static HashSet<Guid> IdsOf(IReadOnlyList<AuditEntryDto> entries) =>
        entries.SelectMany(e => e.Subject.Split('/').Append(e.Actor?.ToString() ?? ""))
            .Select(s => Guid.TryParse(s, out var g) ? g : Guid.Empty)
            .Where(g => g != Guid.Empty)
            .ToHashSet();

    /// <summary>Names for these ids: people, then nights (any status), then series, then games; an id that is none of these has no name and shows as it is.</summary>
    private async Task<Dictionary<Guid, string>> NamesAsync(HashSet<Guid> ids, PersonId me, CancellationToken ct)
    {
        var names = (await people.GetManyAsync(ids.Select(g => new PersonId(g)), ct)).ToDictionary(kv => kv.Key.Value, kv => kv.Value.DisplayName);
        foreach (var (nightId, night) in await nights.GetManyAsync(ids.Where(g => !names.ContainsKey(g)).Select(g => new GameNightId(g)).ToList(), ct))
        {
            names[nightId.Value] = NightName(night);
        }

        // A series shows its name, never its id.
        if (ids.Any(g => !names.ContainsKey(g)) && (await schedule.ListSeriesAsync(me, ct)).Value is { } series)
        {
            foreach (var s in series.Where(s => ids.Contains(s.Id) && !names.ContainsKey(s.Id)))
            {
                names[s.Id] = $"Series: {s.Name}";
            }
        }

        var rest = ids.Where(g => !names.ContainsKey(g)).Select(g => new GameId(g)).ToList();
        if (rest.Count > 0)
        {
            foreach (var (gameId, game) in await games.GetManyAsync(rest, ct))
            {
                names[gameId.Value] = game.Name;
            }
        }

        return names;
    }
}
