using System.ComponentModel;
using GameKnights.Api.Client;
using GameKnights.Api.Client.Screens;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace GameKnights.People.Mcp;

/// <summary>
/// Claiming a name (FR-006a, T234) for an AI assistant: the signed-in member says once which name-only member
/// they are, and organisers see, dismiss or undo claims.
/// </summary>
[McpServerToolType]
public sealed class ClaimTools
{
    [McpServerTool(Name = "claim_name", Destructive = true)]
    [Description("Say which name on the club's list is you, once. Call with no arguments to see whether you still have this step and up to 5 suggested names closest to your sign-in name, or with query to search the names (up to 8 matches; the whole list is never returned). Names are people who came through the club link without an account. Then call with personId to claim that name, so its sign-ups, votes and nominations become yours, or with none=true for \"None of these, I'm new\". You need to have joined the club, or to give the club link you were sent: giving the current link makes you a member, even when you only look at the names. You answer once only; ask the person to confirm their pick first.")]
    public static async Task<ClaimStepView> ClaimName(
        IClubApi api,
        CancellationToken ct,
        [Description("The personId of your name from the list; leave out to see the list.")] Guid? personId = null,
        [Description("True for \"None of these, I'm new\".")] bool none = false,
        [Description("Part of your name to search for, e.g. \"sam\"; leave out for the suggestions.")] string? query = null,
        [Description("The club link you were sent (its last part), when you have not joined the club yet; leave out once you have.")] string? link = null) =>
        personId is null && !none
            ? Answer.From(await api.GetClaimStepAsync(query, link, ct))
            : Answer.From(await api.ClaimNameAsync(new ClaimNameInput(personId, none), link, ct));

    [McpServerTool(Name = "list_name_claims", ReadOnly = true, Idempotent = true)]
    [Description("Organisers: members who said which name on the list is theirs, not yet dismissed from the dashboard.")]
    public static async Task<IReadOnlyList<ClaimNoticeView>> ListNameClaims(IClubApi api, CancellationToken ct) =>
        Answer.From(await api.GetClaimNoticesAsync(ct));

    [McpServerTool(Name = "dismiss_name_claim", Idempotent = true)]
    [Description("Organisers: take a claim off the dashboard once you have checked it. The claim stays.")]
    public static async Task<IReadOnlyList<ClaimNoticeView>> DismissNameClaim(
        IClubApi api,
        [Description("The member's accountId from list_name_claims.")] Guid accountId,
        CancellationToken ct) => Answer.From(await api.DismissClaimNoticeAsync(accountId, ct));

    [McpServerTool(Name = "undo_member_merge", Destructive = true)]
    [Description("Organisers: undo a member's claim of a name. The name-only member comes back, and their sign-ups, votes, nominations, seats and membership go back exactly as they were before the claim. Acts for someone else: ask the person to confirm, then call with confirm=true.")]
    public static async Task<IReadOnlyList<ClaimNoticeView>> UndoMemberMerge(
        IClubApi api,
        [Description("The member's accountId from list_name_claims.")] Guid accountId,
        [Description("True only once the person has confirmed.")] bool confirm,
        CancellationToken ct) =>
        confirm ? Answer.From(await api.UndoMemberMergeAsync(accountId, ct)) : throw new McpException("Not undone: ask the person to confirm, then call again with confirm=true.");
}
