using GameKnights.People.Contracts;

namespace GameKnights.Seating.Contracts;

public sealed record SeatingTableView(int TableNo, string GameName, PersonView Host, int MinPlayers, int MaxPlayers, IReadOnlyList<PersonView> Seats)
{
    public bool Full => Seats.Count >= MaxPlayers;
    public bool BelowMinimum => Seats.Count < MinPlayers;
}

/// <summary>A table as members see it: game and first names only.</summary>
public sealed record PublicTableView(int TableNo, string GameName, string HostFirstName, IReadOnlyList<string> FirstNames);

public sealed record PublishView(bool First, IReadOnlyList<string> Told, IReadOnlyList<string> Unseated, IReadOnlyList<int> TablesBelowMinimum);

public sealed record PublicTablesView(string ClubName, DateOnly Date, TimeOnly StartTime, string Venue, IReadOnlyList<PublicTableView> Tables);
