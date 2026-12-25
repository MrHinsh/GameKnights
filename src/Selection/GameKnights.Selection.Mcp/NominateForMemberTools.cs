using System.ComponentModel;
using GameKnights.Api.Client;
using GameKnights.Api.Client.Screens;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace GameKnights.Selection.Mcp;

/// <summary>Organisers nominating for a chosen member (M21; NM-17).</summary>
[McpServerToolType]
public sealed class NominateForMemberTools
{
    [McpServerTool(Name = "nominate_for_member")]
    [Description("Organisers: nominate a game for a chosen member to host, or withdraw one of their nominations, on their behalf (a proxy change in the audit trail). Works at any time, not only while the host call is open, except nominating on a cancelled night (refused with night-not-open); the member is signed up for the night by nominating. Give bggId to nominate (find it with search_games), or nominationId to withdraw. With a number, the game is that one of the member's games: one in use is withdrawn for it (replacedNominationId says which), and left out it takes the lowest free number and replaces nothing. A number outside 1 to the most games a host may bring is refused with nomination-number-invalid. Find the member's personId with list_members. Ask the person to confirm, then call with confirm=true.")]
    public static async Task<HostCallView> NominateForMember(
        IClubApi api,
        [Description("The night's gameNightId from list_upcoming_nights.")] Guid gameNightId,
        [Description("The member's personId, from list_members.")] Guid personId,
        [Description("True only once the person has confirmed.")] bool confirm,
        [Description("To nominate: the game's BoardGameGeek id.")] int? bggId = null,
        [Description("To nominate: whether this is the member's preferred game.")] bool preferred = false,
        [Description("To withdraw: the nomination's id, from get_night (offeredGames.nominations) or the member's host call.")] Guid? nominationId = null,
        [Description("To nominate, optional: which of the member's games it is, from 1; one in use is replaced.")] int? number = null,
        CancellationToken ct = default)
    {
        if (!confirm)
        {
            throw new McpException("Nothing changed: ask the person to confirm, then call again with confirm=true.");
        }

        if ((bggId is null) == (nominationId is null))
        {
            throw new ArgumentException("Give either bggId (to nominate) or nominationId (to withdraw).");
        }

        return nominationId is { } nid
            ? Answer.From(await api.WithdrawNominationForMemberAsync(gameNightId, personId, nid, ct))
            : Answer.From(await api.NominateForMemberAsync(gameNightId, personId, bggId!.Value, preferred, number, ct));
    }
}
