using System.ComponentModel;
using GameKnights.Api.Client;
using GameKnights.Api.Client.Screens;
using ModelContextProtocol.Server;

namespace GameKnights.Membership.Mcp;

/// <summary>The System admins page for an AI assistant (FR-054a, T227; system admins only).</summary>
[McpServerToolType]
public sealed class SystemAdminTools
{
    [McpServerTool(Name = "list_system_admins", ReadOnly = true, Idempotent = true)]
    [Description("System admins: who the system admins are (name, email, whether it is you), and the club's members with an account who could be added (their personId is used by add_system_admin).")]
    public static async Task<SystemAdminsView> ListSystemAdmins(IClubApi api, CancellationToken ct = default) =>
        Answer.From(await api.GetSystemAdminsAsync(ct));

    [McpServerTool(Name = "add_system_admin", Idempotent = true, Destructive = false)]
    [Description("System admins: make a member with an account a system admin, so they can use the Admin pages. Name-only members can't be. Recorded in the audit trail. Returns the system admins after the change.")]
    public static async Task<SystemAdminsView> AddSystemAdmin(
        IClubApi api,
        [Description("The member's personId, from list_system_admins' candidates.")] Guid personId,
        CancellationToken ct = default) =>
        Answer.From(await api.AddSystemAdminAsync(personId, ct));

    [McpServerTool(Name = "remove_system_admin", Idempotent = true)]
    [Description("System admins: stop someone being a system admin. Refused for the last one: there must always be one system admin. Recorded in the audit trail. Returns the system admins after the change.")]
    public static async Task<SystemAdminsView> RemoveSystemAdmin(
        IClubApi api,
        [Description("The system admin's personId, from list_system_admins.")] Guid personId,
        CancellationToken ct = default) =>
        Answer.From(await api.RemoveSystemAdminAsync(personId, ct));
}
