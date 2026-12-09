using GameKnights.SharedKernel;

namespace GameKnights.Selection.Domain.Phases;

public enum PhaseKind
{
    HostCall,
    Voting,
}

public enum PhaseState
{
    Pending,
    Open,
    Closed,
}

/// <summary>
/// A part of selection. It closes when the organiser closes it (ClosesAt empty, the default) or at a
/// scheduled time (FR-009); it opens at its time, or when the phase before it closes (OpensAt empty
/// until then). Its state follows from its times, so advancing phases is safe to run twice, and the
/// minute worker only ever acts on a scheduled time.
/// </summary>
public sealed class Phase
{
    private Phase() { }

    public Guid Id { get; private set; }
    public GameNightId GameNightId { get; private set; }
    public PhaseKind Kind { get; private set; }
    /// <summary>When it opens; empty while it waits for the phase before it to close.</summary>
    public DateTimeOffset? OpensAt { get; private set; }
    /// <summary>When it closes on a schedule; empty means it stays open until the organiser closes it.</summary>
    public DateTimeOffset? ClosesAt { get; private set; }
    /// <summary>The last state announced with PhaseOpened or PhaseClosed.</summary>
    public PhaseState Announced { get; private set; } = PhaseState.Pending;
    /// <summary>True once "closes soon" has been announced.</summary>
    public bool ClosingSoonAnnounced { get; private set; }
    /// <summary>Phase changes are locked once tables are published.</summary>
    public bool Locked { get; private set; }

    public bool IsScheduled => ClosesAt is not null;

    public static Phase Create(GameNightId night, PhaseKind kind, DateTimeOffset? opens, DateTimeOffset? closes) =>
        new()
        {
            Id = Guid.NewGuid(), GameNightId = night, Kind = kind, OpensAt = opens,
            ClosesAt = closes is { } c && opens is { } o && c < o ? o : closes,
        };

    public PhaseState StateAt(DateTimeOffset now) =>
        OpensAt is not { } opens || now < opens ? PhaseState.Pending
        : ClosesAt is { } closes && now >= closes ? PhaseState.Closed
        : PhaseState.Open;

    public bool IsOpen(DateTimeOffset now) => StateAt(now) == PhaseState.Open;

    /// <summary>Close now; a phase that has not opened yet opens and closes at once.</summary>
    public Refusal? CloseNow(DateTimeOffset now)
    {
        if (Locked)
        {
            return LockedRefusal;
        }

        if (StateAt(now) == PhaseState.Closed)
        {
            return Refuse.Conflict("phase-closed", "That phase is already closed.");
        }

        if (OpensAt is not { } o || now < o)
        {
            OpensAt = now;
        }

        ClosesAt = now;
        return null;
    }

    /// <summary>Open now, ahead of its time or of the phase before it closing.</summary>
    public Refusal? OpenNow(DateTimeOffset now)
    {
        if (Locked)
        {
            return LockedRefusal;
        }

        if (StateAt(now) != PhaseState.Pending)
        {
            return Refuse.Conflict("phase-not-pending", "That phase is already open or closed.");
        }

        OpensAt = now;
        if (ClosesAt is { } c && c <= now)
        {
            ClosesAt = null;
        }

        return null;
    }

    /// <summary>Opened because the phase before it closed; a time already set is kept.</summary>
    public void Follow(DateTimeOffset previousClosed)
    {
        if (OpensAt is null || OpensAt > previousClosed)
        {
            OpensAt = previousClosed;
        }
    }

    /// <summary>The phase before it now closes at another time (or by hand, when null); it opens then.</summary>
    public void FollowAt(DateTimeOffset? previousCloses) => OpensAt = previousCloses;

    /// <summary>Give it more time: a new scheduled close, or (null) until the organiser closes it.</summary>
    public Refusal? Extend(DateTimeOffset now, DateTimeOffset? newClose)
    {
        if (Locked)
        {
            return LockedRefusal;
        }

        if (newClose is { } c && (c <= now || (OpensAt is { } o && c <= o)))
        {
            return Refuse.Invalid("close-before-open", "The new closing time must be in the future and after the phase opens.");
        }

        ClosesAt = newClose;
        ClosingSoonAnnounced = false;
        return null;
    }

    /// <summary>Reopen a closed phase, until a time or (null) until the organiser closes it again.</summary>
    public Refusal? Reopen(DateTimeOffset now, DateTimeOffset? until)
    {
        if (Locked)
        {
            return LockedRefusal;
        }

        if (until is { } u && u <= now)
        {
            return Refuse.Invalid("reopen-in-past", "Reopen until a time in the future.");
        }

        if (OpensAt is not { } o || o > now)
        {
            OpensAt = now;
        }

        ClosesAt = until;
        ClosingSoonAnnounced = false;
        return null;
    }
    /// <summary>Which announcements are due now; marks them announced.</summary>
    public IReadOnlyList<PhaseAnnouncement> TakeDueAnnouncements(DateTimeOffset now, TimeSpan closingSoonWindow)
    {
        var due = new List<PhaseAnnouncement>();
        var state = StateAt(now);
        if (state >= PhaseState.Open && Announced < PhaseState.Open)
        {
            due.Add(PhaseAnnouncement.Opened);
        }

        if (state == PhaseState.Open && !ClosingSoonAnnounced && ClosesAt is { } closes && closes - now <= closingSoonWindow)
        {
            ClosingSoonAnnounced = true;
            due.Add(PhaseAnnouncement.ClosingSoon);
        }

        if (state == PhaseState.Closed && Announced < PhaseState.Closed)
        {
            due.Add(PhaseAnnouncement.Closed);
        }

        // A reopened phase is not announced again, open or closed: the organiser reopens to fix something,
        // and a second "voting is open" would confuse everyone.
        if (state > Announced)
        {
            Announced = state;
        }
        return due;
    }

    public void Lock() => Locked = true;

    public void Unlock() => Locked = false;

    private static Refusal LockedRefusal =>
        Refuse.Conflict("tables-published", "Tables are published, so phases can't change. Change seats instead.");
}

public enum PhaseAnnouncement
{
    Opened,
    ClosingSoon,
    Closed,
}
