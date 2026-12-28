using GameKnights.SharedKernel;

namespace GameKnights.Library.Contracts;

/// <summary>One game in a member's BGG collection, as BGG returns it: owned, on the want-to-play list, or both.</summary>
public sealed record CollectionItem(int BggId, string Name, bool Owned, bool WantToPlay);

/// <summary>
/// Driven port (docs/archive/design.md, Integrations: Collection import): a member's BGG collection by their BGG
/// username. Expansions are left out (FR-012c). Null when BGG knows no such user. A failure to read it
/// is an exception: <see cref="HttpRequestException"/> for a network failure or a request BGG keeps queued (HTTP 202).
/// The sync treats any exception as a failed read.
/// </summary>
public interface IMemberCollectionImport
{
    Task<IReadOnlyList<CollectionItem>?> ReadAsync(string bggUsername, CancellationToken ct);
}

/// <summary>Where a member's collection sync stands.</summary>
public sealed record CollectionSyncDto(
    string? BggUsername, string State, DateTimeOffset? LastSyncedAt, string? Problem, int Owned, int WantToPlay);

/// <summary>
/// Driving port: keep members' BGG collections (owned and want to play) in the library. A sync is a queued
/// job run by the minute worker under the BGG lease, never while a member waits (docs/archive/design.md, Sync and
/// BGG's rate limits).
/// </summary>
public interface ISyncMemberCollections
{
    /// <summary>A member's BGG username changed: queue a sync for the new one, or drop their games when cleared.</summary>
    Task UsernameChangedAsync(PersonId person, string? bggUsername, CancellationToken ct);

    /// <summary>A member asks for their collection to be read again now (queued, not run while they wait).</summary>
    Task<Result<CollectionSyncDto>> RequestAsync(PersonId person, CancellationToken ct);

    /// <summary>Run the syncs that are due: queued, retrying, or a day old (the nightly sync). Returns how many ran.</summary>
    Task<int> RunDueAsync(int batch, CancellationToken ct);

    Task<CollectionSyncDto?> GetStatusAsync(PersonId person, CancellationToken ct);
}

/// <summary>A game's interest in the club: who owns it and who wants to play it, from members' BGG collections.</summary>
public sealed record ClubInterestDto(IReadOnlyList<PersonSummaryName> Owners, IReadOnlyList<PersonSummaryName> WantToPlay);

/// <summary>A member by id and display name.</summary>
public sealed record PersonSummaryName(PersonId Id, string Name);

/// <summary>
/// The Collection page's filters (board 21; game types from board 32, T248) and its order, one of
/// <see cref="GameSorts"/> (A to Z when empty). Complexities, owners, mechanisms and game types each take several: a
/// game matches any value chosen within a filter, and every filter. Page counts from 1.
/// </summary>
public sealed record CollectionFilter(
    string? Name = null, IReadOnlyCollection<string>? Complexities = null, IReadOnlyCollection<PersonId>? Owners = null,
    IReadOnlyCollection<string>? Mechanisms = null, int Page = 1, IReadOnlyCollection<string>? GameTypes = null,
    string? Sort = null, int? Players = null, int? MaxMinutes = null, int? Size = null)
{
    public const int PageSize = 24;
}

/// <summary>
/// The orders the game finders offer, the same on every page that lists games (the night's games offered, the vote
/// screen, Find a game and the Collection): most wanted first, by host, or A to Z by name.
/// </summary>
public static class GameSorts
{
    public const string MostWanted = "wanted";
    public const string ByHost = "host";
    public const string ByName = "name";

    public static IReadOnlyList<(string Value, string Label)> All { get; } = [(MostWanted, "Most wanted"), (ByHost, "By host"), (ByName, "A to Z")];

    /// <summary>A sort as given, case ignored; <paramref name="otherwise"/> when it is empty or not one of these.</summary>
    public static string Parse(string? sort, string otherwise = ByName) =>
        All.Select(s => s.Value).FirstOrDefault(v => string.Equals(v, sort?.Trim(), StringComparison.OrdinalIgnoreCase)) ?? otherwise;
}

/// <summary>One game in the club's collection: its details (null while BGG's are on the way), its owners and want-to-play.</summary>
public sealed record CollectionGameDto(int? BggId, string Name, GameDto? Game, ClubInterestDto Interest, PersonSummaryName? AddedBy);

