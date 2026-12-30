using GameKnights.Api.Client.Screens;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;

namespace GameKnights.Api.Client;

/// <summary>
/// Organisers acting for a chosen member (proxy, audited; NM-17): nominating or withdrawing a game for
/// them (M21) and signing them up or setting their picks (M34), at any time.
/// </summary>
public partial interface IClubApi
{
    Task<ApiResult<HostCallView>> NominateForMemberAsync(Guid gameNightId, Guid personId, int bggId, bool preferred, int? number = null, bool includePoints = false, CancellationToken ct = default);
    Task<ApiResult<HostCallView>> WithdrawNominationForMemberAsync(Guid gameNightId, Guid personId, Guid nominationId, bool includePoints = false, CancellationToken ct = default);
    Task<ApiResult<bool>> SetRegistrationForMemberAsync(Guid gameNightId, Guid personId, bool registered, CancellationToken ct = default);
    Task<ApiResult<BallotView>> SetBallotForMemberAsync(Guid gameNightId, Guid personId, BallotInput ballot, CancellationToken ct = default);
}

public sealed partial class HttpClubApi
{
    public Task<ApiResult<HostCallView>> NominateForMemberAsync(Guid gameNightId, Guid personId, int bggId, bool preferred, int? number = null, bool includePoints = false, CancellationToken ct = default) =>
        HostCallAsync(HttpMethod.Post, $"api/game-nights/{gameNightId}/nominations/for/{personId}", new { bggId, preferred, number }, includePoints, ct);

    public Task<ApiResult<HostCallView>> WithdrawNominationForMemberAsync(Guid gameNightId, Guid personId, Guid nominationId, bool includePoints = false, CancellationToken ct = default) =>
        HostCallAsync(HttpMethod.Delete, $"api/game-nights/{gameNightId}/nominations/for/{personId}/{nominationId}", null, includePoints, ct);

    public Task<ApiResult<bool>> SetRegistrationForMemberAsync(Guid gameNightId, Guid personId, bool registered, CancellationToken ct = default) =>
        SendAsync<bool>(HttpMethod.Put, $"api/game-nights/{gameNightId}/registrations/{personId}", new { registered }, ct);

    public Task<ApiResult<BallotView>> SetBallotForMemberAsync(Guid gameNightId, Guid personId, BallotInput ballot, CancellationToken ct = default) =>
        SendAsync<BallotView>(HttpMethod.Put, $"api/game-nights/{gameNightId}/ballots/{personId}", ballot, ct);
}
