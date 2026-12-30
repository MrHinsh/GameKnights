using System.Text.Json.Serialization;
using GameKnights.Membership.Contracts;
using GameKnights.Selection.Contracts;

namespace GameKnights.Api.Client.Screens;

/// <summary>
/// Home as the caller sees it: the welcome for someone not signed in, and a part each for a member, an organiser and a system
/// admin. A part the caller's role does not allow is left out of the answer; someone signed in who is not a member gets none.
/// </summary>
public sealed record HomeView(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] WelcomeView? Welcome = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] MemberHomeView? ForMember = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] OrganiserHomeView? ForOrganiser = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] SystemAdminHomeView? ForSystemAdmin = null);

/// <summary>
/// A member's part: how many upcoming nights have a phase open now, the current night (left out when none is coming up), the
/// last night held (left out when there has been none) and their BoardGameGeek username (null when not set).
/// </summary>
public sealed record MemberHomeView(
    Guid PersonId,
    int NightsWithOpenPhase,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] HomeCurrentNightView? CurrentNight,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] LastNightView? LastNight,
    string? BggUsername);

/// <summary>
/// The current night, whether or not the member is coming. PickCount (their ranked picks), MaxRanks and AnyGame are given only
/// while voting is open; NominationCount (the games they offer) only while the host call is; Table only when the tables are
/// published and they are at one.
/// </summary>
public sealed record HomeCurrentNightView(
    Guid GameNightId,
    DateOnly Date,
    int Registered,
    int? Capacity,
    IReadOnlyList<PhaseView> Phases,
    bool TablesPublished,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? PickCount = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? MaxRanks = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] bool? AnyGame = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? NominationCount = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] HomeTableView? Table = null);

/// <summary>The table the member hosts or sits at, and its game with the expansions its host brings.</summary>
public sealed record HomeTableView(int TableNo, string GameName);

/// <summary>The last night held: its date, and how many tables were published for it.</summary>
public sealed record LastNightView(DateOnly Date, int PublishedTableCount);

/// <summary>An organiser's part: how many have picked for the current night (left out when none is coming up), how many members there are and how many are new.</summary>
public sealed record OrganiserHomeView(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Picked, int MemberCount, int NewcomerCount);

/// <summary>A system admin's part: whether email is on, how many system admins there are and when backups are taken.</summary>
public sealed record SystemAdminHomeView(bool EmailOn, int SystemAdminCount, BackupScheduleView BackupSchedule);
