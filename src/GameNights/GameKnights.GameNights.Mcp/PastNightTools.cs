using System.ComponentModel;
using GameKnights.Api.Client;
using GameKnights.Api.Client.Screens;
using ModelContextProtocol.Server;

namespace GameKnights.GameNights.Mcp;

/// <summary>Past nights (board 20, M111) for an AI assistant: the club's night history with its published tables.</summary>
[McpServerToolType]
public sealed class PastNightTools
{
    [McpServerTool(Name = "list_past_nights", ReadOnly = true, Idempotent = true)]
    [Description("The club's past game nights, newest first, ten at a time, each with its tables as published: the game, its host and who was seated (first names). Cancelled nights show with no tables. Narrow by a game's name, by a person's first name, or both; page 2 and on are older nights. For members and organisers.")]
    public static async Task<PastNightsView> ListPastNights(
        IClubApi api,
        [Description("Part of a game's name, for example Cascadia; empty for any game.")] string? game = null,
        [Description("Part of a person's first name; empty for anyone.")] string? person = null,
        [Description("The page, from 1 (newest).")] int page = 1,
        CancellationToken ct = default) => Answer.From(await api.GetPastNightsAsync(game, person, page, ct));
}
