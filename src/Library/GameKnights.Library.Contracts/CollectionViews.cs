using System.Text.Json.Serialization;
using GameKnights.SharedKernel;

namespace GameKnights.Library.Contracts;

/// <summary>
/// A game's interest in the club, from members' BGG collections (board 7 v2, board 21 v2): who owns it and
/// who has it on their BGG want-to-play list. Members with no BGG username are not counted.
/// </summary>
public sealed record ClubInterestView(IReadOnlyList<string> Owners, IReadOnlyList<string> WantToPlay)
{
    public int OwnedBy => Owners.Count;

    public static ClubInterestView None { get; } = new([], []);

    public static ClubInterestView From(ClubInterestDto? i) =>
        i is null ? None : new(i.Owners.Select(o => o.Name).ToList(), i.WantToPlay.Select(w => w.Name).ToList());

    /// <summary>Search hits with each BGG game's interest added (board 7 v2's "Want to play: n" and "Owned by: n members").</summary>
    public static async Task<IReadOnlyList<GameSearchHitView>> AddToAsync(IClubCollection collection, IReadOnlyList<GameSearchHitView> hits, CancellationToken ct)
    {
        var interest = await collection.InterestAsync(hits.Where(h => h.BggId is not null).Select(h => h.BggId!.Value).ToList(), ct);
        return hits.Select(h => h.BggId is { } id ? h with { Interest = From(interest.GetValueOrDefault(id)) } : h).ToList();
    }
}

/// <summary>A member, for the Collection's owner filter.</summary>
public sealed record CollectionOwnerView(Guid Id, string Name);

/// <summary>One game in the Collection (board 21): details (null while BGG's are on the way), owners, want-to-play.</summary>
public sealed record CollectionGameView(int? BggId, string Name, GameView? Game, ClubInterestView Interest, string? AddedBy, string Complexity)
{
    public string? BggUrl => BggId is { } id ? $"https://boardgamegeek.com/boardgame/{id}" : null;
}

/// <summary>How many games the Collection's filters would show.</summary>
public sealed record CollectionCountView(int Matching);

/// <summary>A page of the Collection. The owners and the mechanisms to filter by are left out unless asked for.</summary>
public sealed record CollectionPageView(
    IReadOnlyList<CollectionGameView> Games,
    int Total,
    int Matching,
    int Page,
    int PageSize,
    IReadOnlyList<string> Complexities,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<CollectionOwnerView>? Owners = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<string>? Mechanisms = null)
{
    public bool HasNext => Page * PageSize < Matching;

    public static CollectionPageView From(CollectionPageDto p, IReadOnlyList<string> complexities, Func<decimal, string> band) =>
        new(
            p.Games.Select(g => new CollectionGameView(
                g.BggId, g.Name, g.Game is { } d ? GameSearchHitView.ToView(d) : null, ClubInterestView.From(g.Interest), g.AddedBy?.Name, band(g.Game?.Weight ?? 0m))).ToList(),
            p.Total, p.Matching, p.Page, p.PageSize, complexities,
            p.Owners?.Select(o => new CollectionOwnerView(o.Id.Value, o.Name)).ToList(),
            p.Mechanisms);
}

/// <summary>One game members want to play: its details (null while BGG's are on the way) and who has it on their BGG want-to-play list.</summary>
public sealed record WantToPlayGameView(int BggId, string Name, GameView? Game, IReadOnlyList<string> WantToPlay);

/// <summary>A page of the games members want to play, most wanted first and then by name; total counts every game that matches.</summary>
public sealed record ClubWantToPlayView(IReadOnlyList<WantToPlayGameView> Games, int Total, int Page, int PageSize)
{
    public static ClubWantToPlayView From(WantToPlayPageDto p) =>
        new([.. p.Games.Select(g => new WantToPlayGameView(
                g.BggId, g.Name, g.Game is { } d ? GameSearchHitView.ToView(d) : null, [.. g.WantToPlay.Select(w => w.Name)]))],
            p.Total, p.Page, p.PageSize);
}

/// <summary>A member's own BGG want-to-play list (board 22 v2), its games left out unless asked for, and how their collection sync stands.</summary>
public sealed record MyWantToPlayView(
    string? BggUsername, [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<string>? Games,
    string? SyncState, DateTimeOffset? LastSyncedAt, string? Problem)
{
    public string? BggListUrl => BggUsername is { Length: > 0 } u ? $"https://boardgamegeek.com/collection/user/{Uri.EscapeDataString(u)}?wanttoplay=1" : null;

    public static MyWantToPlayView From(CollectionSyncDto? sync, IReadOnlyList<string>? games) =>
        new(sync?.BggUsername, games, sync?.State, sync?.LastSyncedAt, sync?.Problem);

    /// <summary>
    /// The view as its member may see it: the BGG username, and so its profile link, only when it is the member's own
    /// (on their account). A collection that came with a claimed or merged name, such as an anonymised scenario
    /// person's, never shows that person's username. Just after they save or change their own, before its first read is
    /// recorded, it is theirs and waiting to be read, with no games: those recorded are another username's.
    /// </summary>
    public MyWantToPlayView ShownTo(string? ownBggUsername) =>
        string.IsNullOrWhiteSpace(ownBggUsername) ? this with { BggUsername = null } :
        string.Equals(BggUsername, ownBggUsername.Trim(), StringComparison.OrdinalIgnoreCase) ? this :
        new(ownBggUsername.Trim(), Games is null ? null : [], "Queued", null, null);
}

/// <summary>Turns a PersonId-carrying owner filter into the query the port takes.</summary>
public static class CollectionQuery
{
    public static CollectionFilter Filter(
        string? name, IReadOnlyCollection<string>? complexities, IReadOnlyCollection<Guid>? owners, IReadOnlyCollection<string>? mechanisms, int? page,
        IReadOnlyCollection<string>? gameTypes = null, string? sort = null) =>
        new(name, Values(complexities), [.. (owners ?? []).Distinct().Select(o => new PersonId(o))], Values(mechanisms), page ?? 1,
            GameTypes.NormaliseChoices(gameTypes), GameSorts.Parse(sort));

    /// <summary>The playing-time bands (FR-312-2): short up to 30 minutes, medium up to 60, long up to 120; else null.</summary>
    public static int? PlayTimeMinutes(string? band) => band?.Trim().ToLowerInvariant() switch
    {
        "short" or "30" => 30,
        "medium" or "60" => 60,
        "long" or "120" => 120,
        _ => null,
    };

    /// <summary>The values chosen, trimmed, blanks and repeats left out.</summary>
    public static IReadOnlyList<string> Values(IEnumerable<string?>? values) =>
        [.. (values ?? []).Where(v => !string.IsNullOrWhiteSpace(v)).Select(v => v!.Trim()).Distinct(StringComparer.Ordinal)];
}
