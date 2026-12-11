using GameKnights.SharedKernel;

namespace GameKnights.Stats.Domain;

/// <summary>One published table: its game, its host and who sat at it.</summary>
public sealed record PlayedTable(GameId Game, PersonId Host, IReadOnlyList<PersonId> Seats)
{
    /// <summary>Everyone who played: the host once, then the seats, never counting the host twice.</summary>
    public IReadOnlyList<PersonId> Players { get; } = [.. Seats.Prepend(Host).Distinct()];
}

/// <summary>A game a host offered for a night, and whether they offered to teach it.</summary>
public sealed record Offer(GameId Game, PersonId Host, bool WillingToTeach);

/// <summary>A voter's ranked choices for a night, best first.</summary>
public sealed record Vote(PersonId Person, IReadOnlyList<GameId> Ranks);

/// <summary>
/// A club night that ran: its published tables, who signed up, what was offered and how people voted. Only nights
/// with published tables and not cancelled are history.
/// </summary>
public sealed record HeldNight(
    GameNightId Id, DateOnly Date, IReadOnlyList<PlayedTable> Tables, IReadOnlyList<PersonId> SignedUp,
    IReadOnlyList<Offer> Offers, IReadOnlyList<Vote> Votes);

/// <summary>A game's name and its BGG weight (0 when unknown).</summary>
public sealed record GameFacts(string Name, decimal Weight);

/// <summary>Everything the stats are computed from: the held nights, the games' names and weights, and people's names.</summary>
public sealed record ClubHistory(
    IReadOnlyList<HeldNight> Nights, IReadOnlyDictionary<GameId, GameFacts> Games, IReadOnlyDictionary<PersonId, string> People)
{
    public string GameName(GameId id) => Games.TryGetValue(id, out var g) ? g.Name : "Unknown game";

    public string PersonName(PersonId id) => People.TryGetValue(id, out var n) ? n : "Someone";

    /// <summary>The years with held nights, newest first.</summary>
    public IReadOnlyList<int> Years => [.. Nights.Select(n => n.Date.Year).Distinct().OrderDescending()];
}
