using GameKnights.SharedKernel;
using GameKnights.Api.Client.Screens;

namespace GameKnights.Api.Client;

/// <summary>
/// Claiming a name (FR-006a, T234): a signed-in member says once which name-only member they are, or that
/// they are new; organisers see each claim on the dashboard until dismissed, and can undo it.
/// </summary>
public partial interface IClubApi
{
    /// <summary>Whether I still have the "Are you one of these people?" step, and the names to pick from.</summary>
    Task<ApiResult<ClaimStepView>> GetClaimStepAsync(CancellationToken ct = default);
    /// <summary>Claim a name as mine, or say "None of these, I'm new". One answer only.</summary>
    Task<ApiResult<ClaimStepView>> ClaimNameAsync(ClaimNameInput input, CancellationToken ct = default);
    /// <summary>Organisers: the claims not yet dismissed from the dashboard.</summary>
    Task<ApiResult<IReadOnlyList<ClaimNoticeView>>> GetClaimNoticesAsync(CancellationToken ct = default);
    /// <summary>Organisers: take a claim's line off the dashboard; the claim stays.</summary>
    Task<ApiResult<IReadOnlyList<ClaimNoticeView>>> DismissClaimNoticeAsync(Guid accountId, CancellationToken ct = default);
    /// <summary>Organisers: undo a member's claim; everything the merge moved goes back as it was.</summary>
    Task<ApiResult<IReadOnlyList<ClaimNoticeView>>> UndoMemberMergeAsync(Guid accountId, CancellationToken ct = default);
}

public sealed partial class HttpClubApi
{
    public Task<ApiResult<ClaimStepView>> GetClaimStepAsync(CancellationToken ct = default) =>
        SendAsync<ClaimStepView>(HttpMethod.Get, "api/me/claim-name", null, ct);

    public Task<ApiResult<ClaimStepView>> ClaimNameAsync(ClaimNameInput input, CancellationToken ct = default) =>
        SendAsync<ClaimStepView>(HttpMethod.Post, "api/me/claim-name", input, ct);

    public Task<ApiResult<IReadOnlyList<ClaimNoticeView>>> GetClaimNoticesAsync(CancellationToken ct = default) =>
        SendAsync<IReadOnlyList<ClaimNoticeView>>(HttpMethod.Get, "api/members/claims", null, ct);

    public Task<ApiResult<IReadOnlyList<ClaimNoticeView>>> DismissClaimNoticeAsync(Guid accountId, CancellationToken ct = default) =>
        SendAsync<IReadOnlyList<ClaimNoticeView>>(HttpMethod.Delete, $"api/members/{accountId}/claim-notice", null, ct);

    public Task<ApiResult<IReadOnlyList<ClaimNoticeView>>> UndoMemberMergeAsync(Guid accountId, CancellationToken ct = default) =>
        SendAsync<IReadOnlyList<ClaimNoticeView>>(HttpMethod.Post, $"api/members/{accountId}/undo-merge", null, ct);
}
