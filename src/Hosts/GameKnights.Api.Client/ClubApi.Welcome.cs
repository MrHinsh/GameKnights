using GameKnights.Membership.Contracts;
using GameKnights.SharedKernel;

namespace GameKnights.Api.Client;

/// <summary>
/// The public welcome page's text and links (FR-001e): anyone reads them; organisers edit them in Club settings. The
/// current night's date is given with them only when asked for.
/// </summary>
public partial interface IClubApi
{
    Task<ApiResult<WelcomeView>> GetWelcomeAsync(bool includeCurrentNight = false, CancellationToken ct = default);

    Task<ApiResult<WelcomeView>> SaveWelcomeAsync(WelcomeContentInput content, bool includeCurrentNight = false, CancellationToken ct = default);
}

public sealed partial class HttpClubApi
{
    private static string WelcomePath(bool includeCurrentNight) => "api/club/welcome" + Query(("includeCurrentNight", Asked(includeCurrentNight)));

    public Task<ApiResult<WelcomeView>> GetWelcomeAsync(bool includeCurrentNight = false, CancellationToken ct = default) =>
        SendAsync<WelcomeView>(HttpMethod.Get, WelcomePath(includeCurrentNight), null, ct);

    public Task<ApiResult<WelcomeView>> SaveWelcomeAsync(WelcomeContentInput content, bool includeCurrentNight = false, CancellationToken ct = default) =>
        SendAsync<WelcomeView>(HttpMethod.Put, WelcomePath(includeCurrentNight), content, ct);
}
