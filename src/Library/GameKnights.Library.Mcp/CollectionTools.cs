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
    [Description("The club's collection (the club library): every game in members' BoardGameGeek collections, read by each member's BGG username, and hosts' games that are not on BGG. Each game lists who owns it and who has it on their BGG want-to-play list; members with no BGG username are not counted, and expansions are not listed as games. Filter by part of the name, complexity (Light, Medium, Heavy, Very heavy or Not rated), owner (a personId from the answer's owners) a BGG mechanism, or game types (any of Strategy, Thematic, Wargames, Family, Party, Abstract, Customizable, ChildrensGames or Unclassified; a game matches any of them); each game carries its gameTypes (empty means Unclassified); 24 games a page, page counts from 1; sort orders them (wanted, host or name).")]
    public static async Task<CollectionPageView> GetCollection(
        IClubApi api,
        CancellationToken ct,
        [Description("Part of a game's name.")] string? name = null,
        [Description("Light, Medium, Heavy, Very heavy or Not rated.")] string? complexity = null,
        [Description("An owner's personId, from the owners in an earlier answer.")] Guid? owner = null,
        [Description("A BGG mechanism, from the mechanisms in an earlier answer.")] string? mechanism = null,
        [Description("The page, from 1.")] int page = 1,
        [Description("Optional game types; a game of any of them matches: Strategy, Thematic, Wargames, Family, Party, Abstract, Customizable, ChildrensGames or Unclassified.")] string[]? gameTypes = null,
        [Description("The order: wanted (most wanted first: members wanting to play it), host (by its first owner's name) or name (A to Z, the default).")] string? sort = null) =>
        Answer.From(await api.GetCollectionAsync(name, complexity, owner, mechanism, page, gameTypes, sort, ct));

    [McpServerTool(Name = "get_my_want_to_play", ReadOnly = true, Idempotent = true)]
    [Description("Your own BoardGameGeek want-to-play list, read from BGG by the BGG username on your account, and when it was last read. Change the list on BGG; it is read again each night, or ask with sync_my_bgg_collection. Empty when you have no BGG username.")]
    public static async Task<MyWantToPlayView> GetMyWantToPlay(IClubApi api, CancellationToken ct) => Answer.From(await api.GetMyWantToPlayAsync(ct));

    [McpServerTool(Name = "sync_my_bgg_collection", Idempotent = true)]
    [Description("Ask for your BoardGameGeek collection (the games you own and your want-to-play list) to be read again. It is queued and read within a few minutes, at BGG's pace; it is not read while you wait. Needs a BGG username on your account (set_my_account).")]
    public static async Task<MyWantToPlayView> SyncMyBggCollection(IClubApi api, CancellationToken ct) => Answer.From(await api.SyncMyBggCollectionAsync(ct));
}
