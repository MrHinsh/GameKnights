namespace GameKnights.Library.Contracts;

/// <summary>A search hit from a game reference source.</summary>
public sealed record ReferenceSearchHit(int BggId, string Name, int? Year);

/// <summary>Slot: a game reference source (BGG XML API, or the recorded stand-in).</summary>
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
    string? Description = null);

/// <summary>An expansion BGG links to a game.</summary>
public sealed record ExpansionLink(int BggId, string Name);
