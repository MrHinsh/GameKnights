using System.Globalization;
using GameKnights.Library.Contracts;
using GameKnights.SharedKernel;

namespace GameKnights.Api.Client;

/// <summary>Library: the club's Collection (board 21) and a member's own BGG want-to-play list (board 22).</summary>
public partial interface IClubApi
{
    /// <summary>
    /// A page of the club's collection: members' BGG games and hosts' games not on BGG, filtered. Complexities, owners,
    /// mechanisms and game types each take several; a game matches any chosen within a filter, and every filter. Players
    /// (a game for at least that many) and playTime (short, medium or long) are the game list filters (FR-312-2); pageSize
    /// is 25 or 50 (24 when left out) and a page past the end gives the last (FR-101-6). Someone with no account passes the
    /// club <paramref name="link"/> they hold; a member needs none.
    /// </summary>
    Task<ApiResult<CollectionPageView>> GetCollectionAsync(
        string? name = null, IReadOnlyCollection<string>? complexities = null, IReadOnlyCollection<Guid>? owners = null,
        IReadOnlyCollection<string>? mechanisms = null, int page = 1,
        IReadOnlyCollection<string>? gameTypes = null, string? sort = null,
        int? pageSize = null, int? players = null, string? playTime = null, string? link = null, CancellationToken ct = default);

    /// <summary>
    /// A page of every game on members' BGG want-to-play lists, games nobody owns included, most wanted first and then by
    /// name, with who wants each. For the same people as the collection, the club <paramref name="link"/> included; pageSize
    /// is 25 or 50 (24 when left out) and a page past the end gives the last.
    /// </summary>
    Task<ApiResult<ClubWantToPlayView>> GetClubWantToPlayAsync(string? link = null, string? search = null, int page = 1, int? pageSize = null, CancellationToken ct = default);

    /// <summary>How the signed-in member's collection sync stands, with the games on their own BGG want-to-play list when asked for.</summary>
    Task<ApiResult<MyWantToPlayView>> GetMyWantToPlayAsync(bool includeGames = false, CancellationToken ct = default);

    /// <summary>Ask for the signed-in member's BGG collection to be read again (queued, not run while they wait).</summary>
    Task<ApiResult<MyWantToPlayView>> SyncMyBggCollectionAsync(bool includeGames = false, CancellationToken ct = default);
}

public sealed partial class HttpClubApi
{
    public Task<ApiResult<CollectionPageView>> GetCollectionAsync(
        string? name = null, IReadOnlyCollection<string>? complexities = null, IReadOnlyCollection<Guid>? owners = null,
        IReadOnlyCollection<string>? mechanisms = null, int page = 1,
        IReadOnlyCollection<string>? gameTypes = null, string? sort = null,
        int? pageSize = null, int? players = null, string? playTime = null, string? link = null, CancellationToken ct = default)
    {
        var query = new List<string> { $"page={page.ToString(CultureInfo.InvariantCulture)}" };
        void Add(string key, string? value)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                query.Add($"{key}={Uri.EscapeDataString(value)}");
            }
        }

        Add("name", name);
        foreach (var c in complexities ?? [])
        {
            Add("complexity", c);
        }

        foreach (var o in owners ?? [])
        {
            Add("owner", o.ToString());
        }

        foreach (var m in mechanisms ?? [])
        {
            Add("mechanism", m);
        }

        Add("sort", sort);
        Add("pageSize", pageSize?.ToString(CultureInfo.InvariantCulture));
        Add("players", players?.ToString(CultureInfo.InvariantCulture));
        Add("playTime", playTime);
        Add("link", link);
        return SendAsync<CollectionPageView>(HttpMethod.Get, "api/collection?" + string.Join('&', query) + TypesQuery(gameTypes), null, ct);
    }

    public Task<ApiResult<ClubWantToPlayView>> GetClubWantToPlayAsync(string? link = null, string? search = null, int page = 1, int? pageSize = null, CancellationToken ct = default) =>
        SendAsync<ClubWantToPlayView>(HttpMethod.Get, "api/want-to-play" + Query(
            ("link", link), ("search", search), ("page", page.ToString(CultureInfo.InvariantCulture)), ("pageSize", pageSize?.ToString(CultureInfo.InvariantCulture))), null, ct);

    public Task<ApiResult<MyWantToPlayView>> GetMyWantToPlayAsync(bool includeGames = false, CancellationToken ct = default) =>
        SendAsync<MyWantToPlayView>(HttpMethod.Get, "api/me/want-to-play" + Query(("includeGames", includeGames ? "true" : null)), null, ct);

    public Task<ApiResult<MyWantToPlayView>> SyncMyBggCollectionAsync(bool includeGames = false, CancellationToken ct = default) =>
        SendAsync<MyWantToPlayView>(HttpMethod.Post, "api/me/bgg-collection/sync" + Query(("includeGames", includeGames ? "true" : null)), null, ct);
}
