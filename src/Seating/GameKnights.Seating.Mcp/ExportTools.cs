using System.ComponentModel;
using GameKnights.Api.Client;
using ModelContextProtocol.Server;

namespace GameKnights.Seating.Mcp;

/// <summary>The night on paper (FR-030) for an AI assistant: the published tables as CSV text.</summary>
[McpServerToolType]
public sealed class ExportTools
{
    [McpServerTool(Name = "export_tables_csv", ReadOnly = true, Idempotent = true)]
    [Description("Organisers: a game night's published tables as CSV text, one row per player (columns: Table, Game, Host, Player, Role), so the night can run on paper if the app fails. Only the header row until the tables are published. Refused for anyone who is not an organiser. The gameNightId comes from list_upcoming_nights or get_night_control.")]
    public static async Task<string> ExportTablesCsv(
        IClubApi api,
        [Description("The game night's id.")] Guid gameNightId,
        CancellationToken ct) => Answer.From(await api.ExportTablesCsvAsync(gameNightId, ct));
}
