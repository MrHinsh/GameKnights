using System.ComponentModel;
using GameKnights.Api.Client;
using GameKnights.Api.Client.Screens;
using GameKnights.Library.Contracts;
using GameKnights.Selection.Contracts;
using ModelContextProtocol.Server;

namespace GameKnights.Selection.Mcp;

/// <summary>
/// Choosing what is played, for an AI assistant: the games offered on a night, nominating a game to host
/// (found on BoardGameGeek), and your own picks.
/// </summary>
[McpServerToolType]
public sealed class GameChoiceTools
{
    /// <summary>A game offered on a night, with what an assistant needs to help someone choose.</summary>
    public sealed record OfferedGame(
        Guid GameId, string Name, int BggId, int MinPlayers, int MaxPlayers, int PlayingTimeMinutes, decimal Weight,
        IReadOnlyList<string> Hosts, int RankedCount, bool FitsTheNight, IReadOnlyList<string> Expansions);

    public sealed record OfferedGames(Guid GameNightId, DateOnly Date, bool VotingOpen, int MaxRanks, IReadOnlyList<OfferedGame> Games);

    public sealed record MyPicks(Guid GameNightId, IReadOnlyList<string> Ranked, IReadOnlyList<string> Ok, BallotView Ballot);

    [McpServerTool(Name = "list_offered_games", ReadOnly = true, Idempotent = true)]
    [Description("The games offered on a game night (nominated by the people hosting them): BoardGameGeek details, hosts, how many have ranked each, and whether it fits the night. Pass a gameId to set_my_picks.")]
    public static async Task<OfferedGames> ListOfferedGames(
        IClubApi api,
        [Description("The night's gameNightId from list_upcoming_nights.")] Guid gameNightId,
        CancellationToken ct)
    {
        var night = Answer.From(await api.GetMyNightAsync(gameNightId, ct));
        return new OfferedGames(night.GameNightId, night.Date, night.VotingOpen, night.MaxRanks, night.OfferedGames.Select(o => new OfferedGame(
            o.Game.Id, o.Game.Name, o.Game.BggId, o.MinPlayers ?? o.Game.MinPlayers, o.MaxPlayers ?? o.Game.MaxPlayers,
            o.Game.PlayingTimeMinutes, o.Game.Weight, o.HostNames, o.RankedCount, o.FitsTheNight, o.Expansions ?? [])).ToList());
    }

    [McpServerTool(Name = "search_games", ReadOnly = true, Idempotent = true)]
    [Description("Find a board game to nominate, by name or a pasted BoardGameGeek link: the club's cached games first, then BoardGameGeek. Returns bggId, name and year; pass the bggId to nominate_game.")]
    public static async Task<IReadOnlyList<GameSearchHitView>> SearchGames(
        IClubApi api,
        [Description("A game name (for example \"Wingspan\") or a boardgamegeek.com link.")] string query,
        CancellationToken ct) => Answer.From(await api.SearchGamesAsync(query, ct));

    [McpServerTool(Name = "get_my_nominations", ReadOnly = true, Idempotent = true)]
    [Description("The current night's host call: whether it is open, how many games you may nominate, and the games you have nominated to host (with player range and expansions).")]
    public static async Task<HostCallView> GetMyNominations(IClubApi api, CancellationToken ct) =>
        Answer.From(await api.GetHostCallAsync(ct));

    [McpServerTool(Name = "nominate_game")]
    [Description("Offer to host a game on a night (you bring and teach it). Only while that night's host call is open, and up to the club's limit. Find the bggId with search_games first.")]
    public static async Task<HostCallView> NominateGame(
        IClubApi api,
        [Description("The night's gameNightId from list_upcoming_nights.")] Guid gameNightId,
        [Description("The game's BoardGameGeek id, from search_games.")] int bggId,
        [Description("True to mark it as the game you would most like to run.")] bool preferred,
        CancellationToken ct) => Answer.From(await api.NominateAsync(gameNightId, bggId, preferred, ct));

    [McpServerTool(Name = "withdraw_nomination", Destructive = true, Idempotent = true)]
    [Description("Take back one of your own nominations while the host call is open. The nominationId is in get_my_nominations.")]
    public static async Task<HostCallView> WithdrawNomination(
        IClubApi api,
        [Description("The night's gameNightId.")] Guid gameNightId,
        [Description("The nominationId from get_my_nominations.")] Guid nominationId,
        CancellationToken ct) => Answer.From(await api.WithdrawNominationAsync(gameNightId, nominationId, ct));

    [McpServerTool(Name = "mark_preferred_nomination", Idempotent = true)]
    [Description("Mark one of your nominations as the game you would most like to run on that night.")]
    public static async Task<HostCallView> MarkPreferred(
        IClubApi api,
        [Description("The night's gameNightId.")] Guid gameNightId,
        [Description("The nominationId from get_my_nominations.")] Guid nominationId,
        CancellationToken ct) => Answer.From(await api.MarkPreferredAsync(gameNightId, nominationId, ct));

