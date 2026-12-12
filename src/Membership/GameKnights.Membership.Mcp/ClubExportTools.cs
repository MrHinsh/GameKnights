using System.ComponentModel;
using GameKnights.Api.Client;
using ModelContextProtocol.Server;

namespace GameKnights.Membership.Mcp;

/// <summary>The club export for an AI assistant (FR-053, T194; system admins only).</summary>
[McpServerToolType]
public sealed class ClubExportTools
{
    [McpServerTool(Name = "export_club_data", ReadOnly = true)]
    [Description("System admins: the whole club's data as one JSON file in the shape of the club import file (contracts/club-import.md): the club's settings, everyone by name, the games its past nights played, each past night with its published tables, its nominations and its cast ballots, its series and its one-off nights to come. The export is recorded in the audit trail. The file holds people's names: keep it safe. Refused for anyone who is not a system admin; a system admin need not be an organiser.")]
    public static async Task<string> ExportClubData(IClubApi api, CancellationToken ct = default) =>
        Answer.From(await api.ExportClubDataAsync(ct));
}
