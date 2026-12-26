using System.ComponentModel;
using GameKnights.Api.Client;
using GameKnights.Api.Client.Screens;
using GameKnights.Seating.Contracts;
using ModelContextProtocol;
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
    [Description("Organisers only. The current night's Build tables: each offered game's points (3, 2, 1 for 1st to 3rd and 0.5 for OK by default) and voters by place, whether it runs (offerId per game), the strategies offered, the draft tables with their seats (personId per person), who is not seated yet with what they voted for, who wants each table's game, best place first, and whether the tables are published. On the people seated, the people not seated and the people who want a game, anyGame says they will play any game, in place of picks (they add no points and are listed last, with no place), and no holds the ids of the games they marked \"Not for me\", which can be a table's gameId; preferredComplexity says how heavy someone on any game would like it (Light: weight under 2, Medium: 2 to under 3, Heavy: 3 or more; null for no preference), and each table's weight is its game's (0: none known); anyGame false with nothing ranked or OK means no picks. Board gives the method the draft came from with its changes by hand, first choices met, and the live problems (a keep-apart pair, over the seat limit, not seated; counted) and suggestions (a newcomer at a heavy game or with no teacher, needs a teach with no teacher, a game with no weight while Newcomers off heavy games is on; not counted), each with its table and fix. Nothing blocks publishing. Each strategy has its plain name and, when tonight's ballots don't allow it, why.")]
    public static async Task<SeatingView> GetBuildTables(IClubApi api, CancellationToken ct) =>
        Answer.From(await api.GetSeatingAsync(ct));

    [McpServerTool(Name = "choose_table_building_strategy", Destructive = true)]
    [Description("Organisers only. Run a table building strategy on the current night. With no tables yet its draft becomes the tables; with tables already, they are never replaced: the new draft is kept to compare (adopt_tables_proposal uses it). 'ByHand' proposes the tables as they are, to change by hand; 'Borda' runs the games that have the most points and seats people by 1st, 2nd, 3rd choice and OK; 'Stv' fills each table up to its seat limit from people's highest choices still running, passing surplus on as whole people. Give gamesToRun to set how many games run, or leave it out for the strategy to propose a number. Returns any warnings. Members see nothing until the tables are published.")]
    public static async Task<SeatingView> ChooseStrategy(
        IClubApi api,
        [Description("ByHand, Borda or Stv.")] string strategy,
        [Description("How many games run; omit for the strategy to propose a number.")] int? gamesToRun,
        CancellationToken ct)
    {
        var night = Answer.From(await api.GetSeatingAsync(ct));
        return Answer.From(await api.BuildTablesAsync(night.GameNightId, strategy, gamesToRun, ct));
    }

    [McpServerTool(Name = "get_table_analyses", ReadOnly = true, Idempotent = true)]
    [Description("Organisers only. Analyses of the current night's draft and of each kept proposal, to compare them: 'Demand vs seats' gives, for each offered game, how many ranked it 1st, 2nd, 3rd or ticked OK against the seats the draft gives it; 'Forecast tables' gives the tables the night's strategy would build on the votes so far, beside the draft. Lines marked Warning need a look. Reports only; nothing changes.")]
    public static async Task<TableAnalysesView> GetTableAnalyses(IClubApi api, CancellationToken ct)
    {
        var night = Answer.From(await api.GetSeatingAsync(ct));
        return Answer.From(await api.GetTableAnalysesAsync(night.GameNightId, ct));
    }

    [McpServerTool(Name = "propose_tables", Destructive = false)]
    [Description("Organisers only. Run a table building strategy ('ByHand', 'Borda' or 'Stv') on the current night and keep its draft to compare with others, without changing the draft: the preview on Build tables. Any built strategy can be run, offered tonight or not; one the ballots don't allow (Stv when votes have OK marks) is refused with the reason. Each kept draft (proposalId, in get_build_tables under Build.Proposals) shows its tables, how many are seated, who is left unseated and how many got their 1st choice. Use adopt_tables_proposal to take one.")]
    public static async Task<SeatingView> ProposeTables(
        IClubApi api,
        [Description("ByHand, Borda or Stv.")] string strategy,
        [Description("How many games run; omit to use the night's number, or for the strategy to propose one.")] int? gamesToRun,
        CancellationToken ct)
    {
        var night = Answer.From(await api.GetSeatingAsync(ct));
        return Answer.From(await api.ProposeTablesAsync(night.GameNightId, strategy, gamesToRun, ct));
    }

    [McpServerTool(Name = "adopt_tables_proposal", Destructive = true, Idempotent = true)]
    [Description("Organisers only. Make a kept draft (from propose_tables) the current night's draft tables ('Use this seating'); it replaces any changes by hand. Using a strategy the night doesn't offer is noted in the club log. Members see nothing until the tables are published.")]
    public static async Task<SeatingView> AdoptProposal(
        IClubApi api, [Description("The proposalId, from get_build_tables.")] Guid proposalId, CancellationToken ct)
    {
        var night = Answer.From(await api.GetSeatingAsync(ct));
        return Answer.From(await api.AdoptProposalAsync(night.GameNightId, proposalId, ct));
    }

    [McpServerTool(Name = "set_games_to_run", Destructive = true, Idempotent = true)]
    [Description("Organisers only. Store how many games run on the current night; strategies then build that many. Leave count out to let the strategy propose a number. Can't exceed a set table limit.")]
    public static async Task<SeatingView> SetGamesToRun(
        IClubApi api, [Description("How many games run; omit to clear.")] int? count, CancellationToken ct)
    {
        var night = Answer.From(await api.GetSeatingAsync(ct));
        return Answer.From(await api.SetGamesToRunAsync(night.GameNightId, count, ct));
    }

    [McpServerTool(Name = "set_night_points", Destructive = true, Idempotent = true)]
    [Description("Organisers only. Customise the points per rank for the current night only (the club's are the defaults): points for a 1st, 2nd and 3rd choice and for a game ticked OK. Leave them all out to go back to the club's points.")]
    public static async Task<SeatingView> SetNightPoints(
        IClubApi api, decimal? first, decimal? second, decimal? third, [Description("Points for a game ticked OK.")] decimal? ok, CancellationToken ct)
    {
        var night = Answer.From(await api.GetSeatingAsync(ct));
        var points = first is { } a && second is { } b && third is { } c && ok is { } o ? new PointsPerRank(a, b, c, o) : null;
        return Answer.From(await api.SetNightPointsAsync(night.GameNightId, points, ct));
    }

    [McpServerTool(Name = "add_table", Destructive = true)]
    [Description("Organisers only. Add a table to the current night's draft for an offered game (offerId from get_build_tables), with its host seated. A host runs one table; a set table limit caps the tables.")]
    public static async Task<SeatingView> AddTable(IClubApi api, Guid offerId, CancellationToken ct)
    {
        var night = Answer.From(await api.GetSeatingAsync(ct));
        return Answer.From(await api.AddTableAsync(night.GameNightId, offerId, ct));
    }

    [McpServerTool(Name = "remove_table", Destructive = true)]
    [Description("Organisers only. Drop a table from the current night's draft; its people go back to not seated.")]
    public static async Task<SeatingView> RemoveTable(IClubApi api, int tableNo, CancellationToken ct)
    {
        var night = Answer.From(await api.GetSeatingAsync(ct));
        return Answer.From(await api.RemoveTableAsync(night.GameNightId, tableNo, ct));
    }

    [McpServerTool(Name = "swap_table_game", Destructive = true)]
    [Description("Organisers only. Change a draft table's game to another offered game (offerId); the players stay and that game's host takes the table.")]
    public static async Task<SeatingView> SwapTableGame(IClubApi api, int tableNo, Guid offerId, CancellationToken ct)
    {
        var night = Answer.From(await api.GetSeatingAsync(ct));
        return Answer.From(await api.SwapTableGameAsync(night.GameNightId, tableNo, offerId, ct));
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
    [Description("Organisers only. Seat or move a person to a table in the current night's draft, or unseat them by leaving tableNo out. Someone who hasn't signed up is signed up in the same step (a latecomer). A host stays at their own table; a full table refuses.")]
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

    [McpServerTool(Name = "seat_first_choices", Destructive = true, Idempotent = true)]
    [Description("Organisers only. Seat everyone not seated yet whose 1st choice is a table's game at that table, in sign-up order, until the table is full. Members see nothing until the tables are published.")]
    public static async Task<SeatingView> SeatFirstChoices(
        IClubApi api, [Description("The table number, from get_build_tables.")] int tableNo, CancellationToken ct)
    {
        var night = Answer.From(await api.GetSeatingAsync(ct));
        return Answer.From(await api.SeatFirstChoicesAsync(night.GameNightId, tableNo, ct));
    }

    [McpServerTool(Name = "set_table", Destructive = true, Idempotent = true)]
    [Description("Organisers only. Change a table in the current night's draft: who hosts it and its fewest and most players. The organiser has the final say; tables need not be full.")]
    public static async Task<SeatingView> SetTable(
        IClubApi api,
        [Description("The table number, from get_build_tables.")] int tableNo,
        [Description("The host's person id.")] Guid hostId,
        [Description("The fewest players the table runs with.")] int minPlayers,
        [Description("The most players the table seats.")] int maxPlayers,
        CancellationToken ct)
    {
        var night = Answer.From(await api.GetSeatingAsync(ct));
        return Answer.From(await api.SetTableAsync(night.GameNightId, tableNo, hostId, minPlayers, maxPlayers, ct));
    }

    [McpServerTool(Name = "set_table_players", Destructive = true, Idempotent = true)]
    [Description("Organisers only. Change a table's fewest and most players in the current night's draft; its host stays. Tables need not be full; a most below the people already seated is refused.")]
    public static async Task<SeatingView> SetTablePlayers(
        IClubApi api,
        [Description("The table number, from get_build_tables.")] int tableNo,
        [Description("The fewest players the table runs with.")] int minPlayers,
        [Description("The most players the table seats.")] int maxPlayers,
        CancellationToken ct)
    {
        var night = Answer.From(await api.GetSeatingAsync(ct));
        var table = night.Tables.FirstOrDefault(t => t.TableNo == tableNo)
            ?? throw new McpException($"There's no table {tableNo} in the draft; get_build_tables lists them.");
        return Answer.From(await api.SetTableAsync(night.GameNightId, tableNo, table.Host.Id, minPlayers, maxPlayers, ct));
    }

    [McpServerTool(Name = "list_tables_builds", ReadOnly = true, Idempotent = true)]
    [Description("Organisers only. Build tables' History for the current night, newest first: each build of the draft (a method run, a kept draft used, the tables cleared, or an earlier build restored) with when, who, the method, how many were seated, the tables and the problems. Every build is kept. restore_tables_build brings one back (buildId).")]
    public static async Task<IReadOnlyList<TablesBuildView>> ListTablesBuilds(IClubApi api, CancellationToken ct)
    {
        var night = Answer.From(await api.GetSeatingAsync(ct));
        return Answer.From(await api.GetTablesBuildsAsync(night.GameNightId, ct));
    }

    [McpServerTool(Name = "restore_tables_build", Destructive = true)]
    [Description("Organisers only. Restore an earlier build of the current night's draft from History (buildId from list_tables_builds): it becomes the draft and a new History entry records the restore, so it can be undone by restoring again. After the tables are published, members still see the published tables until they are published again.")]
    public static async Task<SeatingView> RestoreTablesBuild(
        IClubApi api, [Description("The buildId, from list_tables_builds.")] Guid buildId, CancellationToken ct)
    {
        var night = Answer.From(await api.GetSeatingAsync(ct));
        return Answer.From(await api.RestoreTablesBuildAsync(night.GameNightId, buildId, ct));
    }

    [McpServerTool(Name = "publish_tables", Destructive = true)]
    [Description("Organisers only. Publish the current night's draft tables so members see them on the club link. The first publish tells everyone seated; later ones tell only people whose seat changed. Unseated people and short tables are warnings, never a block.")]
    public static async Task<PublishView> PublishTables(IClubApi api, CancellationToken ct)
    {
        var night = Answer.From(await api.GetSeatingAsync(ct));
        return Answer.From(await api.PublishTablesAsync(night.GameNightId, ct));
    }
}
