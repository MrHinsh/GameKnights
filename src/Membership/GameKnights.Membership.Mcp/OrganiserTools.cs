using System.ComponentModel;
using GameKnights.Api.Client;
using GameKnights.Api.Client.Screens;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace GameKnights.Membership.Mcp;

/// <summary>
/// The organiser's club admin for an AI assistant: the club link, the members, and who organises. The API
/// refuses these for anyone who is not an organiser. Tools that change things for other people need
/// confirm=true, so the assistant asks the person first.
/// </summary>
[McpServerToolType]
public sealed class OrganiserTools
{
    [McpServerTool(Name = "get_club_link", ReadOnly = true, Idempotent = true)]
    [Description("Organisers: the club's one link (a path, /n/{link}, on the club's site) that members without an account use to come to nights.")]
    public static async Task<ClubLinkView> GetClubLink(IClubApi api, CancellationToken ct) => Answer.From(await api.GetClubLinkAsync(ct));

    [McpServerTool(Name = "reset_club_link", Destructive = true)]
    [Description("Organisers: replace the club link if it has leaked. The old link, and every browser it remembered, stop working at once, so everyone needs the new one. Ask the person to confirm, then call with confirm=true.")]
    public static async Task<MembersView> ResetClubLink(
        IClubApi api,
        [Description("True only once the person has confirmed they want the link reset.")] bool confirm,
        CancellationToken ct) =>
        confirm ? Answer.From(await api.ResetClubLinkAsync(ct)) : throw new McpException("Not reset: ask the person to confirm, then call again with confirm=true.");

    [McpServerTool(Name = "list_members", ReadOnly = true, Idempotent = true)]
    [Description("Organisers: the club's members with accounts (and their roles) and the name-only members who come through the club link; isNew says who is new to the club for the coming night (change it with mark_newcomer).")]
    public static async Task<MembersView> ListMembers(IClubApi api, CancellationToken ct) => Answer.From(await api.GetMembersAsync(ct));

    [McpServerTool(Name = "add_name_only_member")]
    [Description("Organisers: add someone without an account as a name-only member, so they can be picked on the club link.")]
    public static async Task<MembersView> AddNameOnlyMember(
        IClubApi api,
        [Description("Their name as the club knows them.")] string name,
        CancellationToken ct) => Answer.From(await api.AddNameOnlyMemberAsync(name, ct));

    [McpServerTool(Name = "merge_name_only_member", Destructive = true)]
    [Description("Organisers: merge a name-only member into a member's account; their registrations and picks move to the account. Acts for someone else and cannot be undone: ask the person to confirm, then call with confirm=true.")]
    public static async Task<MembersView> Merge(
        IClubApi api,
        [Description("The name-only member's personId from list_members.")] Guid nameOnlyId,
        [Description("The account's personId from list_members.")] Guid accountId,
        [Description("True only once the person has confirmed.")] bool confirm,
        CancellationToken ct) =>
        confirm ? Answer.From(await api.MergeAsync(nameOnlyId, accountId, ct)) : throw new McpException("Not merged: ask the person to confirm, then call again with confirm=true.");

    [McpServerTool(Name = "get_club_themes", ReadOnly = true, Idempotent = true)]
    [Description("System admins: the club's theme and every theme it can choose (neutral, ssbg), each with its colours (every theme passes WCAG AA). Choose one with set_club_theme.")]
    public static async Task<GameKnights.Membership.Contracts.ThemeSettingsView> GetClubThemes(IClubApi api, CancellationToken ct) =>
        Answer.From(await api.GetThemeSettingsAsync(ct));

    [McpServerTool(Name = "set_club_theme", Idempotent = true)]
    [Description("System admins: choose the club site's look by theme name (for example neutral or ssbg). A theme that fails the contrast check is refused.")]
    public static async Task<GameKnights.Membership.Contracts.ClubLookView> SetClubTheme(
        IClubApi api,
        [Description("The theme's name.")] string theme,
        CancellationToken ct) => Answer.From(await api.SetThemeAsync(theme, ct));

    [McpServerTool(Name = "make_organiser", Idempotent = true)]
    [Description("Organisers: make a member with an account an organiser. Acts for someone else: ask the person to confirm, then call with confirm=true. The personId is in list_members.")]
    public static async Task<MembersView> MakeOrganiser(
        IClubApi api,
        [Description("The member's personId from list_members.")] Guid personId,
        [Description("True only once the person has confirmed.")] bool confirm,
        CancellationToken ct) =>
        confirm ? Answer.From(await api.MakeOrganiserAsync(personId, ct)) : throw new McpException("Not changed: ask the person to confirm, then call again with confirm=true.");

    [McpServerTool(Name = "step_down_organiser", Destructive = true, Idempotent = true)]
    [Description("Organisers: step an organiser (yourself included) down to member. The club always keeps its minimum of organisers. Ask the person to confirm, then call with confirm=true.")]
    public static async Task<MembersView> StepDown(
        IClubApi api,
        [Description("The organiser's personId from list_members.")] Guid personId,
        [Description("True only once the person has confirmed.")] bool confirm,
        CancellationToken ct) =>
        confirm ? Answer.From(await api.StepDownAsync(personId, ct)) : throw new McpException("Not changed: ask the person to confirm, then call again with confirm=true.");
}
