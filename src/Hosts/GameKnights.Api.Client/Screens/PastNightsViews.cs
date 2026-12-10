using GameKnights.Seating.Contracts;

namespace GameKnights.Api.Client.Screens;

/// <summary>
/// Past nights (board 20, M111, T235): every game night before today, newest first, with its tables as published
/// (game, host and who was seated, by first name), a page at a time. Game and Person narrow the list.
/// </summary>
public sealed record PastNightsView(IReadOnlyList<PastNightView> Nights, int Matching, int Page, int PageSize, bool Older);

/// <summary>One past night. Status is Closed, Cancelled or Open (a night whose phases were never closed); Tables is empty when none were published.</summary>
public sealed record PastNightView(
    Guid GameNightId, DateOnly Date, TimeOnly StartTime, TimeOnly ClosingTime, string Venue, string Status,
    IReadOnlyList<PublicTableView> Tables)
{
    public int Seated => Tables.Sum(t => t.FirstNames.Count);
}
