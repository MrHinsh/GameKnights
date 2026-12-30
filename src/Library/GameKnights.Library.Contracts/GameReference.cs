namespace GameKnights.Library.Contracts;

/// <summary>
/// A search hit from a game reference source. AddOn: BGG lists it as an expansion or accessory (promos are
/// either), never a game to host; it is kept so a saved copy of it is marked and left out of the results too.
/// </summary>
public sealed record ReferenceSearchHit(int BggId, string Name, int? Year, bool AddOn = false);

/// <summary>
/// The game reference source (BGG) did not answer: a failed connection, an error, no answer in time, an answer that
/// can't be read, or a request it kept queued. Someone who stops waiting is not this: their cancellation passes through.
/// </summary>
public sealed class BggUnavailableException : Exception
{
    public BggUnavailableException() { }

    public BggUnavailableException(string message) : base(message) { }

    public BggUnavailableException(string message, Exception inner) : base(message, inner) { }
}

/// <summary>
/// Slot: a game reference source (BGG XML API, or the recorded stand-in). When it does not answer, each of these throws
/// <see cref="BggUnavailableException"/>.
/// </summary>
public interface IGameReference
{
    Task<IReadOnlyList<ReferenceSearchHit>> SearchAsync(string query, CancellationToken ct);
    Task<GameReferenceData?> GetAsync(int bggId, CancellationToken ct);
    /// <summary>Details for several games in one call (BGG takes comma-separated ids); unknown ids are left out.</summary>
    Task<IReadOnlyList<GameReferenceData>> GetManyAsync(IReadOnlyCollection<int> bggIds, CancellationToken ct);
}

/// <summary>Game details as a game reference source (BGG) returns them.</summary>
public sealed record GameReferenceData(
    int BggId,
    string Name,
    string? ImageUrl,
    int MinPlayers,
    int MaxPlayers,
    int? BestPlayers,
    int PlayingTimeMinutes,
    decimal Weight,
    decimal BggRating,
    IReadOnlyList<ExpansionLink>? Expansions = null,
    IReadOnlyList<string>? Mechanisms = null,
    string? Description = null,
    bool AddOn = false,
    IReadOnlyList<string>? GameTypes = null);

/// <summary>An expansion BGG links to a game.</summary>
public sealed record ExpansionLink(int BggId, string Name);
