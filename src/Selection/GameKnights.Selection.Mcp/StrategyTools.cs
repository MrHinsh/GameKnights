using System.ComponentModel;
using GameKnights.Api.Client;
using GameKnights.Selection.Contracts;
using ModelContextProtocol.Server;

namespace GameKnights.Selection.Mcp;

/// <summary>The club's selection strategies for an organiser's AI assistant (M49, named 2026-12-10, NM-17).</summary>
[McpServerToolType]
public sealed class StrategyTools
{
    [McpServerTool(Name = "list_strategies", ReadOnly = true, Idempotent = true)]
    [Description("Organisers: every selection strategy the club can choose, by stage (Mode, HostSelection, GameOffering, ParticipantChoice): its name as settings use it, what people see it called (Democracy's host selection, Volunteer, is shown as \"Open host call\"), how it works, its phases (for a Mode also modePhases: each phase in order, its kind as a phase schedule and the phase tools name it, and its purpose, HostCall or Voting), its settings with their defaults as JSON, and whether it is built.")]
    public static async Task<IReadOnlyList<SelectionStrategyView>> ListStrategies(IClubApi api, CancellationToken ct) =>
        Answer.From(await api.ListStrategiesAsync(ct));
}
