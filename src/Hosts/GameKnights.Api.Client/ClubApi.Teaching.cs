using GameKnights.Api.Client.Screens;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;

namespace GameKnights.Api.Client;

/// <summary>
/// How each nominated game is learned (FR-012b) and its tutorial link (FR-012a): set by the host,
/// signed in or through the club link, or by an organiser for them. Nothing is refused because of them.
/// </summary>
public partial interface IClubApi
{
    /// <summary>"WatchVideo" (the default), "WillingToTeach" or "MustWatchVideo".</summary>
    Task<ApiResult<HostCallView>> SetTeachingAsync(Guid gameNightId, Guid nominationId, string teaching, bool includePoints = false, CancellationToken ct = default);
    Task<ApiResult<HostCallView>> SetTeachingAsync(string link, Guid nightId, Guid personId, Guid nominationId, string teaching, bool includePoints = false, CancellationToken ct = default);
    /// <summary>The host's table-teach switch for their table (FR-046a, T221); null goes back to the club's policy.</summary>
    Task<ApiResult<HostCallView>> SetTableTeachAsync(Guid gameNightId, Guid nominationId, bool? on, bool includePoints = false, CancellationToken ct = default);
    Task<ApiResult<HostCallView>> SetTableTeachAsync(string link, Guid nightId, Guid personId, Guid nominationId, bool? on, bool includePoints = false, CancellationToken ct = default);
    /// <summary>A web address for a video or rules walkthrough; empty clears it.</summary>
    Task<ApiResult<HostCallView>> SetTutorialLinkAsync(Guid gameNightId, Guid nominationId, string? tutorialLink, bool includePoints = false, CancellationToken ct = default);
    Task<ApiResult<HostCallView>> SetTutorialLinkAsync(string link, Guid nightId, Guid personId, Guid nominationId, string? tutorialLink, bool includePoints = false, CancellationToken ct = default);
    /// <summary>One person's ballot for one night through the club link, with their teach answers (FR-016d).</summary>
    Task<ApiResult<BallotView>> GetBallotAsync(string link, Guid nightId, Guid personId, bool includeRemembered = false, CancellationToken ct = default);
}

public sealed partial class HttpClubApi
{
    public Task<ApiResult<HostCallView>> SetTeachingAsync(Guid gameNightId, Guid nominationId, string teaching, bool includePoints = false, CancellationToken ct = default) =>
        HostCallAsync(HttpMethod.Put, $"api/game-nights/{gameNightId}/nominations/{nominationId}/teaching", new { teaching }, includePoints, ct);

    public Task<ApiResult<HostCallView>> SetTeachingAsync(string link, Guid nightId, Guid personId, Guid nominationId, string teaching, bool includePoints = false, CancellationToken ct = default) =>
        HostCallAsync(HttpMethod.Put, $"api/n/{Seg(link)}/nights/{nightId}/host-call/{personId}/nominations/{nominationId}/teaching", new { teaching }, includePoints, ct);

    public Task<ApiResult<HostCallView>> SetTableTeachAsync(Guid gameNightId, Guid nominationId, bool? on, bool includePoints = false, CancellationToken ct = default) =>
        HostCallAsync(HttpMethod.Put, $"api/game-nights/{gameNightId}/nominations/{nominationId}/table-teach", new { on }, includePoints, ct);

    public Task<ApiResult<HostCallView>> SetTableTeachAsync(string link, Guid nightId, Guid personId, Guid nominationId, bool? on, bool includePoints = false, CancellationToken ct = default) =>
        HostCallAsync(HttpMethod.Put, $"api/n/{Seg(link)}/nights/{nightId}/host-call/{personId}/nominations/{nominationId}/table-teach", new { on }, includePoints, ct);

    public Task<ApiResult<HostCallView>> SetTutorialLinkAsync(Guid gameNightId, Guid nominationId, string? tutorialLink, bool includePoints = false, CancellationToken ct = default) =>
        HostCallAsync(HttpMethod.Put, $"api/game-nights/{gameNightId}/nominations/{nominationId}/tutorial", new { tutorialLink }, includePoints, ct);

    public Task<ApiResult<HostCallView>> SetTutorialLinkAsync(string link, Guid nightId, Guid personId, Guid nominationId, string? tutorialLink, bool includePoints = false, CancellationToken ct = default) =>
        HostCallAsync(HttpMethod.Put, $"api/n/{Seg(link)}/nights/{nightId}/host-call/{personId}/nominations/{nominationId}/tutorial", new { tutorialLink }, includePoints, ct);

    public Task<ApiResult<BallotView>> GetBallotAsync(string link, Guid nightId, Guid personId, bool includeRemembered = false, CancellationToken ct = default) =>
        SendAsync<BallotView>(HttpMethod.Get, $"api/n/{Seg(link)}/nights/{nightId}/ballots/{personId}{Query(("includeRemembered", Asked(includeRemembered)))}", null, ct);
}