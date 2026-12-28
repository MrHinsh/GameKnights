using GameKnights.Api.Client.Screens;
using GameKnights.SharedKernel;

namespace GameKnights.Api.Client;

/// <summary>What Home shows, in one call: anyone may ask, and each gets what their role allows.</summary>
public partial interface IClubApi
{
    Task<ApiResult<HomeView>> GetHomeAsync(CancellationToken ct = default);
}

public sealed partial class HttpClubApi
{
    public Task<ApiResult<HomeView>> GetHomeAsync(CancellationToken ct = default) =>
        SendAsync<HomeView>(HttpMethod.Get, "api/home", null, ct);
}
