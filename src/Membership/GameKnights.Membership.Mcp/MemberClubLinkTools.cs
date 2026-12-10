using System.ComponentModel;
using GameKnights.Api.Client;
using GameKnights.Api.Client.Screens;
using ModelContextProtocol.Server;

namespace GameKnights.Membership.Mcp;

/// <summary>A signed-in member's way to the club's nights: the club's current link, resolved by the app (T228).</summary>
[McpServerToolType]
public sealed class MemberClubLinkTools
{
    [McpServerTool(Name = "get_my_club_link", ReadOnly = true, Idempotent = true)]
    [Description("The club's current link (a path, /n/{link}, on the club's site) for the signed-in member: where Nights opens. A deployment has one club; after an organiser resets the link this is the new one.")]
    public static async Task<ClubLinkView> GetMyClubLink(IClubApi api, CancellationToken ct) => Answer.From(await api.GetMyClubLinkAsync(ct));
}
