using System.ComponentModel;
using GameKnights.Api.Client;
using GameKnights.Api.Client.Screens;
using ModelContextProtocol.Server;

namespace GameKnights.GameNights.Mcp;

/// <summary>The organiser's night at a glance, for an AI assistant.</summary>
[McpServerToolType]
public sealed class OrganiserNightTools
{
    [McpServerTool(Name = "get_organiser_dashboard", ReadOnly = true, Idempotent = true)]
    [Description("Organisers: where the current game night stands (each phase, its purpose, HostCall or Voting, and when, places taken, games offered and picked, tables published) and the WhatsApp reminder text to post.")]
    public static async Task<DashboardView> GetOrganiserDashboard(IClubApi api, CancellationToken ct) =>
        Answer.From(await api.GetDashboardAsync(includeTablesPublished: true, ct));
}
