using GameKnights.SharedKernel;

namespace GameKnights.Selection.Domain.Phases;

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
    /// <summary>The phase's id, as the night's selection mode declares it (ISelectionMode.Phases).</summary>
    public string Kind { get; private set; } = "";
    /// <summary>When it opens; empty while it waits for the phase before it to close.</summary>
    public DateTimeOffset? OpensAt { get; private set; }
    /// <summary>When it closes on a schedule; empty means it stays open until the organiser closes it.</summary>
    public DateTimeOffset? ClosesAt { get; private set; }
    /// <summary>The last state announced with PhaseOpened or PhaseClosed.</summary>
    public PhaseState Announced { get; private set; } = PhaseState.Pending;
    /// <summary>The "closes soon" reminders, minutes before a scheduled close, as "180,60" (FR-056); empty for none.</summary>
    public string Reminders { get; private set; } = "";
    /// <summary>The reminders already sent for the current close, as "180"; cleared when the close moves.</summary>
    public string RemindersSent { get; private set; } = "";
    /// <summary>Phase changes are locked once tables are published.</summary>
    public bool Locked { get; private set; }

    public bool IsScheduled => ClosesAt is not null;

    public static Phase Create(GameNightId night, string kind, DateTimeOffset? opens, DateTimeOffset? closes, IReadOnlyList<int>? remindMinutesBefore = null) =>
        new()
        {
            Id = Guid.NewGuid(), GameNightId = night, Kind = kind, OpensAt = opens,
            ClosesAt = closes is { } c && opens is { } o && c < o ? o : closes,
            Reminders = Join(remindMinutesBefore ?? []),
        };

    /// <summary>The reminders' lead times in minutes, longest first.</summary>
    public IReadOnlyList<int> ReminderMinutes => Split(Reminders);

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
        RemindersSent = "";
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
        RemindersSent = "";
        return null;
    }

    /// <summary>It has just opened: whether that is still to be said, which marks it said, so the minute worker doesn't say it again.</summary>
    public bool TakeOpenedAnnouncement()
    {
        if (Announced >= PhaseState.Open)
        {
            return false;
        }

        Announced = PhaseState.Open;
        return true;
    }

    /// <summary>Which announcements are due now; marks them announced.</summary>
    public IReadOnlyList<PhaseAnnouncement> TakeDueAnnouncements(DateTimeOffset now)
    {
        var due = new List<PhaseAnnouncement>();
        var state = StateAt(now);
        if (state >= PhaseState.Open && Announced < PhaseState.Open)
        {
            due.Add(PhaseAnnouncement.Opened);
        }

        // Each reminder once, on its own timer. Reminders that fall due together (the worker was down, or the
        // close was moved nearer) go as one, so nobody gets two at once.
        if (state == PhaseState.Open && ClosesAt is { } closes)
        {
            var sent = Split(RemindersSent);
            var dueNow = ReminderMinutes.Where(m => !sent.Contains(m) && closes - now <= TimeSpan.FromMinutes(m)).ToList();
            if (dueNow.Count > 0)
            {
                RemindersSent = Join(sent.Concat(dueNow));
                due.Add(PhaseAnnouncement.ClosingSoon);
            }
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

    /// <summary>
    /// Which "closes soon" reminder is the latest one reached now: 1 for the first (the furthest from the close), up to 3;
    /// 0 when none is reached. Reminders that fall due together count as the latest of them.
    /// </summary>
    public int ReminderNumber(DateTimeOffset now) =>
        ClosesAt is { } closes ? ReminderMinutes.Count(m => closes - now <= TimeSpan.FromMinutes(m)) : 0;

    /// <summary>
    /// Tables are published: a phase still open or not yet opened closes now, lock or no lock, and quietly.
    /// It is marked announced, so neither "open" nor "closed" goes out: publishing tells people (FR-024).
    /// Returns whether anything changed, so publishing again changes nothing.
    /// </summary>
    public bool CloseForPublishedTables(DateTimeOffset now)
    {
        if (StateAt(now) == PhaseState.Closed)
        {
            return false;
        }

        if (OpensAt is not { } o || now < o)
        {
            OpensAt = now;
        }

        ClosesAt = now;
        Announced = PhaseState.Closed;
        return true;
    }

    public void Lock() => Locked = true;

    private static string Join(IEnumerable<int> minutes) =>
        string.Join(',', minutes.Where(m => m > 0).Distinct().OrderDescending().Select(m => m.ToString(System.Globalization.CultureInfo.InvariantCulture)));

    private static List<int> Split(string text) =>
        text.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(s => int.Parse(s, System.Globalization.CultureInfo.InvariantCulture)).ToList();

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
