using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;

namespace GameKnights.Membership.Contracts;

public enum RoleDto
{
    Member,
    Organiser,
}

public enum ClubThemeDto
{
    Neutral,
    Ssbg,
}

public sealed record BordaWeights(decimal First, decimal Second, decimal Third, decimal Ok);

/// <summary>Club settings as other modules read them.</summary>
public sealed record ClubSettingsDto(
    string Name,
    string Venue,
    TimeOnly ClosingTime,
    string TimeZone,
    int AverageTableSize,
    int? Tables,
    int? TeachAllowanceMinutes,
    BordaWeights Borda,
    int MaxNominationsPerHost,
    int MaxRanks,
    bool SetUpComplete,
    ClubThemeDto Theme = ClubThemeDto.Neutral,
    string SelectionMode = "Democracy",
    int? Capacity = null,
    string PhaseSchedule = "",
    string TableBuilding = "ByHand",
    int NewcomerNights = 3,
    DayOfWeek? MeetingDay = null,
    TimeOnly? StartTime = null,
    string WelcomeMarkdown = "",
    IReadOnlyList<WelcomeLink>? WelcomeLinks = null,
    string Cost = "",
    string MapLink = "",
    GameKnights.People.Contracts.NightPresentation NightPresentation = GameKnights.People.Contracts.NightPresentation.WholeNight,
    bool OfferNightPresentationChoice = true);

public sealed record AuditEntryDto(DateTimeOffset At, PersonId? Actor, Channel Channel, string Action, string Subject, string? Before, string? After,
    Origin? Origin = null, AuditVisibility Visibility = AuditVisibility.Standard);

/// <summary>
/// What to find in the audit trail (FR-031). SubjectPrefix finds a night's entries (their subject starts
/// with the night's id); Person finds what a person did or what was done about them; Action is one kind;
/// From is inclusive and To exclusive. Skip and Take page the newest-first list. Search, when given, keeps only the
/// entries whose shown text contains it (case ignored), never a match inside a raw id: the kind, the change (a
/// restricted entry's only when SearchRestricted is true), a subject part that is not an id, the When text in
/// SearchZone ("ddd d MMM yyyy, HH:mm", en-GB), an actor or whole subject part whose text, as the entry holds it, is one of SearchIds (the ids of the people,
/// nights, series and games whose shown name contains it), an entry with no actor made through the club link when
/// SearchClubLink, and one with no actor made any other way when SearchTheApp.
/// </summary>
public sealed record AuditFilter(
    string? SubjectPrefix, PersonId? Person, string? Action, DateTimeOffset? From, DateTimeOffset? To, int Skip, int Take,
    string? Search = null, IReadOnlyCollection<string>? SearchIds = null, bool SearchRestricted = false,
    string? SearchZone = null, bool SearchClubLink = false, bool SearchTheApp = false, bool IncludeActions = false);

/// <summary>
/// One page of the audit trail, the number of entries that match, and every kind of action recorded, null unless
/// <see cref="AuditFilter.IncludeActions"/> asks for them: they are read from the whole trail.
/// </summary>
public sealed record AuditPageDto(IReadOnlyList<AuditEntryDto> Entries, int Total, IReadOnlyList<string>? Actions);

public interface IMembershipQueries
{
    Task<ClubSettingsDto> GetClubSettingsAsync(CancellationToken ct);
    /// <summary>The person's role, or null if they are not an active member.</summary>
    Task<RoleDto?> GetRoleAsync(PersonId person, CancellationToken ct);
    /// <summary>
    /// The role of each of these people and whether they are a system admin (FR-050), in one query; anyone who is not
    /// an active member is left out.
    /// </summary>
    Task<IReadOnlyDictionary<PersonId, (RoleDto Role, bool IsSystemAdmin)>> GetRolesAsync(IReadOnlyCollection<PersonId> people, CancellationToken ct);
    Task<IReadOnlyList<PersonId>> GetOrganisersAsync(CancellationToken ct);
    /// <summary>How many system admins the club has.</summary>
    Task<int> CountSystemAdminsAsync(CancellationToken ct);
    /// <summary>True when the person is a system admin (FR-050): they run the System admin area.</summary>
    Task<bool> IsSystemAdminAsync(PersonId person, CancellationToken ct);
    /// <summary>Audit trail, newest first (organisers only; the API checks the role).</summary>
    Task<IReadOnlyList<AuditEntryDto>> GetAuditTrailAsync(int take, CancellationToken ct);
    /// <summary>The audit trail filtered and paged, newest first (organisers only; the API checks the role).</summary>
    Task<AuditPageDto> FindAuditAsync(AuditFilter filter, CancellationToken ct);
    /// <summary>
    /// Every id an actor or subject part names in the entries this filter matches (its search ignored), as the text
    /// the entry holds, so the audit viewer can name them as its rows do and find the ids whose shown text matches.
    /// </summary>
    Task<IReadOnlyCollection<string>> FindAuditIdsAsync(AuditFilter filter, CancellationToken ct);
    /// <summary>
    /// The organisers' newcomer marks (FR-022b): true marked new, false marked not new. Anyone not listed
    /// follows the automatic flag, which Seating works out from the nights each person came to.
    /// </summary>
    Task<IReadOnlyDictionary<PersonId, bool>> GetNewcomerMarksAsync(CancellationToken ct) =>
        Task.FromResult<IReadOnlyDictionary<PersonId, bool>>(new Dictionary<PersonId, bool>());
}

