using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;

namespace GameKnights.Membership.Domain;

public enum Role
{
    Member,
    Organiser,
}

public enum MembershipStatus
{
    Active,
    Suspended,
}

/// <summary>The club's look: colours, fonts and logo (docs/design.md, Layout and club theme).</summary>
public enum ClubTheme
{
    Neutral,
    Ssbg,
}

public enum ScoringMethod
{
    Borda,
    Stv,
}

/// <summary>A person's place in the club. Participant and host are facts about one night, not roles.</summary>
public sealed class ClubMembership
{
    private ClubMembership() { }

    public PersonId PersonId { get; private set; }
    public Role Role { get; private set; }
    public MembershipStatus Status { get; private set; }
    public DateTimeOffset JoinedAt { get; private set; }

    public static ClubMembership Join(PersonId person, Role role, DateTimeOffset now) =>
        new() { PersonId = person, Role = role, Status = MembershipStatus.Active, JoinedAt = now };

    public void ChangeRole(Role role) => Role = role;

    public void Suspend() => Status = MembershipStatus.Suspended;

    public void Reinstate() => Status = MembershipStatus.Active;
}

/// <summary>
/// Who may be an organiser, and the rule that the club never has no organiser and, once it has two,
/// keeps at least two (docs/design.md, Roles and permissions).
/// </summary>
public static class OrganiserRule
{
    public static Refusal? CanStopBeingOrganiser(int activeOrganisers) => activeOrganisers switch
    {
        <= 1 => Refuse.Conflict("organisers-last", "The club needs an organiser. Make someone else an organiser first."),
        2 => Refuse.Conflict("organisers-minimum", "The club must keep at least two organisers. Make someone else an organiser first."),
        _ => null,
    };

    /// <summary>An organiser signs in, so only a person with an account who is an active member can be one.</summary>
    public static Refusal? CanBecomeOrganiser(bool hasAccount, MembershipStatus status) =>
        !hasAccount
            ? Refuse.Invalid("organiser-needs-account", "Only someone with an account can be an organiser. Ask them to sign in first.")
            : status != MembershipStatus.Active
                ? Refuse.Conflict("suspended", "This member is suspended, so they can't be an organiser.")
                : null;
}

/// <summary>
/// The club's settings, owned by Membership and read by other modules by query.
/// One deployment serves one club, so there is exactly one row.
/// </summary>
public sealed class ClubSettings
{
    public int Id { get; private set; } = 1;
    public string Name { get; set; } = "";
    public string Venue { get; set; } = "";
    public TimeOnly StartTime { get; set; } = new(19, 0);
    public TimeOnly ClosingTime { get; set; } = new(23, 0);
    public DayOfWeek MeetingDay { get; set; } = DayOfWeek.Monday;
    public string TimeZone { get; set; } = "Europe/London";
    public int AverageTableSize { get; set; } = 4;
    public int Tables { get; set; } = 12;
    /// <summary>The attendee limit for new nights; null (the default) means no limit (FR-011).</summary>
    public int? Capacity { get; set; }
    /// <summary>When phases open and close, counted from each night; empty means the organiser closes each (FR-009).</summary>
    public string PhaseSchedule { get; set; } = "";
    public int TeachAllowanceMinutes { get; set; } = 15;
    public ScoringMethod ScoringMethod { get; set; } = ScoringMethod.Borda;
    public decimal BordaFirst { get; set; } = 3;
    public decimal BordaSecond { get; set; } = 2;
    public decimal BordaThird { get; set; } = 1;
    public decimal BordaOk { get; set; } = 0.5m;
    public int MaxNominationsPerHost { get; set; } = 3;
    public int MaxRanks { get; set; } = 3;
    /// <summary>The selection mode option, by name; Democracy is how the club has always chosen games.</summary>
    public string SelectionMode { get; set; } = "Democracy";
    /// <summary>The seating approach option, by name.</summary>
    public string SeatingApproach { get; set; } = "AllocatorWithReview";
    /// <summary>The allocator option the seating approach drafts tables with, by name.</summary>
    public string Allocator { get; set; } = "Manual";
    /// <summary>The table building strategy a night's Build tables opens with, by name (FR-019; board 11).</summary>
    public string TableBuilding { get; set; } = "ByHand";
    /// <summary>A person is new to the club for their first this many game nights (FR-022b).</summary>
    public int NewcomerNights { get; set; } = 3;
    public ClubTheme Theme { get; set; } = ClubTheme.Neutral;
    /// <summary>True once the first organiser has completed first-run setup.</summary>
    public bool SetUpComplete { get; set; }

    /// <summary>The club link's version; resetting the link bumps it, so older links and cookies stop working.</summary>
    public int ClubLinkVersion { get; private set; } = 1;

    public void ResetClubLink() => ClubLinkVersion++;
}

/// <summary>Who did what, when and through which channel.</summary>
public sealed class AuditEntry
{
    private AuditEntry() { }

    public long Id { get; private set; }
    public Guid EventId { get; private set; }
    public DateTimeOffset At { get; private set; }
    public PersonId? Actor { get; private set; }
    public Channel Channel { get; private set; }
    public string Action { get; private set; } = "";
    public string Subject { get; private set; } = "";
    public string? Before { get; private set; }
    public string? After { get; private set; }

    public static AuditEntry From(IAuditableEvent e) => new()
    {
        EventId = e.EventId,
        At = e.OccurredAt,
        Actor = e.Actor,
        Channel = e.Channel,
        Action = e.Action,
        Subject = e.Subject,
        Before = e.Before,
        After = e.After,
    };
}
