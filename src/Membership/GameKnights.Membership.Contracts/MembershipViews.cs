namespace GameKnights.Membership.Contracts;

/// <summary>A club member; Role is null for an account holder who hasn't joined.</summary>
public sealed record MemberView(Guid Id, string Name, bool HasAccount, string? Role);

/// <summary>The club's name and theme; Themes lists the ones an organiser can choose.</summary>
public sealed record ClubLookView(string ClubName, string Theme, IReadOnlyList<string> Themes);

/// <summary>
/// The club's defaults for new nights (design board 11). Capacity and Tables empty mean no limit;
/// PhaseSchedule is the schedule as text (see GameNights' PhaseRules), empty meaning every phase closes
/// by hand.
/// </summary>
public sealed record ClubDefaultsView(
    string ClubName, string Venue, DayOfWeek MeetingDay, TimeOnly StartTime, TimeOnly ClosingTime, int Tables, int? Capacity, string PhaseSchedule);
