using GameKnights.SharedKernel;
using GameKnights.Stats.Contracts;

namespace GameKnights.Api.Client;

/// <summary>Stats (board 34, T249): the club's and my own, for a year or all time, as last computed. Members only.</summary>
public partial interface IClubApi
{
    /// <summary>The club's stats; year is "2026" or "all", null for the newest year with stats.</summary>
    Task<ApiResult<ClubStatsView>> GetClubStatsAsync(string? year = null, CancellationToken ct = default);

    /// <summary>My own stats; year is "2026" or "all", null for the newest year with stats.</summary>
    Task<ApiResult<MyStatsView>> GetMyStatsAsync(string? year = null, CancellationToken ct = default);

    /// <summary>My own My collection stats (T253); year is "2026" or "all", null for the newest year with stats.</summary>
    Task<ApiResult<MyCollectionStatsView>> GetMyCollectionStatsAsync(string? year = null, CancellationToken ct = default);
}

public sealed partial class HttpClubApi
{
    public Task<ApiResult<ClubStatsView>> GetClubStatsAsync(string? year = null, CancellationToken ct = default) =>
        SendAsync<ClubStatsView>(HttpMethod.Get, $"api/stats/club?year={Uri.EscapeDataString(year ?? "")}", null, ct);

    public Task<ApiResult<MyStatsView>> GetMyStatsAsync(string? year = null, CancellationToken ct = default) =>
        SendAsync<MyStatsView>(HttpMethod.Get, $"api/stats/me?year={Uri.EscapeDataString(year ?? "")}", null, ct);

    public Task<ApiResult<MyCollectionStatsView>> GetMyCollectionStatsAsync(string? year = null, CancellationToken ct = default) =>
        SendAsync<MyCollectionStatsView>(HttpMethod.Get, $"api/stats/my-collection?year={Uri.EscapeDataString(year ?? "")}", null, ct);
}
