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
    [Description("Organisers: where the current game night stands (each stage and when, places taken, games offered and picked, tables published, where table building stands), the WhatsApp reminder text to post (with the link) and its summary without the link, how many name-only members match an account, and the next two nights with any series dates skipped before them.")]
    public static async Task<DashboardView> GetOrganiserDashboard(IClubApi api, CancellationToken ct) =>
        Answer.From(await api.GetDashboardAsync(ct));
}
