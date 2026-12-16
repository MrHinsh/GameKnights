using GameKnights.Api.Client.Screens;
using GameKnights.SharedKernel;

namespace GameKnights.Api.Client;

/// <summary>Past nights (boards 20 v2, 33 and 33b, M111, T235): the club's night history, for members and organisers.</summary>
public partial interface IClubApi
{
    /// <summary>
    /// Past nights, newest first, a page at a time. Search matches a game, a host or a player (any part of a name);
    /// year keeps one year; game and person (part of a name) narrow the list as before.
    /// </summary>
    Task<ApiResult<PastNightsView>> GetPastNightsAsync(
        string? game = null, string? person = null, int page = 1, string? search = null, int? year = null, CancellationToken ct = default);

    /// <summary>One past night, by its date: its tables, the games offered, who came, and the nights either side.</summary>
    Task<ApiResult<PastNightPageView>> GetPastNightAsync(DateOnly date, CancellationToken ct = default);
}

public sealed partial class HttpClubApi
{
    public Task<ApiResult<PastNightsView>> GetPastNightsAsync(
        string? game = null, string? person = null, int page = 1, string? search = null, int? year = null, CancellationToken ct = default) =>
        SendAsync<PastNightsView>(HttpMethod.Get,
            $"api/past-nights?game={Uri.EscapeDataString(game ?? "")}&person={Uri.EscapeDataString(person ?? "")}&page={page}"
            + $"&search={Uri.EscapeDataString(search ?? "")}{(year is { } y ? $"&year={y}" : "")}", null, ct);

    public Task<ApiResult<PastNightPageView>> GetPastNightAsync(DateOnly date, CancellationToken ct = default) =>
        SendAsync<PastNightPageView>(HttpMethod.Get, $"api/past-nights/{date:yyyy-MM-dd}", null, ct);
}
