using System.ComponentModel;
using GameKnights.Api.Client;
using GameKnights.Api.Client.Screens;
using ModelContextProtocol.Server;

namespace GameKnights.Selection.Mcp;

/// <summary>
/// Sheet view (#113) for an AI assistant: a Democracy night laid out like the club's sign-up sheet, in one call.
/// Read only: picks, nominations and signing up use set_my_picks, nominate_game and register_for_night.
/// </summary>
[McpServerToolType]
public sealed class SheetViewTools
{
    [McpServerTool(Name = "get_sheet_view", ReadOnly = true, Idempotent = true)]
    [Description("See a Democracy night laid out like the club's sign-up sheet (Sheet view): the night's facts; every attendee's card in order (hosts first), each with their 1st to 3rd picks in order (null where that place is empty: a 3rd choice alone is the third entry) and the games they ticked \"also happy to play\", isMine on yours; each host's nominated games with players; the reserves; the published tables (null until published); the Useful links text; the view settings; and whether voting and the host call are open now, with the reason a cell is read only. Refused with night-not-found for a past night or one that is not a Democracy night. Use gameNightId from list_upcoming_nights.")]
    public static async Task<SheetView> GetSheetView(
        IClubApi api,
        [Description("The night's gameNightId.")] Guid gameNightId,
        CancellationToken ct) =>
        Answer.From(await api.GetSheetViewAsync(gameNightId, null, ct));
}
