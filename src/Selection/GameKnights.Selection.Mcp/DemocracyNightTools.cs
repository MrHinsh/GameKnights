using System.ComponentModel;
using GameKnights.Api.Client;
using GameKnights.Api.Client.Screens;
using ModelContextProtocol.Server;

namespace GameKnights.Selection.Mcp;

/// <summary>
/// The whole of a Democracy night (#113) for an AI assistant, in one read. Read only: ranking, nominating and signing up
/// use set_my_picks, nominate_game and register_for_night.
/// </summary>
[McpServerToolType]
public sealed class DemocracyNightTools
{
    [McpServerTool(Name = "get_democracy_night", ReadOnly = true, Idempotent = true)]
    [Description("See the whole of a Democracy night at once: the night's facts; everyone coming (hosts first), each with the games they ranked 1st to 3rd in ranks (null where that place is empty: a 3rd choice alone is the third entry) and the other games they are OK to play in okGames, or anyGame true when they will play any game in place of picks (preferredComplexity then says how heavy, Light, Medium or Heavy, null for no preference), ballotUpdatedAt when they last saved their picks (null when they never have), isCaller on yours; each host's nominations by number, each a game with its players; the most games a host may bring (maxNominationsPerHost); who you are (callerId); the waiting list in order (waitingList); the published tables (null until published); how the night is presented to you (nightPresentation) and whether the choice between the two is offered (offerNightPresentationChoice); mustWaitForPlace, true when the night is full or anyone is waiting, so someone new must join the waiting list; nightOpened, false before it opens for sign-up; whether voting and the host call are open now; and refusals, the code a change to your ballot or a nomination of yours would be refused with now (null when you may make it now; for a nomination it does not cover the most games per host: at that limit a nomination with no number is refused nomination-limit, and one with a number in use replaces that game). Refused with night-not-found for a past night or one that is not a Democracy night. Use gameNightId from list_upcoming_nights.")]
    public static async Task<DemocracyNight> GetDemocracyNight(
        IClubApi api,
        [Description("The night's gameNightId.")] Guid gameNightId,
        CancellationToken ct) =>
        Answer.From(await api.GetDemocracyNightAsync(gameNightId, includeRefusals: true, includeNightPresentation: true, ct: ct));
}
