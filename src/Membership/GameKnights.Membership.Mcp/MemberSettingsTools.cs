using System.ComponentModel;
using GameKnights.Api.Client;
using GameKnights.Api.Client.Screens;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace GameKnights.Membership.Mcp;

/// <summary>
/// Organisers change a member's settings for them (FR-027a): display name and which emails they get. The
/// API refuses anyone who is not an organiser, and each change is in the audit trail with the organiser
/// as the one who made it. Changes for someone else need confirm=true.
/// </summary>
[McpServerToolType]
public sealed class MemberSettingsTools
{
    [McpServerTool(Name = "get_member_settings", ReadOnly = true, Idempotent = true)]
    [Description("Organisers: a member's display name and, for account holders, which emails they get. The personId is in list_members.")]
    public static async Task<MemberSettingsView> GetMemberSettings(
        IClubApi api,
        [Description("The member's personId from list_members.")] Guid personId,
        CancellationToken ct) => Answer.From(await api.GetMemberSettingsAsync(personId, ct));

    [McpServerTool(Name = "rename_member", Idempotent = true)]
    [Description("Organisers: change a member's display name for them. Acts for someone else: ask the person to confirm, then call with confirm=true.")]
    public static async Task<MemberSettingsView> RenameMember(
        IClubApi api,
        [Description("The member's personId from list_members.")] Guid personId,
        [Description("The new display name, 1 to 40 characters, not already used in the club.")] string name,
        [Description("True only once the person has confirmed.")] bool confirm,
        CancellationToken ct) =>
        confirm ? Answer.From(await api.RenameMemberAsync(personId, name, ct)) : throw new McpException("Not changed: ask the person to confirm, then call again with confirm=true.");

    [McpServerTool(Name = "set_member_email", Idempotent = true)]
    [Description("Organisers: turn one kind of email on or off for a member with an account. Kinds are in get_member_settings. Acts for someone else: ask the person to confirm, then call with confirm=true.")]
    public static async Task<MemberSettingsView> SetMemberEmail(
        IClubApi api,
        [Description("The member's personId from list_members.")] Guid personId,
        [Description("The email's kind, from get_member_settings.")] string kind,
        [Description("True to send it, false to stop it.")] bool on,
        [Description("True only once the person has confirmed.")] bool confirm,
        CancellationToken ct) =>
        confirm ? Answer.From(await api.SetMemberEmailAsync(personId, kind, on, ct)) : throw new McpException("Not changed: ask the person to confirm, then call again with confirm=true.");
}
