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
    [Description("The club's stats for a year or all time, as last computed (UpdatedAt): nights, plays, unique games, tables a night, most played, most wanted by vote points (3, 2, 1), most nominated, offered but never run (ranked and valued by vote points, then times nominated), hidden gems, games new to the club, how many seated voters got their 1st, 2nd or 3rd choice, attendance per night from sign-ups, average BGG weight by month, the top 5 hosts and play streaks. Years lists the years with stats. Members only.")]
    public static async Task<ClubStatsView> GetClubStats(
        IClubApi api,
        [Description("A year such as 2026, or \"all\" for all time; leave empty for the newest year with stats.")] string? year,
        CancellationToken ct) => From(await api.GetClubStatsAsync(year, ct));

    [McpServerTool(Name = "get_my_stats", ReadOnly = true, Idempotent = true)]
    [Description("Your own stats for a year or all time, as last computed: nights attended with your longest and current streak, games played, unique games, H-index, games played 5 and 10 times, how often you got your pick, your nominations and how many got a table, tables hosted and taught, who you played with most (only ever shown to you), games new to you, your wish list (games you ranked but never played here) and your weight: the average BGG weight of the tables you played against the club's, the percentage of members you play heavier than, and your average month by month (games with no weight left out). Members only.")]
    public static async Task<MyStatsView> GetMyStats(
        IClubApi api,
        [Description("A year such as 2026, or \"all\" for all time; leave empty for the newest year with stats.")] string? year,
        CancellationToken ct) => From(await api.GetMyStatsAsync(year, ct));

    [McpServerTool(Name = "get_my_collection_stats", ReadOnly = true, Idempotent = true)]
    [Description("Your own My collection stats for a year or all time, as last computed, from your BGG collection: a Bring next tip, games you own by tables run at the club (with when last run and whether you hosted), games you own in demand (vote points while offered plus members who want to play it, and who), and games you own that have never had a table here, by how many want to play them. \"Played\" means the game was run, not necessarily your copy. NoBggUsername is true when you have no BGG username linked. Only ever yours. Members only.")]
    public static async Task<MyCollectionStatsView> GetMyCollectionStats(
        IClubApi api,
        [Description("A year such as 2026, or \"all\" for all time; leave empty for the newest year with stats.")] string? year,
        CancellationToken ct) => From(await api.GetMyCollectionStatsAsync(year, ct));

    private static T From<T>(ApiResult<T> result) =>
        result.Ok ? result.Value! : throw new McpException($"{result.Message} ({result.Code})");
}