/// <summary>A page of the collection. The mechanisms and the owners to filter by are null when they were not asked for.</summary>
public sealed record CollectionPageDto(
    IReadOnlyList<CollectionGameDto> Games, int Total, int Matching, int Page, int PageSize,
    IReadOnlyList<string>? Mechanisms, IReadOnlyList<PersonSummaryName>? Owners);

/// <summary>One game on members' BGG want-to-play lists: its details (null while BGG's are on the way) and who wants it, by name.</summary>
public sealed record WantToPlayGameDto(int BggId, string Name, GameDto? Game, IReadOnlyList<PersonSummaryName> WantToPlay);

public sealed record WantToPlayPageDto(IReadOnlyList<WantToPlayGameDto> Games, int Total, int Page, int PageSize);

/// <summary>
/// Driven port: who may read the club's collection and what its members want to play. The club's members may, and so may
/// everyone who holds its current link; nobody else. The host answers it, as it knows who is calling.
/// </summary>
public interface ICollectionAccess
{
    /// <summary>Null when the caller may read them, by who they are or by the club <paramref name="link"/> they give; else why not.</summary>
    Task<Refusal?> CheckAsync(string? link, CancellationToken ct);
}

/// <summary>Driving port: the club's collection, built from members' BGG collections and hosts' games not on BGG.</summary>
public interface IClubCollection
{
    /// <summary>A page of the collection, with the mechanisms and the owners to filter by only when asked for.</summary>
    Task<CollectionPageDto> GetPageAsync(CollectionFilter filter, bool includeMechanisms, bool includeOwners, CancellationToken ct);

    /// <summary>How many games these filters leave; the filter's page, size and order don't count.</summary>
    Task<int> CountMatchingAsync(CollectionFilter filter, CancellationToken ct);

    /// <summary>Owners and want-to-play for each BGG id asked for (board 7's counts); ids nobody has are left out.</summary>
    Task<IReadOnlyDictionary<int, ClubInterestDto>> InterestAsync(IReadOnlyCollection<int> bggIds, CancellationToken ct);

    /// <summary>
    /// A page of every game on members' BGG want-to-play lists, games nobody owns included, most wanted first and then by
    /// name. Page counts from 1; one past the end gives the last.
    /// </summary>
    Task<WantToPlayPageDto> GetWantToPlayPageAsync(string? search, int page, int pageSize, CancellationToken ct);

    /// <summary>A member's own want-to-play list from BGG, by name (board 22).</summary>
    Task<IReadOnlyList<string>> WantToPlayOfAsync(PersonId person, CancellationToken ct);

    /// <summary>
    /// Every linked member's collection as last read (owned and want-to-play entries), with when each was last read: what
    /// Stats' My collection tab is computed from (T253). Members with no BGG username are not in it.
    /// </summary>
    Task<MembersCollectionsDto> GetMembersCollectionsAsync(CancellationToken ct);

    /// <summary>
    /// A cheap stamp of the members' collections (one row per linked member is read): it changes whenever a member links,
    /// unlinks, or has their collection read again. Equal to <see cref="MembersCollectionsDto.Version"/>.
    /// </summary>
    Task<string> GetCollectionsVersionAsync(CancellationToken ct);
}

/// <summary>One entry of a member's BGG collection: owned, wanted, or both.</summary>
public sealed record MemberCollectionEntryDto(PersonId Person, int BggId, string Name, bool Owned, bool WantToPlay);

/// <summary>The members with a BGG username (with when their collection was last read) and every entry they have.</summary>
public sealed record MembersCollectionsDto(IReadOnlyDictionary<PersonId, DateTimeOffset?> Linked, IReadOnlyList<MemberCollectionEntryDto> Entries)
{
    /// <summary>Changes whenever a member links, unlinks, or has their collection read again.</summary>
    public string Version => VersionOf(Linked);

    public static string VersionOf(IReadOnlyDictionary<PersonId, DateTimeOffset?> linked) =>
        string.Create(System.Globalization.CultureInfo.InvariantCulture,
            $"{linked.Count}:{linked.Values.Select(v => v?.UtcTicks ?? 0).DefaultIfEmpty(0).Max()}:{linked.Keys.Select(k => k.Value.GetHashCode()).DefaultIfEmpty(0).Aggregate((a, b) => a ^ b)}");
}
