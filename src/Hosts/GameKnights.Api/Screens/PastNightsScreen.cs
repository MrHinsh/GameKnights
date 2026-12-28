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
    /// The years that have past nights are given only when <paramref name="includeYears"/> asks.
    /// </summary>
    public async Task<ApiResult<PastNightsView>> GetAsync(string? game, string? person, int? page, string? search, int? year, CancellationToken ct,
        int? pageSize = null, string? filter = null, bool includeYears = false)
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

        // Names are other modules', so a search is matched here over every night the year and chip leave; otherwise the
        // database gives the one page, and only its nights' tables are read.
        var matching = game is not null || person is not null || search is not null;
        var (found, years) = await nights.FindPastAsync(
            year, cancelledOnly, clash ? 1 : matching ? null : page, clash ? Paging.DefaultPageSize : matching ? null : pageSize, includeYears, ct);
        if (clash)
        {
            // A year and a filter that name different years match no night; the chips still get every year.
            return ApiResult<PastNightsView>.Success(new PastNightsView([], 0, 1, pageSize ?? Paging.DefaultPageSize, false, years));
        }

        var raw = await published.GetPublishedAsync(found.Items.Where(n => n.Status != GameNightStatusDto.Cancelled).Select(n => n.Id).ToList(), ct);
        var shown = await seating.PublishedTablesAsync(raw, ct);
        var views = found.Items.Select(n => new PastNightView(n.Id.Value, n.Date, n.StartTime, n.ClosingTime, n.Venue, n.Status.ToString(),
            shown.GetValueOrDefault(n.Id, []), raw.GetValueOrDefault(n.Id, []).SelectMany(Everyone).Distinct().Count())).ToList();
        if (!matching)
        {
            return ApiResult<PastNightsView>.Success(new PastNightsView(views, found.Total, found.Page, found.PageSize, found.Total > found.Page * found.PageSize, years));
        }

        var names = search is null ? null : await people.GetManyAsync(raw.Values.SelectMany(t => t).SelectMany(Everyone).Distinct().ToList(), ct);
        var all = views.Where(v => Matches(v, game, person)
            && (search is null || Finds(v, raw.GetValueOrDefault(new GameNightId(v.GameNightId), []), names!, search))).ToList();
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

        if (await nights.GetPastNightAsync(date, ct) is not { } held)
        {
            return ApiResult<PastNightPageView>.Fail("night-not-found", $"There is no past game night on {date.ToString("dddd d MMMM yyyy", System.Globalization.CultureInfo.GetCultureInfo("en-GB"))}.");
        }

        var night = held.Night;
        var raw = await published.GetPublishedAsync([night.Id], ct);
        var tables = raw.GetValueOrDefault(night.Id, []);
        var shown = (await seating.PublishedTablesAsync(raw, ct)).GetValueOrDefault(night.Id, []).ToDictionary(t => t.TableNo, t => t.GameName);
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
        return ApiResult<PastNightPageView>.Success(new PastNightPageView(
            night.Id.Value, night.Date, night.StartTime, night.ClosingTime, night.Venue, tableViews, gameViews, came, held.Previous, held.Next));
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
