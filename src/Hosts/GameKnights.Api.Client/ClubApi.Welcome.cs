using GameKnights.Membership.Contracts;
using GameKnights.SharedKernel;

namespace GameKnights.Api.Client;

/// <summary>The public welcome page's text and links (FR-001e): anyone reads them; organisers edit them in Club settings.</summary>
public partial interface IClubApi
{
    Task<ApiResult<WelcomeView>> GetWelcomeAsync(CancellationToken ct = default);

    Task<ApiResult<WelcomeView>> SaveWelcomeAsync(WelcomeContentInput content, CancellationToken ct = default);
}

public sealed partial class HttpClubApi
{
    public Task<ApiResult<WelcomeView>> GetWelcomeAsync(CancellationToken ct = default) =>
        SendAsync<WelcomeView>(HttpMethod.Get, "api/club/welcome", null, ct);

    public Task<ApiResult<WelcomeView>> SaveWelcomeAsync(WelcomeContentInput content, CancellationToken ct = default) =>
        SendAsync<WelcomeView>(HttpMethod.Put, "api/club/welcome", content, ct);
}
