using System.ComponentModel;
using GameKnights.Api.Client;
using GameKnights.Api.Client.Screens;
using ModelContextProtocol.Server;

namespace GameKnights.People.Mcp;

/// <summary>People's journeys for an AI assistant: who the signed-in person is.</summary>
[McpServerToolType]
public sealed class MeTools
{
    [McpServerTool(Name = "who_am_i", ReadOnly = true, Idempotent = true)]
    [Description("Who you are signed in as in the board game club: your person id, your name and your role (Member or Organiser), and whether you are a system admin (who looks after the club's theme and email). Call this first to know whose nights, picks and tables the other tools act on.")]
    public static async Task<MeView> WhoAmI(IClubApi api, CancellationToken ct) => Answer.From(await api.GetMeAsync(ct));
}
