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

public enum ScoringMethodDto
{
    Borda,
    Stv,
}

public sealed record BordaWeights(decimal First, decimal Second, decimal Third, decimal Ok);

/// <summary>Club settings as other modules read them.</summary>
public sealed record ClubSettingsDto(
    string Name,
    string Venue,
    DayOfWeek MeetingDay,
    TimeOnly StartTime,
    TimeOnly ClosingTime,
    string TimeZone,
    int AverageTableSize,
    int Tables,
    int TeachAllowanceMinutes,
    ScoringMethodDto ScoringMethod,
    BordaWeights Borda,
    int MaxNominationsPerHost,
    int MaxRanks,
    bool SetUpComplete,
    ClubThemeDto Theme = ClubThemeDto.Neutral,
    string SelectionMode = "Democracy",
    string SeatingApproach = "AllocatorWithReview",
    string Allocator = "Manual");

public sealed record AuditEntryDto(DateTimeOffset At, PersonId? Actor, Channel Channel, string Action, string Subject, string? Before, string? After);

public interface IMembershipQueries
{
    Task<ClubSettingsDto> GetClubSettingsAsync(CancellationToken ct);
    /// <summary>The person's role, or null if they are not an active member.</summary>
    Task<RoleDto?> GetRoleAsync(PersonId person, CancellationToken ct);
    Task<IReadOnlyList<PersonId>> GetOrganisersAsync(CancellationToken ct);
    /// <summary>Audit trail, newest first (organisers only; the API checks the role).</summary>
    Task<IReadOnlyList<AuditEntryDto>> GetAuditTrailAsync(int take, CancellationToken ct);
}

public sealed record ClubSettingsChange(
    string? Name = null,
    string? Venue = null,
    DayOfWeek? MeetingDay = null,
    TimeOnly? StartTime = null,
    TimeOnly? ClosingTime = null,
    string? TimeZone = null,
    int? AverageTableSize = null,
    int? Tables = null,
    int? TeachAllowanceMinutes = null,
    ScoringMethodDto? ScoringMethod = null,
    int? MaxNominationsPerHost = null,
    int? MaxRanks = null,
    ClubThemeDto? Theme = null);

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

/// <summary>Driving port: the club's invite link. Opening it and signing in makes you a member.</summary>
public interface IInvitations
{
    /// <summary>The invite link token, for organisers to share.</summary>
    Task<Result<string>> GetInviteAsync(PersonId organiser, CancellationToken ct);

    /// <summary>True when the token is the club's invite.</summary>
    bool IsInvite(string token);

    /// <summary>Join the club through the invite; already a member is fine.</summary>
    Task<Result<RoleDto>> JoinAsync(string token, PersonId person, CancellationToken ct);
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
