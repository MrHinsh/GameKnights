namespace GameKnights.Membership.Contracts;

/// <summary>A club member; Role is null for an account holder who hasn't joined.</summary>
public sealed record MemberView(Guid Id, string Name, bool HasAccount, string? Role);

/// <summary>The club's name and theme; Themes lists the ones an organiser can choose.</summary>
public sealed record ClubLookView(string ClubName, string Theme, IReadOnlyList<string> Themes);

/// <summary>
/// The club's defaults for new nights (design board 11). Capacity and Tables empty mean no limit;
/// PhaseSchedule is the schedule as text (see GameNights' PhaseRules), empty meaning every phase closes
/// by hand. SelectionMode and TableBuilding name the options a new night starts with; Points are the
/// points per rank and for a game ticked OK. Saving with any of these left out keeps what is stored.
/// SelectionModes and TableBuildingStrategies list what can be chosen (read only).
/// </summary>
public sealed record ClubDefaultsView(
    string ClubName, string Venue, DayOfWeek MeetingDay, TimeOnly StartTime, TimeOnly ClosingTime, int Tables, int? Capacity, string PhaseSchedule,
    string? SelectionMode = null, string? TableBuilding = null, BordaWeights? Points = null,
    IReadOnlyList<OptionChoiceView>? SelectionModes = null, IReadOnlyList<OptionChoiceView>? TableBuildingStrategies = null);

/// <summary>One option a club can choose: its stored name, the name people read, and how it works.</summary>
public sealed record OptionChoiceView(string Name, string DisplayName, string HowItWorks);
