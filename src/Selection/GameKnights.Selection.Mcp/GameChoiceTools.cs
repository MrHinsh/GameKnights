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
        Guid GameId, string Name, int? BggId, int MinPlayers, int MaxPlayers, int PlayingTimeMinutes, decimal Weight,
        IReadOnlyList<string> Hosts, int RankedCount, bool FitsTheNight, IReadOnlyList<string> Expansions,
        string Complexity, IReadOnlyList<string> Mechanisms, string? Description, string? BggUrl, IReadOnlyList<string> GameTypes);

    public sealed record OfferedGames(
        Guid GameNightId, DateOnly Date, bool VotingOpen, int MaxRanks, bool OkMarks, string Shown, IReadOnlyList<OfferedGame> Games, bool NoMarks = true);

    /// <summary>
    /// Your ballot as the night page's "Your ranking" shows it (board 1d, FR-101-11): the night's mode, its places (one per
    /// rank the night allows), the ranked games filling them in order, how many are still empty, and the OK and Not for me marks; or anyGame, any game in place of picks (#113, FR-021), with preferredComplexity for how heavy (FR-027).
    /// PicksFillInOrder says how the night's My picks fills places: true, its Pick button puts a game in the next place;
    /// false, it has 1st, 2nd and 3rd buttons.
    /// </summary>
    public sealed record MyPicks(Guid GameNightId, IReadOnlyList<string> Ranked, IReadOnlyList<string> Ok, IReadOnlyList<string> No, bool IsDefault, BallotView Ballot,
        string? Mode = null, int Places = 0, int PlacesEmpty = 0, IReadOnlyList<string>? RememberedOk = null, IReadOnlyList<string>? RememberedNo = null,
        IReadOnlyList<string?>? RankedByPlace = null, bool AnyGame = false, string? PreferredComplexity = null,
        bool PicksFillInOrder = false);

    [McpServerTool(Name = "list_offered_games", ReadOnly = true, Idempotent = true)]
    [Description("The games offered on a game night (nominated by the people hosting them): BoardGameGeek details, game types (gameTypes, empty means Unclassified), hosts, how many have ranked each, and whether it fits the night. Pass a gameId to set_my_picks.")]
    public static async Task<OfferedGames> ListOfferedGames(
        IClubApi api,
        [Description("The night's gameNightId from list_upcoming_nights.")] Guid gameNightId,
        [Description("Optional: only games whose name, host or a player who picked it contains this text.")] string? search = null,
        [Description("Optional complexities, any of: Light, Medium, Heavy, Very heavy, Not rated (a game with no weight).")] string[]? complexity = null,
        [Description("Optional host names, each a host's \"Your name\"; a game hosted by any of them matches.")] string[]? hosts = null,
        [Description("Optional BGG mechanisms (for example \"Tile Placement\"); a game with any of them matches.")] string[]? mechanisms = null,
        [Description("Sort: wanted (most wanted first, the default), name, complexity (lightest first), time (shortest first) or host.")] string? sort = null,
        [Description("Optional game types, any of: Strategy, Thematic, Wargames, Family, Party, Abstract, Customizable, ChildrensGames, Unclassified; a game of any of them matches.")] string[]? gameTypes = null,
        [Description("Optional: only games for at least this many players (the Players filter's 2+, 3+, 4+, 5+).")] int? players = null,
        [Description("Optional playing time: short (up to 30 minutes), medium (up to 60) or long (up to 120).")] string? playTime = null,
        [Description("Optional: true for games a host teaches at the table (\"Host teaches\"), false for the rest (\"No teach offered\").")] bool? teaching = null,
        [Description("Optional: true leaves out the games you have already picked (your own picks only).")] bool? hidePicked = null,
        CancellationToken ct = default)
    {
        // Players, playing time, teaching, "hide what I've picked" (FR-312-2) and the search are applied by the API.
        var night = Answer.From(await api.GetOfferedGamesAsync(gameNightId, new OfferedGameListFilter(players, playTime, teaching, hidePicked), search, ct));
        // The same filters and sort as the game night page and the vote screen (FR-018a).
        var finder = new OfferedGameFinder(null, complexity, hosts, mechanisms, sort ?? OfferedGameFinder.MostWanted, gameTypes);
        var shown = finder.Apply(night.OfferedGames);
        return new OfferedGames(night.GameNightId, night.Date, night.VotingOpen, night.MaxRanks, night.ShowOkMarks,
            OfferedGameFinder.Shown(shown.Count, night.OfferedTotal), shown.Select(o => new OfferedGame(
            o.Game.Id, o.Game.Name, o.Game.BggId, o.MinPlayers ?? o.Game.MinPlayers, o.MaxPlayers ?? o.Game.MaxPlayers,
            o.Game.PlayingTimeMinutes, o.Game.Weight, o.HostNames, o.RankedCount, o.FitsTheNight, o.Expansions ?? [],
            WeightBands.Of(o.Game.Weight), o.Game.Mechanisms ?? [], o.Game.Description, o.Game.BggUrl, o.Game.GameTypes ?? [])).ToList(), night.ShowNoMarks);
    }

    [McpServerTool(Name = "search_games", ReadOnly = true, Idempotent = true)]
    [Description("Find a board game to nominate, by name or a pasted BoardGameGeek link: the games the club already knows first, then BoardGameGeek's other matches. Leave clubGamesOnly out unless a quick answer from the club's saved games is wanted: with it, a game only BoardGameGeek knows is not listed, which does not mean BoardGameGeek has no such game. Returns at most 10 hits: bggId, name, year and game (image, player range, best count, playing time, weight, BGG rating, mechanisms, description, gameTypes (empty means Unclassified); null when BoardGameGeek gave none) and, for a BGG game, interest: the members who own it and who have it on their BGG want-to-play list (members with no BGG username are not counted); pass the bggId to nominate_game.")]
    public static async Task<IReadOnlyList<GameSearchHitView>> SearchGames(
        IClubApi api,
        [Description("A game name (for example \"Wingspan\") or a boardgamegeek.com link.")] string query,
        [Description("Optional game types; only games of any of them come back: Strategy, Thematic, Wargames, Family, Party, Abstract, Customizable, ChildrensGames or Unclassified.")] string[]? gameTypes = null,
        [Description("Optional order: wanted (most wanted first), host (by its first owner's name) or name (A to Z); empty lists the club's games by name, then BoardGameGeek's other matches.")] string? sort = null,
        [Description("Optional, false when left out: true answers only from the club's own saved games, at once, without asking BoardGameGeek.")] bool? clubGamesOnly = null,
        [Description("Optional, false when left out: true answers only with BoardGameGeek's other games, to add to an answer already had with clubGamesOnly. The count is of those that would follow the club's games within the 10, so few or none does not mean BoardGameGeek has no more; a link to a game the club knows gives none. Not with clubGamesOnly: both together are refused.")] bool? otherBggGamesOnly = null,
        CancellationToken ct = default) => Answer.From(await api.SearchGamesAsync(query, gameTypes, sort, clubGamesOnly ?? false, otherBggGamesOnly ?? false, ct));

    [McpServerTool(Name = "get_my_nominations", ReadOnly = true, Idempotent = true)]
    [Description("The current night's host call: whether it is open (the phase whose purpose is HostCall, whatever its mode calls it), how many games you may nominate, and the games you have nominated to host, by number (which of your games each is, from 1; it stays when another is withdrawn or marked preferred), with player range, expansions, how players learn it, its tutorial link, needsTeach: how many voters said they need a teach for it, never who, and points: its points so far from the ballots with the night's points per rank, shown only to its host.")]
    public static async Task<HostCallView> GetMyNominations(IClubApi api, CancellationToken ct) =>
        Answer.From(await api.GetHostCallAsync(includePoints: true, ct));

    [McpServerTool(Name = "nominate_game")]
    [Description("Nominate a game for a night (you bring it and host its table). Nominating signs you up for the night, and the game counts as one of your picks. Only while that night's host call is open, and up to the club's limit. Hosts count towards the night's limit: if you aren't coming yet, it is refused with night-full when the night has no room, else with already-waiting if you are on its waiting list or people-waiting if other people are, and nothing is saved (use wait_for_place). Your games are numbered from 1: give a number to put the game there, which withdraws the one that has it once nothing refuses the new one (replacedNominationId says which it was); left out, it takes the lowest free number and replaces nothing. A number outside 1 to the most games a host may bring is refused with nomination-number-invalid. Give one of: bggId (from search_games), gameId (a club game from search_games, such as one not on BGG added before), or name with minPlayers, maxPlayers and playingTimeMinutes for a game that is not on BoardGameGeek (weight, link, imageUrl and gameTypes optional); that game is saved in the club's games so anyone can nominate it again.")]
    public static async Task<HostCallView> NominateGame(
        IClubApi api,
        [Description("The night's gameNightId from list_upcoming_nights.")] Guid gameNightId,
        [Description("True to mark it as the game you would most like to run.")] bool preferred,
        [Description("The game's BoardGameGeek id, from search_games.")] int? bggId = null,
        [Description("A club game's id, from search_games (game.id), for a game not on BGG added before.")] Guid? gameId = null,
        [Description("Not on BGG: the game's name.")] string? name = null,
        [Description("Not on BGG: the fewest players.")] int? minPlayers = null,
        [Description("Not on BGG: the most players.")] int? maxPlayers = null,
        [Description("Not on BGG: the playing time in minutes.")] int? playingTimeMinutes = null,
        [Description("Not on BGG, optional: weight from 1 (light) to 5 (heavy).")] decimal? weight = null,
        [Description("Not on BGG, optional: a link about the game.")] string? link = null,
        [Description("Not on BGG, optional: a picture's address.")] string? imageUrl = null,
        [Description("Not on BGG, optional: its game types, any of Strategy, Thematic, Wargames, Family, Party, Abstract, Customizable, ChildrensGames; none means Unclassified.")] string[]? gameTypes = null,
        [Description("Optional: which of your games it is, from 1; one in use is replaced.")] int? number = null,
        CancellationToken ct = default) =>
        Answer.From(await api.NominateAsync(gameNightId, new GameChoiceInput(bggId, gameId,
            name is null ? null : new OwnGameInput(name, minPlayers ?? 0, maxPlayers ?? 0, playingTimeMinutes ?? 0, weight, link, imageUrl, gameTypes)), preferred, number, includePoints: true, ct));

    [McpServerTool(Name = "edit_game", Idempotent = true)]
    [Description("Change a game you added that is not on BoardGameGeek: its name, player range, playing time, and optional weight, link, picture and game types. Refused for a BGG game or a game someone else added. The gameId is in get_my_nominations (game.id).")]
    public static async Task<HostCallView> EditGame(
        IClubApi api,
        [Description("The night's gameNightId, whose host call comes back.")] Guid gameNightId,
        [Description("The game's id.")] Guid gameId,
        [Description("The game's name.")] string name,
        [Description("The fewest players.")] int minPlayers,
        [Description("The most players.")] int maxPlayers,
        [Description("The playing time in minutes.")] int playingTimeMinutes,
        [Description("Optional: weight from 1 (light) to 5 (heavy); leave out for no weight.")] decimal? weight = null,
        [Description("Optional: a link about the game.")] string? link = null,
        [Description("Optional: a picture's address.")] string? imageUrl = null,
        [Description("Optional: its game types, any of Strategy, Thematic, Wargames, Family, Party, Abstract, Customizable, ChildrensGames; none means Unclassified.")] string[]? gameTypes = null,
        CancellationToken ct = default) =>
        Answer.From(await api.EditGameAsync(gameNightId, gameId, new OwnGameInput(name, minPlayers, maxPlayers, playingTimeMinutes, weight, link, imageUrl, gameTypes), includePoints: true, ct));

    [McpServerTool(Name = "withdraw_nomination", Destructive = true, Idempotent = true)]
    [Description("Take back one of your own nominations while the host call is open. The nominationId is in get_my_nominations.")]
    public static async Task<HostCallView> WithdrawNomination(
        IClubApi api,
        [Description("The night's gameNightId.")] Guid gameNightId,
        [Description("The nominationId from get_my_nominations.")] Guid nominationId,
        CancellationToken ct) => Answer.From(await api.WithdrawNominationAsync(gameNightId, nominationId, includePoints: true, ct));

    [McpServerTool(Name = "mark_preferred_nomination", Idempotent = true)]
    [Description("Mark one of your nominations as the game you would most like to run on that night. No game is preferred until you mark one, and withdrawing it leaves none preferred.")]
    public static async Task<HostCallView> MarkPreferred(
        IClubApi api,
        [Description("The night's gameNightId.")] Guid gameNightId,
        [Description("The nominationId from get_my_nominations.")] Guid nominationId,
        CancellationToken ct) => Answer.From(await api.MarkPreferredAsync(gameNightId, nominationId, includePoints: true, ct));

    [McpServerTool(Name = "set_nomination_players", Idempotent = true)]
    [Description("Set how many players your nominated game runs for (BoardGameGeek's range is the default, not a limit: at least one player, and the fewest no more than the most). Until voting closes; after that only an organiser can change it (refused with voting-closed).")]
    public static async Task<HostCallView> SetPlayers(
        IClubApi api,
        [Description("The night's gameNightId.")] Guid gameNightId,
        [Description("The nominationId from get_my_nominations.")] Guid nominationId,
        [Description("Fewest players.")] int minPlayers,
        [Description("Most players.")] int maxPlayers,
        CancellationToken ct) => Answer.From(await api.SetPlayersAsync(gameNightId, nominationId, minPlayers, maxPlayers, includePoints: true, ct));

    [McpServerTool(Name = "add_expansion")]
    [Description("Add an expansion you will bring to one of your nominations: one from BoardGameGeek's list for the game (its bggId, listed as Available in get_my_nominations) or a name in free text. Until voting closes; after that only an organiser can change it.")]
    public static async Task<HostCallView> AddExpansion(
        IClubApi api,
        [Description("The night's gameNightId.")] Guid gameNightId,
        [Description("The nominationId from get_my_nominations.")] Guid nominationId,
        [Description("The expansion's name.")] string name,
        [Description("The expansion's BoardGameGeek id, when it is one of the Available ones; omit for free text.")] int? bggId,
        CancellationToken ct) => Answer.From(await api.AddExpansionAsync(gameNightId, nominationId, bggId, name, includePoints: true, ct));

    [McpServerTool(Name = "remove_expansion", Destructive = true, Idempotent = true)]
    [Description("Remove an expansion from one of your nominations, by its name. Until voting closes; after that only an organiser can change it.")]
    public static async Task<HostCallView> RemoveExpansion(
        IClubApi api,
        [Description("The night's gameNightId.")] Guid gameNightId,
        [Description("The nominationId from get_my_nominations.")] Guid nominationId,
        [Description("The expansion's name, as shown in get_my_nominations.")] string name,
        CancellationToken ct) => Answer.From(await api.RemoveExpansionAsync(gameNightId, nominationId, name, includePoints: true, ct));

    [McpServerTool(Name = "set_nomination_teaching", Idempotent = true)]
    [Description("Say how players learn one of your nominated games: WatchVideo (\"Watch a video\", the default), WillingToTeach (\"Willing to teach\": you teach at the table) or MustWatchVideo (\"Must watch a video\" before coming). A suggestion only; nothing is blocked by it.")]
    public static async Task<HostCallView> SetNominationTeaching(
        IClubApi api,
        [Description("The night's gameNightId.")] Guid gameNightId,
        [Description("The nominationId from get_my_nominations.")] Guid nominationId,
        [Description("WatchVideo, WillingToTeach or MustWatchVideo.")] string teaching,
        CancellationToken ct) => Answer.From(await api.SetTeachingAsync(gameNightId, nominationId, teaching, includePoints: true, ct));

    [McpServerTool(Name = "set_table_teach", Idempotent = true)]
    [Description("Turn table teach on or off for your own table (one of your nominations), overriding the club's teaching policy for that table only. Organisers can set it for any table, as on Build tables' Teaching (the offerId from get_build_tables is the nominationId). Pass no value (null) to go back to the club's policy.")]
    public static async Task<HostCallView> SetTableTeach(
        IClubApi api,
        [Description("The night's gameNightId.")] Guid gameNightId,
        [Description("The nominationId from get_my_nominations.")] Guid nominationId,
        [Description("true for on, false for off, null for the club's policy.")] bool? on,
        CancellationToken ct) => Answer.From(await api.SetTableTeachAsync(gameNightId, nominationId, on, includePoints: true, ct));

    [McpServerTool(Name = "set_tutorial_link", Idempotent = true)]
    [Description("Give a tutorial link (a video or rules walkthrough, starting https://) for one of your nominated games; players see it with the game and on the published tables. Organisers can set it for any table, as on Build tables' Teaching (the offerId from get_build_tables is the nominationId). Pass an empty link to remove it.")]
    public static async Task<HostCallView> SetTutorialLink(
        IClubApi api,
        [Description("The night's gameNightId.")] Guid gameNightId,
        [Description("The nominationId from get_my_nominations.")] Guid nominationId,
        [Description("The web address, or empty to remove it.")] string? tutorialLink,
        CancellationToken ct) => Answer.From(await api.SetTutorialLinkAsync(gameNightId, nominationId, tutorialLink, includePoints: true, ct));

    [McpServerTool(Name = "get_my_picks", ReadOnly = true, Idempotent = true)]
    [Description("Your picks for a night, as the night page's \"Your ranking\" shows them: the night's mode, its places (one per rank it allows) and how many are empty, the games you ranked, in order, the ones you are OK to play and the ones not for you, and rememberedOk / rememberedNo: your last OK or Not for me on games offered with no mark tonight (\"OK from last time\"; only you see them, and they are not on your picks until you set them). rankedByPlace and ballot.places hold each pick in its own place, empty where there is none, and a pick counts as the place it holds: a 3rd alone is a 3rd. anyGame is true when you said you will play any game, in place of picks; preferredComplexity then says how heavy you would like it (Light, Medium, or Heavy, which takes in very heavy), null for no preference. If you host and have not changed them, your picks are your own nominations, preferred first and then by number (ballot.isDefault is true). picksFillInOrder says how My picks fills places: true, its Pick button puts a game in the next place; false, it has 1st, 2nd and 3rd buttons. Refused when the night can't be read.")]
    public static async Task<MyPicks> GetMyPicks(
        IClubApi api,
        [Description("The night's gameNightId.")] Guid gameNightId,
        CancellationToken ct)
    {
        var toPick = Answer.From(await api.GetOfferedGamesToPickAsync(gameNightId, ct));
        var ballot = Answer.From(await api.GetMyBallotAsync(gameNightId, includeRemembered: true, ct));
        return Named(gameNightId, toPick, ballot);
    }

    [McpServerTool(Name = "set_my_picks", Idempotent = true)]
    [Description("Set your picks for a night while voting is open, replacing any you had (a host's default picks included); everything the night page's Pick, OK, Not for me, up, down and remove do is done by sending the whole ballot again: up to the night's most-ranks games in order of preference, and, where list_offered_games says okAndNoMarks, any others you would be OK to play and any that are not for you. Or anyGame true, to play any game in place of picks: it clears your ranks, OK marks and teach answers, keeps your Not for me marks, and is refused with any-game-with-picks if sent with a ranked or OK game; ranking a game or marking one OK later replaces it, and withdrawing from the night clears it. With anyGame true you may say how heavy in preferredComplexity: you are seated at a game of that weight if one has room, else the closest. You must be registered for the night. Use gameIds from list_offered_games. The games are sent in exact places on every night; the answer's picksFillInOrder says how My picks fills places (true: Pick puts a game in the next place; false: 1st, 2nd and 3rd buttons). Refused, saving nothing, when the night can't be read.")]
    public static async Task<MyPicks> SetMyPicks(
        IClubApi api,
        [Description("The night's gameNightId.")] Guid gameNightId,
        [Description("The gameIds you want most, best first. Each entry is that exact place (1st, 2nd, 3rd), on every kind of night: send 00000000-0000-0000-0000-000000000000 for an empty place, so [empty, empty, gameId] picks a game 3rd only.")] Guid[] ranked,
        [Description("Further gameIds you would be OK to play, in any order; may be empty.")] Guid[]? ok,
        [Description("gameIds that are not for you (\"Not for me\"); may be empty.")] Guid[]? no = null,
        [Description("true: any game, in place of picks (send no ranked or OK games); false clears it; left out, a ranked or OK game replaces it.")] bool? anyGame = null,
        [Description("How heavy you would like any game: Light, Medium, or Heavy, which takes in very heavy. Only with anyGame true, else refused with complexity-without-any-game; any other value is refused with complexity-unknown. Left out with anyGame true, no preference is stated and any you had is cleared.")] string? preferredComplexity = null,
        CancellationToken ct = default)
    {
        // Read first: when what can be picked can't be read, nothing is saved.
        var toPick = Answer.From(await api.GetOfferedGamesToPickAsync(gameNightId, ct));
        var ballot = Answer.From(await api.SaveMyBallotAsync(gameNightId, new BallotInput(ranked, ok ?? [], no ?? [], AnyGame: anyGame, PreferredComplexity: preferredComplexity), ct));
        return Named(gameNightId, toPick, ballot);
    }

    private static MyPicks Named(Guid night, OfferedGamesToPickView toPick, BallotView ballot)
    {
        string Name(Guid id) => toPick.OfferedGames.FirstOrDefault(g => g.Id == id)?.Name ?? id.ToString();
        var places = toPick.MaxRanks;
        return new MyPicks(night, ballot.Ranks.Select(Name).ToList(), ballot.Ok.Select(Name).ToList(), ballot.No.Select(Name).ToList(), ballot.IsDefault, ballot,
            toPick.Mode, places, Math.Max(0, places - ballot.Ranks.Count),
            (ballot.RememberedOk ?? []).Select(Name).ToList(), (ballot.RememberedNo ?? []).Select(Name).ToList(),
            (ballot.Places ?? ballot.Ranks).Select(g => g == Guid.Empty ? null : Name(g)).ToList(), ballot.AnyGame, PreferredComplexity: ballot.PreferredComplexity,
            PicksFillInOrder: toPick.PicksFillInOrder);
    }
}
