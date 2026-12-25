using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;

namespace GameKnights.Membership.Domain;

public enum Role
{
    Member,
    Organiser,
}

/// <summary>The club's look: colours, fonts and logo (docs/archive/design.md, Layout and club theme).</summary>
public enum ClubTheme
{
    Neutral,
    Ssbg,
}

/// <summary>A person's place in the club. Participant and host are facts about one night, not roles.</summary>
public sealed class ClubMembership
{
    private ClubMembership() { }

    public PersonId PersonId { get; private set; }
    public Role Role { get; private set; }
    public DateTimeOffset JoinedAt { get; private set; }
    /// <summary>A system admin runs the System admin area (FR-050): whoever ran first run. A system admin may also be an organiser and a member who takes part.</summary>
    public bool IsSystemAdmin { get; private set; }
    /// <summary>An organiser's newcomer mark (FR-022b): true marked new, false marked not new, null for the automatic flag.</summary>
    public bool? NewcomerMark { get; private set; }

    public static ClubMembership Join(PersonId person, Role role, DateTimeOffset now) =>
        new() { PersonId = person, Role = role, JoinedAt = now };

    public void ChangeRole(Role role) => Role = role;

    public void MakeSystemAdmin() => IsSystemAdmin = true;

    public void StopBeingSystemAdmin() => IsSystemAdmin = false;

    /// <summary>Mark new (true) or not new (false); null goes back to the automatic flag.</summary>
    public void MarkNewcomer(bool? isNew) => NewcomerMark = isNew;

    /// <summary>A membership as a merge record kept it (FR-006a), put back when the merge is undone.</summary>
    public static ClubMembership Restore(PersonId person, Role role, DateTimeOffset joinedAt, bool isSystemAdmin, bool? newcomerMark = null) =>
        new() { PersonId = person, Role = role, JoinedAt = joinedAt, IsSystemAdmin = isSystemAdmin, NewcomerMark = newcomerMark };

}

/// <summary>
/// Who may be an organiser, and the rule that the club never has no organiser and, once it has two,
/// keeps at least two (docs/archive/design.md, Roles and permissions).
/// </summary>
public static class OrganiserRule
{
    public static Refusal? CanStopBeingOrganiser(int activeOrganisers) => activeOrganisers switch
    {
        <= 1 => Refuse.Conflict("organisers-last", "The club needs an organiser. Make someone else an organiser first."),
        2 => Refuse.Conflict("organisers-minimum", "The club must keep at least two organisers. Make someone else an organiser first."),
        _ => null,
    };

