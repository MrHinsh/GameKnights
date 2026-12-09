using GameKnights.Api.Client.Screens;
using GameKnights.SharedKernel;

namespace GameKnights.Api.Client;

/// <summary>
/// Organisers change a member's settings for them, signed-in members included (FR-027a): their display
/// name and which emails they get. Each change is audited with the organiser as actor.
/// </summary>
public partial interface IClubApi
{
    /// <summary>A member's settings an organiser can change for them.</summary>
    Task<ApiResult<MemberSettingsView>> GetMemberSettingsAsync(Guid personId, CancellationToken ct = default);
    /// <summary>Change a member's display name for them.</summary>
    Task<ApiResult<MemberSettingsView>> RenameMemberAsync(Guid personId, string name, CancellationToken ct = default);
    /// <summary>Turn one of a member's emails on or off for them (account holders only).</summary>
    Task<ApiResult<MemberSettingsView>> SetMemberEmailAsync(Guid personId, string kind, bool on, CancellationToken ct = default);
}

public sealed partial class HttpClubApi
{
    public Task<ApiResult<MemberSettingsView>> GetMemberSettingsAsync(Guid personId, CancellationToken ct = default) =>
        SendAsync<MemberSettingsView>(HttpMethod.Get, $"api/members/{personId}/settings", null, ct);

    public Task<ApiResult<MemberSettingsView>> RenameMemberAsync(Guid personId, string name, CancellationToken ct = default) =>
        SendAsync<MemberSettingsView>(HttpMethod.Put, $"api/members/{personId}/name", new { name }, ct);

    public Task<ApiResult<MemberSettingsView>> SetMemberEmailAsync(Guid personId, string kind, bool on, CancellationToken ct = default) =>
        SendAsync<MemberSettingsView>(HttpMethod.Put, $"api/members/{personId}/emails", new { kind, on }, ct);
}
