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
    IListClubGames clubGames,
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

        if (query.From is { } f && query.To is { } t && t < f)
        {
            return ApiResult<AuditView>.Fail("dates-invalid", "The end date is before the start date.");
        }

        var settings = await membership.GetClubSettingsAsync(ct);
        var zone = TimeZoneInfo.FindSystemTimeZoneById(settings.TimeZone);
        DateTimeOffset StartOf(DateOnly d)
        {
            var local = d.ToDateTime(TimeOnly.MinValue);
            return new DateTimeOffset(local, zone.GetUtcOffset(local));
        }

        // The shared paging contract (FR-101-6): a page is 25 or 50 rows; with none asked for, the first 50 as before.
        var size = query.PageSize ?? 50;
        if (!Paging.IsAllowedPageSize(size))
        {
            return ApiResult<AuditView>.Fail(Paging.Page<AuditRowView>([], 1, size).Refusal!);
        }

        var kind = string.IsNullOrWhiteSpace(query.Kind) ? null : query.Kind.Trim();
        var filter = string.IsNullOrWhiteSpace(query.Filter) ? null : query.Filter.Trim();
        var search = string.IsNullOrWhiteSpace(query.Search) ? null : query.Search.Trim();
        // A search matches what a row shows, never a raw id: the people, nights, series and games whose shown name contains it.
        var searchIds = search is null ? null : await ShownIdsAsync(search, me, ct);
        AuditFilter Find(int skip, int take) => new(
            query.NightId?.ToString(),
            query.PersonId is { } p ? new PersonId(p) : null,
            filter ?? kind,
            query.From is { } from ? StartOf(from) : null,
            query.To is { } to ? StartOf(to.AddDays(1)) : null,
            skip,
            take,
            search,
            searchIds,
            query.Expand,
            settings.TimeZone,
            search is not null && ClubLinkActor.Contains(search, StringComparison.CurrentCultureIgnoreCase),
            search is not null && AppActor.Contains(search, StringComparison.CurrentCultureIgnoreCase));

        // The search, like every filter, runs in the query, a page at a time (skip and take).
        var first = await membership.FindAuditAsync(Find(0, size), ct);
        var actions = first.Actions;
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
            total = first.Total;
            page = Paging.Clamp(query.Page ?? 1, total, size);
            var entries = page == 1 ? first.Entries : (await membership.FindAuditAsync(Find((page - 1) * size, size), ct)).Entries;
            rows = await RowsAsync(entries, me, zone, query.Expand, ct);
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

        return ApiResult<AuditView>.Success(new AuditView(rows, total, page, size, actions, nightChoices, everyone));
    }

    /// <summary>The rows for these entries, with names for every id; a restricted entry's details only when expanded.</summary>
    private async Task<List<AuditRowView>> RowsAsync(IReadOnlyList<AuditEntryDto> entries, PersonId me, TimeZoneInfo zone, bool expand, CancellationToken ct)
    {
        var names = await NamesAsync(entries, me, ct);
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

    /// <summary>The ids whose shown name (as <see cref="NamesAsync"/> gives it) contains the search.</summary>
    private async Task<HashSet<Guid>> ShownIdsAsync(string search, PersonId me, CancellationToken ct)
    {
        bool Has(string text) => text.Contains(search, StringComparison.CurrentCultureIgnoreCase);
        var ids = (await people.GetAccountsAsync(ct)).Concat(await people.GetNameOnlyMembersAsync(ct))
            .Where(x => Has(x.DisplayName)).Select(x => x.Id.Value).ToHashSet();
        foreach (var n in (await nights.GetUpcomingAsync(ct)).Concat(await nights.GetPastAsync(ct)).Where(n => Has(NightName(n))))
        {
            ids.Add(n.Id.Value);
        }

        if ((await schedule.ListSeriesAsync(me, ct)).Value is { } series)
        {
            ids.UnionWith(series.Where(s => Has($"Series: {s.Name}")).Select(s => s.Id));
        }

        ids.UnionWith((await clubGames.GetAllAsync(ct)).Where(g => Has(g.Name)).Select(g => g.Id.Value));
        return ids;
    }

    private static string NightName(GameNightDto n) => $"{n.Name ?? "Game night"} {n.Date.ToString("ddd d MMM yyyy", En)}";

    /// <summary>Names for every id on the page: people, then nights, then series, then games; an id that is none of these stays as it is.</summary>
    private async Task<Dictionary<Guid, string>> NamesAsync(IReadOnlyList<AuditEntryDto> entries, PersonId me, CancellationToken ct)
    {
        var ids = entries.SelectMany(e => e.Subject.Split('/').Append(e.Actor?.ToString() ?? ""))
            .Select(s => Guid.TryParse(s, out var g) ? g : Guid.Empty)
            .Where(g => g != Guid.Empty)
            .ToHashSet();
        var names = (await people.GetManyAsync(ids.Select(g => new PersonId(g)), ct)).ToDictionary(kv => kv.Key.Value, kv => kv.Value.DisplayName);
        foreach (var id in ids.Where(g => !names.ContainsKey(g)).ToList())
        {
            if (await nights.GetAsync(new GameNightId(id), ct) is { } night)
            {
                names[id] = NightName(night);
            }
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
