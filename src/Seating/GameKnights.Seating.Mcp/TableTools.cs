using System.ComponentModel;
using GameKnights.Api.Client;
using GameKnights.Api.Client.Screens;
using ModelContextProtocol.Server;

namespace GameKnights.Seating.Mcp;

/// <summary>Seating for an AI assistant: where you sit once the tables are published.</summary>
[McpServerToolType]
public sealed class TableTools
{
    [McpServerTool(Name = "where_am_i_sitting", ReadOnly = true, Idempotent = true)]
    [Description("Your table on a game night once the organisers have published the tables: table number, game, host and who else is at it (each by their \"Your name\"). Says so when tables are not published yet or you were not seated. Leave gameNightId out for the next night you are coming to.")]
    public static async Task<MyTableView> WhereAmISitting(
        IClubApi api,
        [Description("The night's gameNightId; omit for the next night you are registered for.")] Guid? gameNightId = null,
        CancellationToken ct = default)
    {
        var night = gameNightId ?? await NextNightAsync(api, ct);
        return Answer.From(await api.GetMyTableAsync(night, ct));
    }

    private static async Task<Guid> NextNightAsync(IClubApi api, CancellationToken ct)
    {
        var nights = Answer.From(await api.GetMyNightsAsync(ct));
        var mine = nights.Nights.FirstOrDefault(n => nights.SignedInAs is { } me && n.RegisteredIds.Contains(me)) ?? (nights.Nights.Count > 0 ? nights.Nights[0] : null);
        return mine?.GameNightId ?? throw new ModelContextProtocol.McpException("There are no upcoming game nights.");
    }
}
