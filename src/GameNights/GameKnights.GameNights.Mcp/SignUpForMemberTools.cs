using System.ComponentModel;
using GameKnights.Api.Client;
using GameKnights.Selection.Contracts;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace GameKnights.GameNights.Mcp;

/// <summary>Organisers signing a member up, or setting their picks, for them (M34; NM-17).</summary>
[McpServerToolType]
public sealed class SignUpForMemberTools
{
    [McpServerTool(Name = "sign_up_for_member", Idempotent = true)]
    [Description("Organisers: sign a chosen member up for a night, or take them off it, and optionally set their picks for them (a proxy change in the audit trail). Works at any time and past any attendee limit. Picks are offered games' ids (gameId from list_offered_games), most wanted first. Find the member's personId with list_members. Ask the person to confirm, then call with confirm=true.")]
    public static async Task<string> SignUpForMember(
        IClubApi api,
        [Description("The night's gameNightId from list_upcoming_nights.")] Guid gameNightId,
        [Description("The member's personId, from list_members.")] Guid personId,
        [Description("True only once the person has confirmed.")] bool confirm,
        [Description("True to sign them up (the default), false to take them off the night.")] bool registered = true,
        [Description("Optional: their picks, offered games' gameIds, most wanted first. Leave out to keep their picks as they are.")] Guid[]? picks = null,
        CancellationToken ct = default)
    {
        if (!confirm)
        {
            throw new McpException("Nothing changed: ask the person to confirm, then call again with confirm=true.");
        }

        Answer.From(await api.SetRegistrationForMemberAsync(gameNightId, personId, registered, ct));
        if (!registered)
        {
            return $"Taken off the night {gameNightId}.";
        }

        if (picks is { Length: > 0 })
        {
            Answer.From(await api.SetBallotForMemberAsync(gameNightId, personId, new BallotInput(picks, [], []), ct));
            return $"Signed up for the night {gameNightId}, with {picks.Length} pick(s).";
        }

        return $"Signed up for the night {gameNightId}.";
    }
}
