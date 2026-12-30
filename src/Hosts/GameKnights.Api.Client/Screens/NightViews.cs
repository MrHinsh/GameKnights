using System.Text.Json.Serialization;
using GameKnights.Selection.Contracts;

namespace GameKnights.Api.Client.Screens;

/// <summary>
/// Night control (design board 14 and 15): the upcoming nights, and for the chosen one its phases with
/// what an organiser can do to each. TimeZone is the club's, so times typed on the screen mean the
/// club's local time.
/// </summary>
public sealed record NightControlView(string ClubName, string TimeZone, IReadOnlyList<NightListItemView> Nights, NightDetailView? Night);

/// <summary>One entry on the upcoming list; a skipped series date has no id and Status "Skipped".</summary>
public sealed record NightListItemView(Guid? Id, DateOnly Date, string Label, string Status);

/// <summary>The chosen night. Picked is how many of those coming have picked. TablesPublished is left out unless asked for.</summary>
public sealed record NightDetailView(
    Guid Id,
    string? Name,
    DateOnly Date,
    TimeOnly StartTime,
    TimeOnly ClosingTime,
    string Venue,
    int? Capacity,
    int Registered,
    bool OneOff,
    int Picked,
    IReadOnlyList<PhaseControlView> Phases,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] bool? TablesPublished = null);

/// <summary>
/// A phase as the organiser controls it. Kind is the id the night's mode gives it and Purpose what it is for; State is Pending, Open
/// or Closed; When says when it opens or closes in words; Summary is its count line.
/// </summary>
public sealed record PhaseControlView(
    string Kind, string Name, string State, DateTimeOffset? OpensAt, DateTimeOffset? ClosesAt, string When, string Summary, bool Locked, PhasePurpose? Purpose = null);
