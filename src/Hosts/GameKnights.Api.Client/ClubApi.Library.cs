using System.Globalization;
using GameKnights.Library.Contracts;
using GameKnights.SharedKernel;

namespace GameKnights.Api.Client;

/// <summary>Library: the club's Collection (board 21) and a member's own BGG want-to-play list (board 22).</summary>
public partial interface IClubApi
{
    /// <summary>A page of the club's collection: members' BGG games and hosts' games not on BGG, filtered.</summary>
    Task<ApiResult<CollectionPageView>> GetCollectionAsync(
        string? name = null, string? complexity = null, Guid? owner = null, string? mechanism = null, int page = 1,
        IReadOnlyCollection<string>? gameTypes = null, string? sort = null, CancellationToken ct = default);

    /// <summary>The signed-in member's own BGG want-to-play list, and how their collection sync stands.</summary>
    Task<ApiResult<MyWantToPlayView>> GetMyWantToPlayAsync(CancellationToken ct = default);

    /// <summary>Ask for the signed-in member's BGG collection to be read again (queued, not run while they wait).</summary>
    Task<ApiResult<MyWantToPlayView>> SyncMyBggCollectionAsync(CancellationToken ct = default);
}

public sealed partial class HttpClubApi
{
    public Task<ApiResult<CollectionPageView>> GetCollectionAsync(
        string? name = null, string? complexity = null, Guid? owner = null, string? mechanism = null, int page = 1,
        IReadOnlyCollection<string>? gameTypes = null, string? sort = null, CancellationToken ct = default)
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
        Add("complexity", complexity);
        Add("owner", owner?.ToString());
        Add("mechanism", mechanism);
        Add("sort", sort);
        return SendAsync<CollectionPageView>(HttpMethod.Get, "api/collection?" + string.Join('&', query) + TypesQuery(gameTypes), null, ct);
    }

    public Task<ApiResult<MyWantToPlayView>> GetMyWantToPlayAsync(CancellationToken ct = default) =>
        SendAsync<MyWantToPlayView>(HttpMethod.Get, "api/me/want-to-play", null, ct);

    public Task<ApiResult<MyWantToPlayView>> SyncMyBggCollectionAsync(CancellationToken ct = default) =>
        SendAsync<MyWantToPlayView>(HttpMethod.Post, "api/me/bgg-collection/sync", null, ct);
}
