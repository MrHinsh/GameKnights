using System.ComponentModel;
using GameKnights.Api.Client;
using GameKnights.Library.Contracts;
using ModelContextProtocol.Server;

namespace GameKnights.Library.Mcp;

/// <summary>Library's journeys for an AI assistant: the club's Collection and your own BGG want-to-play list.</summary>
[McpServerToolType]
public sealed class CollectionTools
{
    [McpServerTool(Name = "get_collection", ReadOnly = true, Idempotent = true)]
    [Description("The club's collection (the club library): every game in members' BoardGameGeek collections, read by each member's BGG username, and hosts' games that are not on BGG. Each game lists who owns it and who has it on their BGG want-to-play list; members with no BGG username are not counted, and expansions are not listed as games. Filter by part of the name, complexities (any of Light, Medium, Heavy, Very heavy or Not rated), owners (personIds; ask for them with includeOwners), BGG mechanisms (ask for them with includeMechanisms), or game types (any of Strategy, Thematic, Wargames, Family, Party, Abstract, Customizable, ChildrensGames or Unclassified); each filter takes several values and a game matches any of them, and must match every filter given; each game carries its gameTypes (empty means Unclassified); players and playTime keep games for that many players and up to that long; 24 games a page, or pageSize 25 or 50, page counts from 1 and a page past the end gives the last; matching is how many games match; sort orders them (wanted, host or name).")]
    public static async Task<CollectionPageView> GetCollection(
        IClubApi api,
        CancellationToken ct,
        [Description("Part of a game's name.")] string? name = null,
        [Description("One complexity: Light, Medium, Heavy, Very heavy or Not rated. For several, use complexities.")] string? complexity = null,
        [Description("One owner's personId, from the owners in an earlier answer. For several, use owners.")] Guid? owner = null,
        [Description("One BGG mechanism, from the mechanisms in an earlier answer. For several, use mechanisms.")] string? mechanism = null,
        [Description("The page, from 1.")] int page = 1,
        [Description("Optional game types; a game of any of them matches: Strategy, Thematic, Wargames, Family, Party, Abstract, Customizable, ChildrensGames or Unclassified.")] string[]? gameTypes = null,
        [Description("The order: wanted (most wanted first: members wanting to play it), host (by its first owner's name) or name (A to Z, the default).")] string? sort = null,
        [Description("Optional complexities; a game of any of them matches: Light, Medium, Heavy, Very heavy or Not rated. Added to complexity.")] string[]? complexities = null,
        [Description("Optional owners' personIds, from the owners in an earlier answer; a game any of them owns matches. Added to owner.")] Guid[]? owners = null,
        [Description("Optional BGG mechanisms, from the mechanisms in an earlier answer; a game with any of them matches. Added to mechanism.")] string[]? mechanisms = null,
        [Description("Part of a game's name; the same as name.")] string? search = null,
        [Description("Games per page, 25 or 50; anything else is refused. Leave out for 24.")] int? pageSize = null,
        [Description("Only games for at least this many players, as 4.")] int? players = null,
        [Description("Only games up to this long: short (30 minutes), medium (60) or long (120).")] string? playTime = null,
        [Description("True to be given the BGG mechanisms to filter by. Leave out when you don't need them.")] bool includeMechanisms = false,
        [Description("True to be given the owners to filter by, with their personIds. Each game says who owns it either way.")] bool includeOwners = false) =>
        Answer.From(await api.GetCollectionAsync(
            string.IsNullOrWhiteSpace(search) ? name : search, Both(complexity, complexities), Both(owner, owners), Both(mechanism, mechanisms), page, gameTypes, sort,
            pageSize, players, playTime, includeMechanisms: includeMechanisms, includeOwners: includeOwners, ct: ct));

    [McpServerTool(Name = "get_club_want_to_play", ReadOnly = true, Idempotent = true)]
    [Description("The games members want to play: every game on their BoardGameGeek want-to-play lists, games nobody owns included, most wanted first and then by name, each with who wants it (count them for how many). For club members. Members with no BGG username have no list here. 24 games a page, or pageSize 25 or 50; page counts from 1 and a page past the end gives the last; total is how many games match. Members change their own list on BGG; it is read about once a day.")]
    public static async Task<ClubWantToPlayView> GetClubWantToPlay(
        IClubApi api,
        CancellationToken ct,
        [Description("Part of a game's name.")] string? search = null,
        [Description("The page, from 1.")] int page = 1,
        [Description("Games per page, 25 or 50; anything else is refused. Leave out for 24.")] int? pageSize = null) =>
        Answer.From(await api.GetClubWantToPlayAsync(search: search, page: page, pageSize: pageSize, ct: ct));

    /// <summary>The single value (kept for existing callers) and the list, together.</summary>
    internal static string[] Both(string? one, string[]? many) => [.. (one is { } o ? new[] { o } : []).Concat(many ?? [])];

    internal static Guid[] Both(Guid? one, Guid[]? many) => [.. (one is { } o ? new[] { o } : []).Concat(many ?? [])];

    [McpServerTool(Name = "get_my_want_to_play", ReadOnly = true, Idempotent = true)]
    [Description("Your own BoardGameGeek want-to-play list, read from BGG by the BGG username on your account, and when it was last read. Change the list on BGG; it is read again about once a day, or ask with sync_my_bgg_collection. Empty when you have no BGG username.")]
    public static async Task<MyWantToPlayView> GetMyWantToPlay(IClubApi api, CancellationToken ct) => Answer.From(await api.GetMyWantToPlayAsync(includeGames: true, ct));

    [McpServerTool(Name = "sync_my_bgg_collection", Idempotent = true)]
    [Description("Ask for your BoardGameGeek collection (the games you own and your want-to-play list) to be read again. It is queued and read within a few minutes, at BGG's pace; it is not read while you wait. Needs a BGG username on your account (set_my_account).")]
    public static async Task<MyWantToPlayView> SyncMyBggCollection(IClubApi api, CancellationToken ct) => Answer.From(await api.SyncMyBggCollectionAsync(includeGames: true, ct));
}
