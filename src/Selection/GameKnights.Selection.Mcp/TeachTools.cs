using System.ComponentModel;
using GameKnights.Api.Client;
using GameKnights.Selection.Contracts;
using ModelContextProtocol.Server;

namespace GameKnights.Selection.Mcp;

/// <summary>
/// Teach answers on your picks (FR-016d), for an AI assistant: per game you ranked or ticked OK,
/// "Needs a teach" or "Knows the game". Optional; only you and the organisers see them.
/// </summary>
[McpServerToolType]
public sealed class TeachTools
{
    [McpServerTool(Name = "set_teach_answers", Idempotent = true)]
    [Description("Say which games on your picks you need taught and which you already know, replacing any answers you gave. Only games you ranked or ticked OK count; any game left out has no answer, and someone who will play any game (anyGame) has none to give. Optional, and only you and the organisers see it. Use gameIds from list_offered_games; voting must be open.")]
    public static async Task<BallotView> SetTeachAnswers(
        IClubApi api,
        [Description("The night's gameNightId.")] Guid gameNightId,
        [Description("gameIds you would need a teach for; may be empty.")] Guid[]? needsTeach,
        [Description("gameIds you already know; may be empty.")] Guid[]? knowsGame,
        CancellationToken ct)
    {
        var ballot = Answer.From(await api.GetMyBallotAsync(gameNightId, ct: ct));
        var teach = new Dictionary<Guid, string>();
        foreach (var g in knowsGame ?? [])
        {
            teach[g] = nameof(TeachAnswer.KnowsGame);
        }

        foreach (var g in needsTeach ?? [])
        {
            teach[g] = nameof(TeachAnswer.NeedsTeach);
        }

        return Answer.From(await api.SaveMyBallotAsync(gameNightId, new BallotInput(ballot.Places ?? ballot.Ranks, ballot.Ok, ballot.No, teach), ct));
    }
}