    [McpServerTool(Name = "set_nomination_players", Idempotent = true)]
    [Description("Set how many players your nominated game runs for (within BoardGameGeek's range, or up to what a chosen expansion allows).")]
    public static async Task<HostCallView> SetPlayers(
        IClubApi api,
        [Description("The night's gameNightId.")] Guid gameNightId,
        [Description("The nominationId from get_my_nominations.")] Guid nominationId,
        [Description("Fewest players.")] int minPlayers,
        [Description("Most players.")] int maxPlayers,
        CancellationToken ct) => Answer.From(await api.SetPlayersAsync(gameNightId, nominationId, minPlayers, maxPlayers, ct));

    [McpServerTool(Name = "add_expansion")]
    [Description("Add an expansion you will bring to one of your nominations: one from BoardGameGeek's list for the game (its bggId, listed as Available in get_my_nominations) or a name in free text.")]
    public static async Task<HostCallView> AddExpansion(
        IClubApi api,
        [Description("The night's gameNightId.")] Guid gameNightId,
        [Description("The nominationId from get_my_nominations.")] Guid nominationId,
        [Description("The expansion's name.")] string name,
        [Description("The expansion's BoardGameGeek id, when it is one of the Available ones; omit for free text.")] int? bggId,
        CancellationToken ct) => Answer.From(await api.AddExpansionAsync(gameNightId, nominationId, bggId, name, ct));

    [McpServerTool(Name = "remove_expansion", Destructive = true, Idempotent = true)]
    [Description("Remove an expansion from one of your nominations, by its name.")]
    public static async Task<HostCallView> RemoveExpansion(
        IClubApi api,
        [Description("The night's gameNightId.")] Guid gameNightId,
        [Description("The nominationId from get_my_nominations.")] Guid nominationId,
        [Description("The expansion's name, as shown in get_my_nominations.")] string name,
        CancellationToken ct) => Answer.From(await api.RemoveExpansionAsync(gameNightId, nominationId, name, ct));

    [McpServerTool(Name = "set_nomination_teaching", Idempotent = true)]
    [Description("Say how players learn one of your nominated games: WatchVideo (\"Watch a video\", the default), WillingToTeach (\"Willing to teach\": you teach at the table) or MustWatchVideo (\"Must watch a video\" before coming). A suggestion only; nothing is blocked by it.")]
    public static async Task<HostCallView> SetNominationTeaching(
        IClubApi api,
        [Description("The night's gameNightId.")] Guid gameNightId,
        [Description("The nominationId from get_my_nominations.")] Guid nominationId,
        [Description("WatchVideo, WillingToTeach or MustWatchVideo.")] string teaching,
        CancellationToken ct) => Answer.From(await api.SetTeachingAsync(gameNightId, nominationId, teaching, ct));

    [McpServerTool(Name = "set_tutorial_link", Idempotent = true)]
    [Description("Give a tutorial link (a video or rules walkthrough, starting https://) for one of your nominated games; players see it with the game and on the published tables. Pass an empty link to remove it.")]
    public static async Task<HostCallView> SetTutorialLink(
        IClubApi api,
        [Description("The night's gameNightId.")] Guid gameNightId,
        [Description("The nominationId from get_my_nominations.")] Guid nominationId,
        [Description("The web address, or empty to remove it.")] string? tutorialLink,
        CancellationToken ct) => Answer.From(await api.SetTutorialLinkAsync(gameNightId, nominationId, tutorialLink, ct));

    [McpServerTool(Name = "get_my_picks", ReadOnly = true, Idempotent = true)]
    [Description("Your picks for a night: the games you ranked, in order, and the ones you are OK to play.")]
    public static async Task<MyPicks> GetMyPicks(
        IClubApi api,
        [Description("The night's gameNightId.")] Guid gameNightId,
        CancellationToken ct)
    {
        var ballot = Answer.From(await api.GetMyBallotAsync(gameNightId, ct));
        return await NamedAsync(api, gameNightId, ballot, ct);
    }

    [McpServerTool(Name = "set_my_picks", Idempotent = true)]
    [Description("Set your picks for a night while voting is open, replacing any you had: up to the night's most-ranks games in order of preference, and any others you would be OK to play. You must be registered for the night. Use gameIds from list_offered_games.")]
    public static async Task<MyPicks> SetMyPicks(
        IClubApi api,
        [Description("The night's gameNightId.")] Guid gameNightId,
        [Description("The gameIds you want most, best first.")] Guid[] ranked,
        [Description("Further gameIds you would be OK to play, in any order; may be empty.")] Guid[]? ok,
        CancellationToken ct)
    {
        var ballot = Answer.From(await api.SaveMyBallotAsync(gameNightId, new BallotInput(ranked, ok ?? [], []), ct));
        return await NamedAsync(api, gameNightId, ballot, ct);
    }

    private static async Task<MyPicks> NamedAsync(IClubApi api, Guid night, BallotView ballot, CancellationToken ct)
    {
        var offered = (await api.GetMyNightAsync(night, ct)).Value?.OfferedGames ?? [];
        string Name(Guid id) => offered.FirstOrDefault(o => o.Game.Id == id)?.Game.Name ?? id.ToString();
        return new MyPicks(night, ballot.Ranks.Select(Name).ToList(), ballot.Ok.Select(Name).ToList(), ballot);
    }
}