    /// <summary>An organiser signs in, so only a person with an account can be one.</summary>
    public static Refusal? CanBecomeOrganiser(bool hasAccount) =>
        !hasAccount
            ? Refuse.Invalid("organiser-needs-account", "Only someone with an account can be an organiser. Ask them to sign in first.")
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
    /// <summary>The club's usual night, the starting day for a new series; null (the default) means none (Martin, 2026-12-10, overriding T206).</summary>
    public DayOfWeek? MeetingDay { get; set; }
    /// <summary>When the club's nights usually start, the starting time for a new series or one-off night; null (the default) means none.</summary>
    public TimeOnly? StartTime { get; set; }
    public TimeOnly ClosingTime { get; set; } = new(23, 0);
    /// <summary>The club's time zone (an IANA id). Empty until the club sets one (no built-in value, T206); read as UTC until then.</summary>
    public string TimeZone { get; set; } = "";
    public int AverageTableSize { get; set; } = 4;
    /// <summary>The table limit for new nights: the most games that can run; null (the default) means no limit.</summary>
    public int? Tables { get; set; }
    /// <summary>The attendee limit for new nights; null (the default) means no limit (FR-011).</summary>
    public int? Capacity { get; set; }
    /// <summary>When phases open and close, counted from each night; empty means the organiser closes each (FR-009).</summary>
    public string PhaseSchedule { get; set; } = "";
    /// <summary>Minutes added to a game's length when it needs a teach; empty until the organiser sets it (NM-23).</summary>
    public int? TeachAllowanceMinutes { get; set; }
    public decimal BordaFirst { get; set; } = 3;
    public decimal BordaSecond { get; set; } = 2;
    public decimal BordaThird { get; set; } = 1;
    public decimal BordaOk { get; set; } = 0.5m;
    public int MaxNominationsPerHost { get; set; } = 3;
    public int MaxRanks { get; set; } = 3;
    /// <summary>The selection mode option, by name; Democracy is how the club has always chosen games.</summary>
    public string SelectionMode { get; set; } = "Democracy";
    /// <summary>The table building strategy a night's Build tables opens with, by name (FR-019; board 11).</summary>
    public string TableBuilding { get; set; } = "ByHand";
    /// <summary>A person is new to the club for their first this many game nights (FR-022b).</summary>
    public int NewcomerNights { get; set; } = 3;
    public ClubTheme Theme { get; set; } = ClubTheme.Neutral;
    /// <summary>The public welcome page's text, as markdown (FR-001e); empty shows the starting text.</summary>
    public string WelcomeMarkdown { get; set; } = "";
    /// <summary>The public welcome page's links, in order: one per line, the label, a tab, then the address (FR-001e).</summary>
    public string WelcomeLinks { get; set; } = "";
    /// <summary>What a night costs, shown as a fact on the welcome (board 23's "Free"); empty shows nothing.</summary>
    public string Cost { get; set; } = "";
    /// <summary>The venue's map link (http or https), the welcome's Map link; empty shows none.</summary>
    public string MapLink { get; set; } = "";
    /// <summary>How a Democracy night is presented to anyone with no choice of their own (#113): the whole night to start.</summary>
    public GameKnights.People.Contracts.NightPresentation NightPresentation { get; set; } = GameKnights.People.Contracts.NightPresentation.WholeNight;
    /// <summary>Whether people are offered the switch between the presentations on a night (#113); when off, a member changes theirs only on their account.</summary>
    public bool OfferNightPresentationChoice { get; set; } = true;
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

    /// <summary>Where the change came from (T263); null for entries made before origins were kept, never guessed.</summary>
    public Origin? Origin { get; private set; }

    /// <summary>Restricted entries (Keep-apart pairs) show a plain label; their details only when an organiser expands them.</summary>
    public AuditVisibility Visibility { get; private set; }

    /// <param name="e">The change.</param>
    /// <param name="origin">Where the change came from: the origin it was delivered with.</param>
    public static AuditEntry From(IAuditableEvent e, Origin? origin = null) => new()
    {
        EventId = e.EventId,
        At = e.OccurredAt,
        Actor = e.Actor,
        Channel = e.Channel,
        Action = e.Action,
        Subject = e.Subject,
        Before = AuditRedaction.Redact(e.Before),
        After = AuditRedaction.Redact(e.After),
        Origin = origin,
        Visibility = AuditRedaction.IsRestricted(e) ? AuditVisibility.Restricted : AuditVisibility.Standard,
    };
}

/// <summary>
/// What the audit trail never keeps in the clear (FR-031a, T263): email addresses are hidden when the entry is made,
/// and Keep-apart entries are restricted, so the list never names a pair.
/// </summary>
public static partial class AuditRedaction
{
    public const string Hidden = "[email hidden]";

    public static string? Redact(string? text) => text is null ? null : Email().Replace(text, Hidden);

    public static bool IsRestricted(IAuditableEvent e) =>
        e.Subject.Contains("KeepApart", StringComparison.OrdinalIgnoreCase) || e.Action.Contains("KeepApart", StringComparison.OrdinalIgnoreCase);

    [System.Text.RegularExpressions.GeneratedRegex(@"[^\s@/,;()<>""']+@[^\s@/,;()<>""']+\.[A-Za-z]{2,}")]
    private static partial System.Text.RegularExpressions.Regex Email();
}
