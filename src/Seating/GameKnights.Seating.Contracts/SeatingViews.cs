using GameKnights.People.Contracts;

namespace GameKnights.Seating.Contracts;

/// <summary>A draft table. <see cref="Notes"/> says, for each seat in order, why the person is there (Host, 1st, 2nd, 3rd, OK or nothing).</summary>
public sealed record SeatingTableView(
    int TableNo, string GameName, PersonView Host, int MinPlayers, int MaxPlayers, IReadOnlyList<PersonView> Seats,
    decimal Points = 0, IReadOnlyList<string>? Notes = null, string? Teaching = null, string? TutorialLink = null)
{
    public bool Full => Seats.Count >= MaxPlayers;
    public bool BelowMinimum => Seats.Count < MinPlayers;
}

/// <summary>A table as members see it: game and first names only, with how the game is learned and its tutorial link (FR-012a, FR-012b).</summary>
public sealed record PublicTableView(int TableNo, string GameName, string HostFirstName, IReadOnlyList<string> FirstNames, string? Teaching = null, string? TutorialLink = null);

public sealed record PublishView(bool First, IReadOnlyList<string> Told, IReadOnlyList<string> Unseated, IReadOnlyList<int> TablesBelowMinimum);

public sealed record PublicTablesView(string ClubName, DateOnly Date, TimeOnly StartTime, string Venue, IReadOnlyList<PublicTableView> Tables);

/// <summary>A table building strategy offered on the Build tables screen.</summary>
public sealed record StrategyView(string Name, string DisplayName, string HowItWorks);

/// <summary>One offered game on Points and voters by game: its points, whether it runs, and first names by place.</summary>
public sealed record OfferPointsView(
    Guid OfferId, string GameName, PersonView Host, decimal Points, bool Runs,
    IReadOnlyList<string> First, IReadOnlyList<string> Second, IReadOnlyList<string> Third, IReadOnlyList<string> Ok);

/// <summary>Someone not seated yet, with what they voted for ("1st Brass · 2nd Ark Nova", or "Didn't vote").</summary>
public sealed record UnseatedView(PersonView Person, string Picks);

/// <summary>The Build tables screen's table building part (FR-019, FR-021, FR-022).</summary>
public sealed record BuildTablesView(
    PointsPerRank Points,
    int? TableLimit,
    IReadOnlyList<StrategyView> Strategies,
    string DefaultStrategy,
    IReadOnlyList<OfferPointsView> Games,
    IReadOnlyList<UnseatedView> Unseated,
    IReadOnlyList<string>? Warnings = null,
    IReadOnlyList<ProposalView>? Proposals = null,
    int? GamesToRun = null,
    bool NightPoints = false);

/// <summary>A kept draft from a strategy, to compare with others and adopt (T134).</summary>
public sealed record ProposalView(
    Guid Id, string Strategy, int? GamesToRun, DateTimeOffset At, IReadOnlyList<ProposalTableView> Tables, int Seated,
    IReadOnlyList<string> Unseated, IReadOnlyList<string> Warnings, int FirstChoices);

/// <summary>One table of a kept draft: its game, host and first names.</summary>
public sealed record ProposalTableView(int TableNo, string GameName, string Host, IReadOnlyList<string> Players);
