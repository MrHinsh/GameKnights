using System.ComponentModel;
using GameKnights.Api.Client;
using ModelContextProtocol.Server;

namespace GameKnights.GameNights.Mcp;

/// <summary>The night on paper (FR-030) for an AI assistant: registrations with votes as CSV text.</summary>
[McpServerToolType]
public sealed class ExportTools
{
    [McpServerTool(Name = "export_registrations_csv", ReadOnly = true, Idempotent = true)]
    [Description("Organisers: everyone registered for a game night with their picks, as CSV text (columns: Name, Registered at, Through, 1st, 2nd, 3rd and further ranks, OK, Not for me, Any game), so the night can run on paper if the app fails. Refused for anyone who is not an organiser. The gameNightId comes from list_upcoming_nights or get_night_control.")]
    public static async Task<string> ExportRegistrationsCsv(
        IClubApi api,
        [Description("The game night's id.")] Guid gameNightId,
        CancellationToken ct) => Answer.From(await api.ExportRegistrationsCsvAsync(gameNightId, ct));
}
