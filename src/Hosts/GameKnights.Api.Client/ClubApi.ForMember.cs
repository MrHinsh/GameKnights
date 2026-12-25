using GameKnights.Api.Client.Screens;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;

namespace GameKnights.Api.Client;

/// <summary>
/// Organisers acting for a chosen member (proxy, audited; NM-17): nominating or withdrawing a game for
/// them (M21) and signing them up or setting their picks (M34), at any time (never nominating on a cancelled night).
/// </summary>
public partial interface IClubApi
{
    Task<ApiResult<HostCallView>> NominateForMemberAsync(Guid gameNightId, Guid personId, int bggId, bool preferred, int? number = null, CancellationToken ct = default);
    Task<ApiResult<HostCallView>> WithdrawNominationForMemberAsync(Guid gameNightId, Guid personId, Guid nominationId, CancellationToken ct = default);
    Task<ApiResult<bool>> SetRegistrationForMemberAsync(Guid gameNightId, Guid personId, bool registered, CancellationToken ct = default);
    Task<ApiResult<BallotView>> SetBallotForMemberAsync(Guid gameNightId, Guid personId, BallotInput ballot, CancellationToken ct = default);
}

public sealed partial class HttpClubApi
{
    public Task<ApiResult<HostCallView>> NominateForMemberAsync(Guid gameNightId, Guid personId, int bggId, bool preferred, int? number = null, CancellationToken ct = default) =>
        SendAsync<HostCallView>(HttpMethod.Post, $"api/game-nights/{gameNightId}/nominations/for/{personId}", new { bggId, preferred, number }, ct);

    public Task<ApiResult<HostCallView>> WithdrawNominationForMemberAsync(Guid gameNightId, Guid personId, Guid nominationId, CancellationToken ct = default) =>
        SendAsync<HostCallView>(HttpMethod.Delete, $"api/game-nights/{gameNightId}/nominations/for/{personId}/{nominationId}", null, ct);

    public Task<ApiResult<bool>> SetRegistrationForMemberAsync(Guid gameNightId, Guid personId, bool registered, CancellationToken ct = default) =>
        SendAsync<bool>(HttpMethod.Put, $"api/game-nights/{gameNightId}/registrations/{personId}", new { registered }, ct);

    public Task<ApiResult<BallotView>> SetBallotForMemberAsync(Guid gameNightId, Guid personId, BallotInput ballot, CancellationToken ct = default) =>
        SendAsync<BallotView>(HttpMethod.Put, $"api/game-nights/{gameNightId}/ballots/{personId}", ballot, ct);
}
