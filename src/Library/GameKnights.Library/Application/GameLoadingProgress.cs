namespace GameKnights.Library.Application;

/// <summary>
/// Driven port: how far loading games from BGG has got, kept from one run of the minute worker to the next until the site
/// restarts. Nothing about people.
/// </summary>
public interface IGameLoadingProgress
{
    /// <summary>The BGG ids in members' collections that BGG answered without knowing: not asked for again.</summary>
    IReadOnlyCollection<int> UnknownBggIds { get; }

    void AddUnknown(IEnumerable<int> bggIds);

    /// <summary>
    /// The BGG id the next load of saved games starts after; 0 is the start. It is the last id of a batch BGG did not
    /// answer for, so that batch never holds up the games behind it.
    /// </summary>
    int CarryOnAfterBggId { get; set; }
}
