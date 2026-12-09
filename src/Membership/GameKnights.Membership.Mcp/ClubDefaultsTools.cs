using System.ComponentModel;
using GameKnights.Api.Client;
using GameKnights.Membership.Contracts;
using ModelContextProtocol.Server;

namespace GameKnights.Membership.Mcp;

/// <summary>The club's defaults for new nights (FR-008), for an AI assistant. Organisers only.</summary>
[McpServerToolType]
public sealed class ClubDefaultsTools
{
    [McpServerTool(Name = "get_club_defaults", ReadOnly = true, Idempotent = true)]
    [Description("Organisers: the club's defaults for new nights: name, venue, usual weekday, start and end time, table limit, attendee limit (empty is none) and phase schedule (text such as \"HostCall=Tue 09:00/Wed 00:00;Voting=/Thu 00:00\"; empty means every phase closes by hand).")]
    public static async Task<ClubDefaultsView> GetClubDefaults(IClubApi api, CancellationToken ct) => Answer.From(await api.GetClubDefaultsAsync(ct));

    [McpServerTool(Name = "set_club_defaults", Idempotent = true)]
    [Description("Organisers: save the club's defaults for new nights. Nights already set up keep theirs. Read them with get_club_defaults first and change only what the person asked for.")]
    public static async Task<ClubDefaultsView> SetClubDefaults(IClubApi api, ClubDefaultsView defaults, CancellationToken ct) =>
        Answer.From(await api.SaveClubDefaultsAsync(defaults, ct));
}
