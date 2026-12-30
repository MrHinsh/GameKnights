using System.Text.Json.Serialization;
using GameKnights.Seating.Contracts;

namespace GameKnights.Api.Client.Screens;

/// <summary>
/// Past nights (board 20 v2, M111, T235): every game night before today, newest first, with its tables as published
/// (game, host and who was seated, by "Your name"), a page at a time. A search (a game, a host or a player) and a
/// year narrow the list; Years are the years that have past nights, newest first, for the year filter, left out unless asked for.
/// </summary>
public sealed record PastNightsView(
    IReadOnlyList<PastNightView> Nights, int Matching, int Page, int PageSize, bool Older,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<int>? Years = null)
{
    /// <summary>How many nights match (the shared paging contract's total, FR-101-6); the same as Matching.</summary>
    public int Total => Matching;
}

/// <summary>
/// One past night. Status is Closed, Cancelled or Open (a night whose phases were never closed); Tables is empty when
/// none were published. People counts each person at its tables once, the host included.
/// </summary>
public sealed record PastNightView(
    Guid GameNightId, DateOnly Date, TimeOnly StartTime, TimeOnly ClosingTime, string Venue, string Status,
    IReadOnlyList<PublicTableView> Tables, int People = 0)
{
    public int Seated => Tables.Sum(t => t.Names.Count);
}

/// <summary>
/// One past night opened (boards 33 and 33b, at /past-nights/{date}): its published tables, the games its hosts
/// offered (ran or no table), who came, and the nights either side of it that were not cancelled.
/// </summary>
public sealed record PastNightPageView(
    Guid GameNightId, DateOnly Date, TimeOnly StartTime, TimeOnly ClosingTime, string Venue,
    IReadOnlyList<PastNightTableView> Tables, IReadOnlyList<PastNightGameView> Games, IReadOnlyList<string> People,
    DateOnly? Previous, DateOnly? Next);

/// <summary>
/// A published table: the game, its host and the other players, each by their "Your name" (#42), and how many played, the host counted once.
/// </summary>
public sealed record PastNightTableView(int TableNo, string GameName, string Host, IReadOnlyList<string> Players, int PlayerCount);

/// <summary>A game a host offered that night; Ran is true when it got a table, false for "No table".</summary>
public sealed record PastNightGameView(string GameName, string Host, bool Ran);
