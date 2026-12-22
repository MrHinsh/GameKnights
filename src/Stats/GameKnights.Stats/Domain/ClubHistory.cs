using GameKnights.SharedKernel;

namespace GameKnights.Stats.Domain;

/// <summary>One published table: its game, its host and who sat at it.</summary>
public sealed record PlayedTable(GameId Game, PersonId Host, IReadOnlyList<PersonId> Seats)
{
    /// <summary>Everyone who played: the host once, then the seats, never counting the host twice.</summary>
    public IReadOnlyList<PersonId> Players { get; } = [.. Seats.Prepend(Host).Distinct()];
}

/// <summary>A game a host offered for a night, and whether they offered to teach it.</summary>
public sealed record Offer(GameId Game, PersonId Host);

/// <summary>A voter's choices for a night, each in its own place (1st, 2nd, 3rd), an empty id where a place is empty.</summary>
public sealed record Vote(PersonId Person, IReadOnlyList<GameId> Ranks)
{
    /// <summary>The games ranked, empty places left out.</summary>
    public IEnumerable<GameId> Games => Ranks.Where(g => g.Value != Guid.Empty);
}

/// <summary>
/// A club night that ran: its published tables, who signed up, what was offered and how people voted. Only nights
/// with published tables and not cancelled are history.
/// </summary>
public sealed record HeldNight(
    GameNightId Id, DateOnly Date, IReadOnlyList<PlayedTable> Tables, IReadOnlyList<PersonId> SignedUp,
    IReadOnlyList<Offer> Offers, IReadOnlyList<Vote> Votes);

/// <summary>A game's name, its BGG weight (0 when unknown) and its BGG id (null for a game not on BGG).</summary>
public sealed record GameFacts(string Name, decimal Weight, int? BggId = null);

/// <summary>A game in a member's BGG collection.</summary>
public sealed record OwnedGame(int BggId, string Name);

/// <summary>
/// The members' BGG collections (T253): what each linked member owns, who wants to play each BGG game, and the names
/// of the people who want them. Members with no BGG username are not in <see cref="Owned"/>.
/// </summary>
public sealed record ClubCollections(
    IReadOnlyDictionary<PersonId, IReadOnlyList<OwnedGame>> Owned,
    IReadOnlyDictionary<int, IReadOnlyList<PersonId>> WantedBy,
    IReadOnlyDictionary<PersonId, string> People,
    string Version)
{
    public static readonly ClubCollections None = new(new Dictionary<PersonId, IReadOnlyList<OwnedGame>>(), new Dictionary<int, IReadOnlyList<PersonId>>(), new Dictionary<PersonId, string>(), "");

    public string PersonName(PersonId id) => People.TryGetValue(id, out var n) ? n : "A member";
}

/// <summary>Everything the stats are computed from: the held nights, the games' names and weights, and people's names.</summary>
public sealed record ClubHistory(
    IReadOnlyList<HeldNight> Nights, IReadOnlyDictionary<GameId, GameFacts> Games, IReadOnlyDictionary<PersonId, string> People)
{
    public string GameName(GameId id) => Games.TryGetValue(id, out var g) ? g.Name : "Unknown game";

    public string PersonName(PersonId id) => People.TryGetValue(id, out var n) ? n : "Someone";

    /// <summary>A game's BGG weight; 0 when it has none.</summary>
    public decimal WeightOf(GameId id) => Games.TryGetValue(id, out var g) ? g.Weight : 0m;

    /// <summary>The years with held nights, newest first.</summary>
    public IReadOnlyList<int> Years => [.. Nights.Select(n => n.Date.Year).Distinct().OrderDescending()];
}
