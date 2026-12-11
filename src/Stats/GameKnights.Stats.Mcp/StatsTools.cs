using System.ComponentModel;
using GameKnights.Api.Client;
using GameKnights.SharedKernel;
using GameKnights.Stats.Contracts;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace GameKnights.Stats.Mcp;

/// <summary>The club's stats and your own (board 34, T249), for an AI assistant.</summary>
[McpServerToolType]
public sealed class StatsTools
{
    [McpServerTool(Name = "get_club_stats", ReadOnly = true, Idempotent = true)]
    [Description("The club's stats for a year or all time, as last computed (UpdatedAt): nights, plays, unique games, tables a night, most played, most wanted by vote points (3, 2, 1), most nominated and offered but never run, hidden gems, games new to the club, how many seated voters got their 1st, 2nd or 3rd choice, attendance per night from sign-ups, average BGG weight by month, the top 5 hosts and play streaks. Years lists the years with stats. Members only.")]
    public static async Task<ClubStatsView> GetClubStats(
        IClubApi api,
        [Description("A year such as 2026, or \"all\" for all time; leave empty for the newest year with stats.")] string? year,
        CancellationToken ct) => From(await api.GetClubStatsAsync(year, ct));

    [McpServerTool(Name = "get_my_stats", ReadOnly = true, Idempotent = true)]
    [Description("Your own stats for a year or all time, as last computed: nights attended with your longest and current streak, games played, unique games, H-index, games played 5 and 10 times, how often you got your pick, your nominations and how many got a table, tables hosted and taught, who you played with most (only ever shown to you), games new to you and your wish list (games you ranked but never played here). Members only.")]
    public static async Task<MyStatsView> GetMyStats(
        IClubApi api,
        [Description("A year such as 2026, or \"all\" for all time; leave empty for the newest year with stats.")] string? year,
        CancellationToken ct) => From(await api.GetMyStatsAsync(year, ct));

    private static T From<T>(ApiResult<T> result) =>
        result.Ok ? result.Value! : throw new McpException($"{result.Message} ({result.Code})");
}
