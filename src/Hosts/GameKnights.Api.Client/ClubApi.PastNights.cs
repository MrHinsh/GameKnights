using GameKnights.Api.Client.Screens;
using GameKnights.SharedKernel;

namespace GameKnights.Api.Client;

/// <summary>Past nights (board 20, M111, T235): the club's night history with its published tables, for members and organisers.</summary>
public partial interface IClubApi
{
    /// <summary>Past nights, newest first, a page at a time; game and person (a first name) narrow the list.</summary>
    Task<ApiResult<PastNightsView>> GetPastNightsAsync(string? game = null, string? person = null, int page = 1, CancellationToken ct = default);
}

public sealed partial class HttpClubApi
{
    public Task<ApiResult<PastNightsView>> GetPastNightsAsync(string? game = null, string? person = null, int page = 1, CancellationToken ct = default) =>
        SendAsync<PastNightsView>(HttpMethod.Get,
            $"api/past-nights?game={Uri.EscapeDataString(game ?? "")}&person={Uri.EscapeDataString(person ?? "")}&page={page}", null, ct);
}