/// <summary>An organiser marks or unmarks a member as new to the club (FR-022b). The mark is Membership's.</summary>
public interface IMarkNewcomers
{
    /// <summary>Mark (true) or unmark (false) the person; returns everyone marked new.</summary>
    Task<Result<IReadOnlyList<PersonId>>> SetAsync(PersonId person, bool isNew, PersonId organiser, CancellationToken ct);
}

/// <summary>An organiser marked or unmarked someone as new to the club (FR-022b).</summary>
public sealed record NewcomerMarkChanged(PersonId PersonId, bool IsNew, PersonId? Actor) : DomainEvent, IAuditableEvent
{
    public Channel Channel => Channel.SignedIn;
    public string Action => nameof(NewcomerMarkChanged);
    public string Subject => PersonId.ToString();
    public string? Before => null;
    public string? After => IsNew ? "new" : "not new";
}

public sealed record ClubSettingsChange(
    string? Name = null,
    string? Venue = null,
    TimeOnly? ClosingTime = null,
    string? TimeZone = null,
    int? AverageTableSize = null,
    int? Tables = null,
    int? TeachAllowanceMinutes = null,
    int? MaxNominationsPerHost = null,
    int? MaxRanks = null,
    ClubThemeDto? Theme = null,
    int? Capacity = null,
    string? PhaseSchedule = null,
    string? SelectionMode = null,
    string? TableBuilding = null,
    BordaWeights? Borda = null,
    int? NewcomerNights = null,
    DayOfWeek? MeetingDay = null,
    TimeOnly? StartTime = null,
    bool ClearMeetingDay = false,
    bool ClearStartTime = false,
    string? WelcomeMarkdown = null,
    IReadOnlyList<WelcomeLink>? WelcomeLinks = null,
    string? Cost = null,
    string? MapLink = null,
    GameKnights.People.Contracts.NightPresentation? NightPresentation = null,
    bool? OfferNightPresentationChoice = null);

/// <summary>
/// Starts a club import run in the current scope (T193, NM-38): when the person is a system admin, they act
/// with an organiser's rights for the rest of the scope, so the import can add what it brings in. False when
/// they are not a system admin.
/// </summary>
public interface IActAsImporter
{
    Task<bool> BeginAsync(PersonId systemAdmin, CancellationToken ct);
}

public interface IChangeClubSettings
{
    Task<Result<ClubSettingsDto>> ChangeAsync(ClubSettingsChange change, PersonId organiser, CancellationToken ct);
}

/// <summary>First-run setup: the person opening the setup link becomes the first organiser.</summary>
public interface ISetUpTheClub
{
    Task<Result<ClubSettingsDto>> SetUpAsync(PersonId firstOrganiser, ClubSettingsChange details, CancellationToken ct);
}

public interface IJoinTheClub
{
    Task<Result<RoleDto>> JoinAsync(PersonId person, CancellationToken ct);
}

/// <summary>
/// Driving port: the club's one link (docs/archive/design.md, Club link). It stays the same until an organiser
/// resets it, and grants everything that needs no sign-in; opening it makes you a member, signed in before or after.
/// </summary>
public interface IClubLink
{
    /// <summary>The current club link token, for organisers to share.</summary>
    Task<Result<string>> GetAsync(PersonId organiser, CancellationToken ct);

    /// <summary>Reset the link: a new token; the old link and every cookie bound to it stop working.</summary>
    Task<Result<string>> ResetAsync(PersonId organiser, CancellationToken ct);

    /// <summary>True when the token is the club's current link.</summary>
    Task<bool> IsCurrentAsync(string token, CancellationToken ct);

    /// <summary>The current token, for links in messages (no role check: the message goes to members).</summary>
    Task<string> GetTokenAsync(CancellationToken ct);

    /// <summary>Join the club through the link; already a member is fine.</summary>
    Task<Result<RoleDto>> JoinAsync(string token, PersonId person, CancellationToken ct);
}

/// <summary>An organiser reset the club link. Audited.</summary>
public sealed record ClubLinkReset(PersonId? Actor, int Version) : DomainEvent, IAuditableEvent
{
    public Channel Channel => Channel.SignedIn;
    public string Action => nameof(ClubLinkReset);
    public string Subject => "club-link";
    public string? Before => (Version - 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
    public string? After => Version.ToString(System.Globalization.CultureInfo.InvariantCulture);
}

/// <summary>
/// Driving port: an active organiser makes a member with an account an organiser, or steps an organiser
/// (themself included) down to member. The club never drops below its organiser minimum (OrganiserRule).
/// </summary>
public interface IChangeRole
{
    Task<Result<RoleDto>> ChangeAsync(PersonId person, RoleDto role, PersonId organiser, CancellationToken ct);
}

public sealed record ClubSettingsChanged(PersonId? Actor, string Summary) : DomainEvent, IAuditableEvent
{
    public Channel Channel => Channel.SignedIn;
    public string Action => nameof(ClubSettingsChanged);
    public string Subject => "club";
    public string? Before => null;
    public string? After => Summary;
}

public sealed record MemberJoined(PersonId PersonId, RoleDto Role) : DomainEvent;

/// <summary>A person's role changed; From is their role before (null when they had none). Audited: who, whom, from, to, when.</summary>
public sealed record RoleChanged(PersonId PersonId, RoleDto Role, PersonId? Actor, RoleDto? From = null) : DomainEvent, IAuditableEvent
{
    public Channel Channel => Channel.SignedIn;
    public string Action => nameof(RoleChanged);
    public string Subject => PersonId.ToString();
    public string? Before => From?.ToString();
    public string? After => Role.ToString();
}
