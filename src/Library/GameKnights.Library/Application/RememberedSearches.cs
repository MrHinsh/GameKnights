using GameKnights.Library.Contracts;

namespace GameKnights.Library.Application;

/// <summary>
/// BGG's answer to a search: its matches, and what asking for their details showed, the ids that are expansions or
/// accessories and the ids BGG gave no details for. Nothing about who searched.
/// </summary>
public sealed record RememberedSearch(IReadOnlyList<ReferenceSearchHit> Matches, IReadOnlySet<int> AddOns, IReadOnlySet<int> Unknown)
{
    private static readonly IReadOnlySet<int> None = new HashSet<int>();

    public RememberedSearch(IReadOnlyList<ReferenceSearchHit> matches) : this(matches, None, None) { }

    /// <summary>The text two searches share when they are the same search: spaces trimmed, letter case ignored.</summary>
    public static string KeyOf(string query) => query.Trim().ToUpperInvariant();

    /// <summary>With what BGG's details for the ids asked for showed.</summary>
    public RememberedSearch With(IReadOnlyCollection<int> asked, IReadOnlyList<GameReferenceData> details) => this with
    {
        AddOns = AddOns.Concat(details.Where(d => d.AddOn).Select(d => d.BggId)).ToHashSet(),
        Unknown = Unknown.Concat(asked.Except(details.Select(d => d.BggId))).ToHashSet(),
    };
}

/// <summary>
/// Driven port: finished BGG searches, remembered until the site restarts, at most <see cref="MaxSearches"/> with the
/// oldest dropped first. The same search made twice at once asks BGG once. An ask that throws is not remembered, and
/// everyone waiting for it gets the failure. A caller that stops waiting does not stop the ask for the others.
/// </summary>
public interface IRememberedBggSearches
{
    public const int MaxSearches = 1000;

    /// <summary>The search remembered under <paramref name="key"/>, or BGG's answer to <paramref name="ask"/>, remembered.</summary>
    Task<RememberedSearch> GetOrAskAsync(string key, Func<CancellationToken, Task<RememberedSearch>> ask, CancellationToken ct);

    /// <summary>
    /// BGG's details for these matches of the search. They are not held here: the caller saves the games. What they show,
    /// expansions and accessories and the ids BGG does not know, is added to the search when it is still remembered.
    /// </summary>
    Task<IReadOnlyList<GameReferenceData>> GetOrAskDetailsAsync(
        string key, IReadOnlyCollection<int> bggIds,
        Func<IReadOnlyCollection<int>, CancellationToken, Task<IReadOnlyList<GameReferenceData>>> ask, CancellationToken ct);
}
