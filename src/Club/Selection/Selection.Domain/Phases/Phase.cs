using BoardGameClub.SharedKernel;

namespace BoardGameClub.Selection.Domain.Phases;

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
/// A timed part of selection. Its state follows from its times, so advancing phases is safe to
/// run twice: an organiser closes early, extends or reopens by moving the times.
/// </summary>
public sealed class Phase
{
    private Phase() { }

    public Guid Id { get; private set; }
    public GameNightId GameNightId { get; private set; }
    public PhaseKind Kind { get; private set; }
    public DateTimeOffset OpensAt { get; private set; }
    public DateTimeOffset ClosesAt { get; private set; }
    /// <summary>The last state announced with PhaseOpened or PhaseClosed.</summary>
    public PhaseState Announced { get; private set; } = PhaseState.Pending;
    /// <summary>True once "closes soon" has been announced.</summary>
    public bool ClosingSoonAnnounced { get; private set; }
    /// <summary>Phase changes are locked once tables are published.</summary>
    public bool Locked { get; private set; }

    public static Phase Create(GameNightId night, PhaseKind kind, DateTimeOffset opens, DateTimeOffset closes) =>
        new() { Id = Guid.NewGuid(), GameNightId = night, Kind = kind, OpensAt = opens, ClosesAt = closes > opens ? closes : opens };

    public PhaseState StateAt(DateTimeOffset now) =>
        now < OpensAt ? PhaseState.Pending : now < ClosesAt ? PhaseState.Open : PhaseState.Closed;

    public bool IsOpen(DateTimeOffset now) => StateAt(now) == PhaseState.Open;

    public Refusal? CloseNow(DateTimeOffset now)
    {
        if (Locked)
        {
            return LockedRefusal;
        }

        if (now < OpensAt)
        {
            OpensAt = now;
        }

        ClosesAt = now;
        return null;
    }

    public Refusal? Extend(DateTimeOffset newClose)
    {
        if (Locked)
        {
            return LockedRefusal;
        }

        if (newClose <= OpensAt)
        {
            return Refuse.Invalid("close-before-open", "The new closing time must be after the phase opens.");
        }

        ClosesAt = newClose;
        ClosingSoonAnnounced = false;
        return null;
    }

    public Refusal? Reopen(DateTimeOffset now, DateTimeOffset until)
    {
        if (Locked)
        {
            return LockedRefusal;
        }

        if (until <= now)
        {
            return Refuse.Invalid("reopen-in-past", "Reopen until a time in the future.");
        }

        if (OpensAt > now)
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

        if (state == PhaseState.Open && !ClosingSoonAnnounced && ClosesAt - now <= closingSoonWindow)
        {
            ClosingSoonAnnounced = true;
            due.Add(PhaseAnnouncement.ClosingSoon);
        }

        if (state == PhaseState.Closed && Announced < PhaseState.Closed)
        {
            due.Add(PhaseAnnouncement.Closed);
        }

        if (state == PhaseState.Open && Announced == PhaseState.Closed)
        {
            // Reopened by an organiser.
            due.Add(PhaseAnnouncement.Opened);
        }

        Announced = state;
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

/// <summary>Default phase timing, matching the sheet's Tuesday-to-Monday cycle.</summary>
public sealed record PhaseTiming(int HostCallClosesDaysBefore = 5, int VotingClosesDaysBefore = 4, int MinimumPhaseHours = 24)
{
    /// <summary>
    /// Host call opens now and closes at the start of the day <see cref="HostCallClosesDaysBefore"/> days before the
    /// night (Wednesday for a Monday night); voting then runs until the start of the day
    /// <see cref="VotingClosesDaysBefore"/> days before (Thursday). A night scheduled late gets at least
    /// <see cref="MinimumPhaseHours"/> hours per phase.
    /// </summary>
    public (DateTimeOffset HostCallCloses, DateTimeOffset VotingCloses) For(DateOnly nightDate, TimeZoneInfo zone, DateTimeOffset now)
    {
        DateTimeOffset StartOfDay(DateOnly d)
        {
            var local = d.ToDateTime(TimeOnly.MinValue);
            return new DateTimeOffset(local, zone.GetUtcOffset(local));
        }

        var hostClose = StartOfDay(nightDate.AddDays(-HostCallClosesDaysBefore));
        var minimum = TimeSpan.FromHours(MinimumPhaseHours);
        if (hostClose < now + minimum)
        {
            hostClose = now + minimum;
        }

        var voteClose = StartOfDay(nightDate.AddDays(-VotingClosesDaysBefore));
        if (voteClose < hostClose + minimum)
        {
            voteClose = hostClose + minimum;
        }

        return (hostClose, voteClose);
    }
}
