using GameKnights.Api.Auth;
using GameKnights.Api.Client.Screens;
using GameKnights.GameNights.Contracts;
using GameKnights.Library.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.People.Contracts;
using GameKnights.Seating.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;

namespace GameKnights.Api.Screens;

/// <summary>
/// Past nights (boards 20 v2, 33 and 33b, M111, T235): members and organisers see every past night with its
/// published tables, searchable by a game, a host or a player and by year, and open one night by its date. Visitors
/// and the club link do not. Composes GameNights' past nights, Seating's published tables, Selection's offered games
/// and People's names; holds no rules.
/// </summary>
public sealed class PastNightsScreen(
    CurrentMember current,
    IMembershipQueries membership,
    IGameNightQueries nights,
    SeatingScreen seating,
    ISeatingQueries published,
    ISelectionQueries selection,
    IPeopleQueries people,
    IGameQueries games)
{
    /// <summary>
    /// Past nights through the shared paging contract (FR-101-6): page and pageSize (25 or 50; a page past the end gives
    /// the last), with none asked for every matching night. Filter is the page's chip: "all", a year, or "cancelled".
    /// </summary>
    public async Task<ApiResult<PastNightsView>> GetAsync(string? game, string? person, int? page, string? search, int? year, CancellationToken ct,
        int? pageSize = null, string? filter = null)
    {
        if (!await IsMemberAsync(ct))
        {
            return MembersOnly<PastNightsView>();
        }

        // The page size is checked before anything else, so every answer carries a size the contract allows.
        var none = Paging.Page(Array.Empty<PastNightView>(), page, pageSize);
        if (!none.IsSuccess)
        {
            return ApiResult<PastNightsView>.Fail(none.Refusal!);
        }

        filter = Clean(filter)?.ToLowerInvariant();
        var cancelledOnly = filter == "cancelled";
        var clash = false;
        if (filter is not null && filter != "all" && !cancelledOnly)
        {
            if (!int.TryParse(filter, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var y))
            {
                return ApiResult<PastNightsView>.Fail("filter-invalid", "Filter is all, a year (as 2026) or cancelled.");
            }

            clash = year is not null && year != y;
            year = y;
        }

        game = Clean(game);
        person = Clean(person);
        search = Clean(search);

        var past = await nights.GetPastAsync(ct);
        var years = past.Select(n => n.Date.Year).Distinct().OrderDescending().ToList();
        if (clash)
        {
            // A year and a filter that name different years match no night; the chips still get every year.
            return ApiResult<PastNightsView>.Success(new PastNightsView([], 0, 1, pageSize ?? Paging.DefaultPageSize, false, years));
        }
        var raw = new Dictionary<GameNightId, IReadOnlyList<TableDto>>();
        foreach (var n in past.Where(n => n.Status != GameNightStatusDto.Cancelled && (year is null || n.Date.Year == year)))
        {
            raw[n.Id] = await published.GetPublishedAsync(n.Id, ct) ?? [];
        }

        var names = search is null ? null : await people.GetManyAsync(raw.Values.SelectMany(t => t).SelectMany(Everyone).Distinct().ToList(), ct);
        var all = new List<PastNightView>();
        foreach (var n in past.Where(n => (year is null || n.Date.Year == year) && (!cancelledOnly || n.Status == GameNightStatusDto.Cancelled)))
        {
            var tables = n.Status == GameNightStatusDto.Cancelled ? [] : await seating.PublishedTablesAsync(n.Id, ct) ?? [];
            var seated = raw.TryGetValue(n.Id, out var r) ? r : [];
            var view = new PastNightView(n.Id.Value, n.Date, n.StartTime, n.ClosingTime, n.Venue, n.Status.ToString(), tables,
                seated.SelectMany(Everyone).Distinct().Count());
            if (Matches(view, game, person) && (search is null || Finds(view, seated, names!, search)))
            {
                all.Add(view);
            }
        }

        var paged = Paging.Page(all, page, pageSize);
        if (!paged.IsSuccess)
        {
            return ApiResult<PastNightsView>.Fail(paged.Refusal!);
        }

        var p = paged.Value!;
        return ApiResult<PastNightsView>.Success(new PastNightsView(p.Items, p.Total, p.Page, p.PageSize, p.Total > p.Page * p.PageSize, years));
    }

    /// <summary>One past night by its date (boards 33, 33b): the night not cancelled on that date, else not found.</summary>
    public async Task<ApiResult<PastNightPageView>> GetNightAsync(DateOnly date, CancellationToken ct)
    {
        if (!await IsMemberAsync(ct))
        {
            return MembersOnly<PastNightPageView>();
        }

        var held = (await nights.GetPastAsync(ct)).Where(n => n.Status != GameNightStatusDto.Cancelled).ToList();
        if (held.FirstOrDefault(n => n.Date == date) is not { } night)
        {
            return ApiResult<PastNightPageView>.Fail("night-not-found", $"There is no past game night on {date.ToString("dddd d MMMM yyyy", System.Globalization.CultureInfo.GetCultureInfo("en-GB"))}.");
        }

        var tables = await published.GetPublishedAsync(night.Id, ct) ?? [];
        var shown = (await seating.PublishedTablesAsync(night.Id, ct) ?? []).ToDictionary(t => t.TableNo, t => t.GameName);
        var offered = await selection.GetOfferedGamesAsync(night.Id, ct);
        var names = await people.GetManyAsync(
            tables.SelectMany(Everyone).Concat(offered.SelectMany(o => o.Hosts).Select(h => h.Host)).Distinct().ToList(), ct);
        var cameIds = tables.SelectMany(Everyone).Distinct().ToList();
        var first = OpenLinkScreen.ShownNames(names.Where(kv => cameIds.Contains(kv.Key)).ToDictionary());
        string Full(PersonId p) => names.TryGetValue(p, out var x) ? x.DisplayName.Trim() : "Unknown";

        var gameNames = (await games.GetManyAsync(offered.Select(o => o.GameId).Concat(tables.Select(t => t.GameId)).Distinct().ToList(), ct))
            .ToDictionary(kv => kv.Key, kv => kv.Value.Name);
        var tableViews = tables.OrderBy(t => t.TableNo).Select(t => new PastNightTableView(
            t.TableNo,
            shown.GetValueOrDefault(t.TableNo) ?? gameNames.GetValueOrDefault(t.GameId, "?"),
            Full(t.Host),
            t.Seats.Where(p => p != t.Host).Distinct().Select(first).ToList(),
            Everyone(t).Distinct().Count())).ToList();

        // Every game a host offered, ran when that host's table ran it; a table with no offer on record (an imported
        // night) still counts as offered by its host.
        var ran = tables.Select(t => (t.GameId, t.Host)).ToHashSet();
        var offers = offered.SelectMany(o => o.Hosts.Select(h => (o.GameId, h.Host))).ToHashSet();
        var gameViews = offers.Union(ran)
            .Select(o => new PastNightGameView(
                tables.FirstOrDefault(t => t.GameId == o.GameId && t.Host == o.Host) is { } t ? tableViews.First(v => v.TableNo == t.TableNo).GameName : gameNames.GetValueOrDefault(o.GameId, "?"),
                Full(o.Host), ran.Contains(o)))
            .OrderBy(g => g.GameName, StringComparer.CurrentCultureIgnoreCase).ThenBy(g => g.Host, StringComparer.CurrentCultureIgnoreCase).ToList();

        var came = cameIds.Select(first).Order(StringComparer.CurrentCultureIgnoreCase).ToList();
        var previous = held.Where(n => n.Date < date).Select(n => (DateOnly?)n.Date).Max();
        var next = held.Where(n => n.Date > date).Select(n => (DateOnly?)n.Date).Min();
        return ApiResult<PastNightPageView>.Success(new PastNightPageView(
            night.Id.Value, night.Date, night.StartTime, night.ClosingTime, night.Venue, tableViews, gameViews, came, previous, next));
    }

    /// <summary>Everyone at a table, the host first; the host is often among the seats too, so callers count distinct.</summary>
    private static IEnumerable<PersonId> Everyone(TableDto t) => t.Seats.Prepend(t.Host);

    private async Task<bool> IsMemberAsync(CancellationToken ct) =>
        await current.GetPersonIdAsync() is { } me && await membership.GetRoleAsync(me, ct) is not null;

    private static ApiResult<T> MembersOnly<T>() => ApiResult<T>.Fail("members-only", "Past nights are for the club's members. Sign in first.");

    private static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private static bool Finds(PastNightView night, IReadOnlyList<TableDto> tables, IReadOnlyDictionary<PersonId, PersonSummary> names, string search) =>
        night.Tables.Any(t => t.GameName.Contains(search, StringComparison.CurrentCultureIgnoreCase)
            || t.Names.Append(t.HostName).Any(f => f.Contains(search, StringComparison.CurrentCultureIgnoreCase)))
        || tables.SelectMany(Everyone).Any(p => names.TryGetValue(p, out var x) && x.DisplayName.Contains(search, StringComparison.CurrentCultureIgnoreCase));

    private static bool Matches(PastNightView night, string? game, string? person) =>
        (game is null && person is null)
        || night.Tables.Any(t =>
            (game is null || t.GameName.Contains(game, StringComparison.OrdinalIgnoreCase))
            && (person is null || t.HostName.Contains(person, StringComparison.OrdinalIgnoreCase)
                || t.Names.Any(f => f.Contains(person, StringComparison.OrdinalIgnoreCase))));
}
