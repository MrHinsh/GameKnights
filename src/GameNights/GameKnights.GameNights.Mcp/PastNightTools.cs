using System.ComponentModel;
using System.Globalization;
using GameKnights.Api.Client;
using GameKnights.Api.Client.Screens;
using GameKnights.SharedKernel;
using ModelContextProtocol.Server;

namespace GameKnights.GameNights.Mcp;

/// <summary>Past nights (boards 20 v2, 33, M111) for an AI assistant: the club's night history, and one night opened.</summary>
[McpServerToolType]
public sealed class PastNightTools
{
    [McpServerTool(Name = "list_past_nights", ReadOnly = true, Idempotent = true)]
    [Description("The club's past game nights, newest first, each with its tables as published: the game, its host and who was seated (each by their \"Your name\"). Cancelled nights show with no tables. Narrow by a search (part of a game's name, a host's or a player's name), a year, a game, part of a person's name, or several, or by filter (all, a year, or cancelled). With no page or pageSize, every matching night; with them, 25 or 50 a page, page 2 and on older nights, a page past the end giving the last, and total saying how many match. For members and organisers.")]
    public static async Task<PastNightsView> ListPastNights(
        IClubApi api,
        [Description("Part of a game's name, for example Cascadia; empty for any game.")] string? game = null,
        [Description("Part of a person's name; empty for anyone.")] string? person = null,
        [Description("The page, from 1 (newest); a page past the end gives the last.")] int? page = null,
        [Description("Part of a game's, a host's or a player's name, for example Vantage or Willow Carter; empty for all.")] string? search = null,
        [Description("A year, for example 2026; empty for every year.")] int? year = null,
        [Description("Nights per page, 25 or 50; anything else is refused.")] int? pageSize = null,
        [Description("The page's chip: all, a year (as 2026) or cancelled.")] string? filter = null,
        CancellationToken ct = default) => Answer.From(await api.GetPastNightsAsync(game, person, page, search, year, pageSize, filter, includeYears: true, ct));

    [McpServerTool(Name = "get_past_night", ReadOnly = true, Idempotent = true)]
    [Description("One past game night by its date: its venue and times, its published tables (game, host, the other players by their \"Your name\" and how many played, the host counted once), every game its hosts offered with whether it ran or got no table, who came, and the dates of the previous and next nights that were not cancelled. For members and organisers.")]
    public static async Task<PastNightPageView> GetPastNight(
        IClubApi api,
        [Description("The night's date, as 2026-11-30.")] string date,
        CancellationToken ct = default) =>
        Answer.From(DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
            ? await api.GetPastNightAsync(d, ct)
            : ApiResult<PastNightPageView>.Fail("night-not-found", "Give the date as 2026-11-30."));
}
