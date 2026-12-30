using System.Text.Json.Serialization;

namespace GameKnights.Membership.Contracts;

/// <summary>
/// A club member; Role is null for an account holder who hasn't joined. IsNew: new to the club for the
/// current night, automatically for their first nights or as an organiser marked them (FR-022b).
/// </summary>
/// <param name="ClaimedName">The name-only member this account claimed as itself (FR-006a, T234), until an organiser undoes it.</param>
public sealed record MemberView(Guid Id, string Name, bool HasAccount, string? Role, bool IsNew = false, string? ClaimedName = null);

/// <summary>The club's name and theme; Themes lists the ones an organiser can choose.</summary>
public sealed record ClubLookView(string ClubName, string Theme, IReadOnlyList<string> Themes)
{
    /// <summary>The club as it is shown everywhere: "Game night" until it has a name, and its theme as the pages spell it.</summary>
    public static ClubLookView From(ClubSettingsDto s) => new(
        string.IsNullOrWhiteSpace(s.Name) ? "Game night" : s.Name,
        s.Theme.ToString().ToLowerInvariant(),
        Enum.GetNames<ClubThemeDto>().Select(n => n.ToLowerInvariant()).ToList());
}

/// <summary>
/// The public welcome page (FR-001e, boards 23 and 23b): the club's name, its usual night and times and
/// venue (from Club defaults), and the welcome text (markdown) and links organisers edit in Club settings.
/// Markdown is the club's own text, or the starting text when none is saved (IsDefault).
/// Cost (board 23's "Free" fact) and MapLink (its Map link) are empty when the club hasn't set them.
/// CurrentNightDate is the date of the current night, the only thing a visitor sees of the nights (T246); it is left out
/// unless asked for (includeCurrentNight), and when no night is coming up.
/// </summary>
public sealed record WelcomeView(
    string ClubName, string Venue, DayOfWeek? MeetingDay, TimeOnly? StartTime, TimeOnly ClosingTime,
    string Markdown, IReadOnlyList<WelcomeLink> Links, bool IsDefault = false,
    string Cost = "", string MapLink = "",
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DateOnly? CurrentNightDate = null);

/// <summary>
/// What an organiser saves for the welcome page: its text, as markdown, its links in order, and the club's
/// cost and map link. A null Cost or MapLink keeps what is saved; an empty one clears it.
/// </summary>
public sealed record WelcomeContentInput(string Markdown, IReadOnlyList<WelcomeLink> Links, string? Cost = null, string? MapLink = null);

/// <summary>The date of the club's current night, or null when none is coming up.</summary>
public interface IClubCurrentNight
{
    Task<DateOnly?> GetCurrentNightDateAsync(CancellationToken ct);
}

/// <summary>
/// The club's defaults for new nights (design board 11). Capacity and Tables empty mean no limit;
/// PhaseSchedule is the schedule as text (see GameNights' PhaseRules), empty meaning every phase closes
/// by hand. SelectionMode and TableBuilding name the options a new night starts with; Points are the
/// points per rank and for a game ticked OK. Saving with any of these left out keeps what is stored.
/// NewcomerNights is how many of a person's first game nights they count as new (FR-022b).
/// SelectionModes and TableBuildingStrategies list what can be chosen, and MaxRanks is how many games each person ranks (read only).
/// MeetingDay (the usual night) and StartTime are the starting day and time for a new series or one-off night;
/// unlike the rest they are saved as given, so empty means the club has none.
/// TimeZone is the club's IANA time zone ("Europe/Dublin"); the club has none built in and is read as UTC until it sets one (T206).
/// </summary>
public sealed record ClubDefaultsView(
    string ClubName, string Venue, TimeOnly ClosingTime, int? Tables, int? Capacity, string PhaseSchedule,
    string? SelectionMode = null, string? TableBuilding = null, BordaWeights? Points = null,
    int? NewcomerNights = null,
    IReadOnlyList<OptionChoiceView>? SelectionModes = null, IReadOnlyList<OptionChoiceView>? TableBuildingStrategies = null,
    DayOfWeek? MeetingDay = null, TimeOnly? StartTime = null, int? MaxRanks = null, string? TimeZone = null,
    GameKnights.People.Contracts.NightPresentation? NightPresentation = null, bool? OfferNightPresentationChoice = null);

/// <summary>
/// One option a club can choose: its stored name, the name people read, and how it works. A selection mode also gives
/// ModePhases, its phases in order; any other option has none.
/// </summary>
public sealed record OptionChoiceView(string Name, string DisplayName, string HowItWorks, IReadOnlyList<SelectionModePhaseView>? ModePhases = null);

/// <summary>
/// A phase of a selection mode: its Kind, as a phase schedule names it, and its Purpose (HostCall or Voting). Both are
/// text, as Membership comes before Selection; the host fills them from the mode.
/// </summary>
public sealed record SelectionModePhaseView(string Kind, string Purpose);
