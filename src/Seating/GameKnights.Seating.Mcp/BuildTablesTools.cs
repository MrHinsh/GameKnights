using System.ComponentModel;
using GameKnights.Api.Client;
using GameKnights.Api.Client.Screens;
using GameKnights.Seating.Contracts;
using ModelContextProtocol.Server;

namespace GameKnights.Seating.Mcp;

/// <summary>
/// Build tables for an organiser's AI assistant, the same moments as the Build tables screen: see points
/// and voters, choose a strategy, choose the games that run, seat or move people, save and publish.
/// Each works on the current game night.
/// </summary>
[McpServerToolType]
public sealed class BuildTablesTools
{
    [McpServerTool(Name = "get_build_tables", ReadOnly = true, Idempotent = true)]
    [Description("Organisers only. The current night's Build tables: each offered game's points (3, 2, 1 for 1st to 3rd and 0.5 for OK by default) and voters by place, whether it runs (offerId per game), the strategies offered, the draft tables with their seats (personId per person), who is not seated yet with what they voted for, and whether the tables are published.")]
    public static async Task<SeatingView> GetBuildTables(IClubApi api, CancellationToken ct) =>
        Answer.From(await api.GetSeatingAsync(ct));

    [McpServerTool(Name = "choose_table_building_strategy", Destructive = true)]
    [Description("Organisers only. Run a table building strategy on the current night: 'ByHand' keeps the draft as it is; 'Borda' replaces the draft with the games that have the most points and seats people by 1st, 2nd, 3rd choice and OK; 'Stv' fills each table up to its seat limit from people's highest choices still running, passing surplus on as whole people. Give gamesToRun to set how many games run, or leave it out for the strategy to propose a number. Returns any warnings. Members see nothing until the tables are published.")]
    public static async Task<SeatingView> ChooseStrategy(
        IClubApi api,
        [Description("ByHand, Borda or Stv.")] string strategy,
        [Description("How many games run; omit for the strategy to propose a number.")] int? gamesToRun,
        CancellationToken ct)
    {
        var night = Answer.From(await api.GetSeatingAsync(ct));
        return Answer.From(await api.BuildTablesAsync(night.GameNightId, strategy, gamesToRun, ct));
    }

    [McpServerTool(Name = "set_games_that_run", Destructive = true, Idempotent = true)]
    [Description("Organisers only. Decide which offered games run on the current night: give every offerId that should run (from get_build_tables). Each gets a table with its host; games left out lose their table and its people go back to not seated. A host runs one game; a set table limit caps the number of games.")]
    public static async Task<SeatingView> SetGamesThatRun(
        IClubApi api,
        [Description("The offerIds of every game that runs.")] Guid[] offerIds,
        CancellationToken ct)
    {
        var night = Answer.From(await api.GetSeatingAsync(ct));
        return Answer.From(await api.SetGamesThatRunAsync(night.GameNightId, offerIds, ct));
    }

    [McpServerTool(Name = "seat_person", Destructive = true, Idempotent = true)]
    [Description("Organisers only. Seat or move a person to a table in the current night's draft, or unseat them by leaving tableNo out. A host stays at their own table; a full table refuses.")]
    public static async Task<SeatingView> SeatPerson(
        IClubApi api,
        [Description("The person's id, from get_build_tables.")] Guid personId,
        [Description("The table number; omit to unseat.")] int? tableNo,
        CancellationToken ct)
    {
        var night = Answer.From(await api.GetSeatingAsync(ct));
        return Answer.From(tableNo is { } t
            ? await api.SeatAsync(night.GameNightId, personId, t, ct)
            : await api.UnseatAsync(night.GameNightId, personId, ct));
    }

    [McpServerTool(Name = "save_tables_draft", ReadOnly = true, Idempotent = true)]
    [Description("Organisers only. Every change to the draft is saved as it is made; this confirms the saved draft. Members can't see it until the tables are published.")]
    public static async Task<SeatingView> SaveDraft(IClubApi api, CancellationToken ct) =>
        Answer.From(await api.GetSeatingAsync(ct));

    [McpServerTool(Name = "publish_tables", Destructive = true)]
    [Description("Organisers only. Publish the current night's draft tables so members see them on the club link. The first publish tells everyone seated; later ones tell only people whose seat changed. Unseated people and short tables are warnings, never a block.")]
    public static async Task<PublishView> PublishTables(IClubApi api, CancellationToken ct)
    {
        var night = Answer.From(await api.GetSeatingAsync(ct));
        return Answer.From(await api.PublishTablesAsync(night.GameNightId, ct));
    }
}
