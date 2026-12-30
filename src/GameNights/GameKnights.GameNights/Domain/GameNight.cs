using GameKnights.GameNights.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;

namespace GameKnights.GameNights.Domain;

public enum GameNightStatus
{
    Open,
    Cancelled,
    Closed,
}

/// <summary>
/// One dated occurrence. Venue, times, tables and capacity are copied from the series and editable
/// per date, so a change affects only this night.
/// </summary>
public sealed class GameNight
{
    private readonly List<Registration> _registrations = [];
    private readonly List<WaitingListEntry> _waitingList = [];

    private GameNight() { }

    public GameNightId Id { get; private set; }
    public Guid? SeriesId { get; private set; }
    public DateOnly Date { get; private set; }
    public TimeOnly StartTime { get; private set; }
    public TimeOnly ClosingTime { get; private set; }
    public string Venue { get; private set; } = "";
    /// <summary>The table limit: the most games that can run; null (the default) means no limit. It never limits players.</summary>
    public int? Tables { get; private set; }
    /// <summary>The attendee limit; null (the default) means no limit, so nobody is ever turned away (FR-011).</summary>
    public int? Capacity { get; private set; }
    /// <summary>A one-off night's name, or the series' name.</summary>
    public string? Name { get; private set; }
    /// <summary>The night's selection mode (T070, T100), its option name such as "Democracy"; null means the club's.</summary>
    public string? SelectionMode { get; private set; }
    /// <summary>The table building strategy Build tables opens with for this night, such as "ByHand"; null means the club's.</summary>
    public string? TableBuilding { get; private set; }
    public GameNightStatus Status { get; private set; }
    public IReadOnlyList<Registration> Registrations => _registrations;

    public IEnumerable<Registration> Active => _registrations.Where(r => !r.Withdrawn);

    /// <summary>The waiting list (#113), in join order: the first gets the next place, at once while the host call or voting is open.</summary>
    public IReadOnlyList<WaitingListEntry> WaitingList => _waitingList;

    /// <summary>The people waiting, first in line first; two that share a place in the order go by when they asked.</summary>
    public IEnumerable<WaitingListEntry> WaitingInOrder => InOrder(_waitingList);

    public static IEnumerable<WaitingListEntry> InOrder(IEnumerable<WaitingListEntry> waiting) => waiting.OrderBy(r => r.Sequence).ThenBy(r => r.AskedAt);

    /// <summary>Full only when a limit is set and reached; a night with no limit (the default) never fills.</summary>
    public bool IsFull => NightPlaceRules.IsFull(Capacity, Active.Count());

    public bool IsWaiting(PersonId person) => _waitingList.Any(r => r.PersonId == person);

    public static GameNight Schedule(
        DateOnly date, TimeOnly start, TimeOnly closing, string venue, int? tables, int? capacity, Guid? seriesId = null, string? name = null,
        string? selectionMode = null, string? tableBuilding = null) =>
        new()
        {
            Id = GameNightId.New(),
            SeriesId = seriesId,
            Date = date,
            StartTime = start,
            ClosingTime = closing,
            Venue = venue,
            Tables = tables is > 0 ? tables : null,
            Capacity = capacity is { } c ? Math.Max(1, c) : null,
            Name = string.IsNullOrWhiteSpace(name) ? null : name.Trim(),
            SelectionMode = string.IsNullOrWhiteSpace(selectionMode) ? null : selectionMode.Trim(),
            TableBuilding = string.IsNullOrWhiteSpace(tableBuilding) ? null : tableBuilding.Trim(),
            Status = GameNightStatus.Open,
        };

    /// <summary>
    /// The upgrade for nights opened before a night kept its own strategy (#55): an empty strategy takes the
    /// club's as it is now; a stored one is never changed.
    /// </summary>
    public void FillTableBuilding(string? name)
    {
        if (TableBuilding is null && !string.IsNullOrWhiteSpace(name))
        {
            TableBuilding = name; // the club's default as stored (FR-004a)
        }
    }

    public bool IsRegistered(PersonId person) => Active.Any(r => r.PersonId == person);

    /// <summary>
    /// Why this person can't take a place themself, or null when they can or are already coming (FR-008). Signing up and
    /// offering a game to host both ask it: hosts count towards the limit like everyone else. An organiser's sign-up
    /// is never held to it.
    /// </summary>
    public Refusal? NoPlaceFor(PersonId person)
    {
        if (IsRegistered(person))
        {
            return null;
        }

        // Only a limit the club set turns anyone away; with none (the default) nobody is refused (FR-011).
        if (IsFull)
        {
            return Refuse.Conflict("night-full", $"Sorry, this game night is full: the club set a limit of {Capacity}.");
        }

        // While anyone is on the waiting list a free place is theirs (FR-008): after voting closes a freed place waits
        // for someone waiting rather than going to whoever asks first, and they get it by moving up in order, never by
        // signing themself up (person #2 can't jump #1). Only an organiser signs anyone up then. Someone waiting is told
        // that first; anyone else that the place is kept.
        if (IsWaiting(person))
        {
            return Refuse.Conflict("already-waiting", "You're already on the Reserves List for this game night. You move up in order, or an organiser signs you up.");
        }

        return _waitingList.Count > 0
            ? Refuse.Conflict("people-waiting", "Sorry, this game night's free places are kept for the people on its Reserves List.")
            : null;
    }

    /// <summary>
    /// Register a person. There is no registration phase of its own: signing up is part of voting, so the
    /// club link stops taking names when voting closes (the attendee screens check Selection's Voting phase);
    /// organisers may add anyone at any time (principle III).
    /// </summary>
    public Result<Registration> Register(PersonId person, Channel channel, DateTimeOffset now, bool byOrganiser)
    {
        if (Status != GameNightStatus.Open)
        {
            return Refuse.Conflict("night-not-open", "This game night is not taking registrations.");
        }

        if (IsRegistered(person))
        {
            return Refuse.Conflict("already-registered", "You're already registered for this game night.");
        }

        if (!byOrganiser && NoPlaceFor(person) is { } full)
        {
            return full;
        }

        // An organiser's sign-up of someone waiting takes them off the list (an organiser is never refused).
        _waitingList.RemoveAll(r => r.PersonId == person);
        var existing = _registrations.FirstOrDefault(r => r.PersonId == person);
        if (existing is not null)
        {
            existing.Reinstate(channel, now);
            return Result<Registration>.Ok(existing);
        }

        var reg = new Registration(person, now, channel);
        _registrations.Add(reg);
        return Result<Registration>.Ok(reg);
    }

    /// <summary>
    /// Join the end of the waiting list (#113): only on an open night whose limit is set and reached, or whose
    /// list already has anyone on it (FR-008), by someone neither coming nor already on it.
    /// </summary>
    public Result<WaitingListEntry> WaitForPlace(PersonId person, Channel channel, DateTimeOffset now)
    {
        if (Status != GameNightStatus.Open)
        {
            return Refuse.Conflict("night-not-open", "This game night is not taking registrations.");
        }

        if (IsRegistered(person))
        {
            return Refuse.Conflict("already-registered", "You're already registered for this game night.");
        }

        if (IsWaiting(person))
        {
            return Refuse.Conflict("already-waiting", "You're already on the Reserves List for this game night.");
        }

        // The list takes names while the night is full or anyone is already on it (FR-008).
        if (!NightPlaceRules.MustWaitForPlace(Capacity, Active.Count(), _waitingList.Count))
        {
            return Refuse.Conflict("night-has-room", "This game night has room: sign up instead.");
        }

        var entry = new WaitingListEntry(person, now, channel, _waitingList.Count == 0 ? 1 : _waitingList.Max(r => r.Sequence) + 1);
        _waitingList.Add(entry);
        return Result<WaitingListEntry>.Ok(entry);
    }

    /// <summary>Leave the waiting list; the order of the rest is kept. False when the person wasn't on it.</summary>
    public bool LeaveWaitingList(PersonId person) => _waitingList.RemoveAll(r => r.PersonId == person) > 0;

    /// <summary>
    /// While the night has room (or no limit), the first person waiting becomes a participant at once; never on a night that is
    /// not open. Runs, while the host call or voting is open, after a withdraw, a merge and a raised or removed limit, when a
    /// phase opens and when a skipped date is put back; lowering the limit never removes anyone.
    /// </summary>
    public IReadOnlyList<PersonId> GiveFreePlaces(DateTimeOffset now)
    {
        var placed = new List<PersonId>();
        while (Status == GameNightStatus.Open && !IsFull && _waitingList.Count > 0)
        {
            var first = WaitingInOrder.First();
            _waitingList.Remove(first);
            if (IsRegistered(first.PersonId))
            {
                continue; // coming already: nobody is given a place twice
            }

            GivePlace(first.PersonId, first.Channel, now);
            placed.Add(first.PersonId);
        }

        return placed;
    }

    private void GivePlace(PersonId person, Channel channel, DateTimeOffset at)
    {
        if (_registrations.FirstOrDefault(r => r.PersonId == person) is { } existing)
        {
            existing.Reinstate(channel, at);
        }
        else
        {
            _registrations.Add(new Registration(person, at, channel));
        }
    }

    /// <summary>
    /// Withdraw a person: a participant gives up their place, someone waiting leaves the list. Someone stored as both
    /// gives up both, so nobody who withdrew is left on the night.
    /// </summary>
    public Refusal? Withdraw(PersonId person, DateTimeOffset now)
    {
        var waited = LeaveWaitingList(person);
        var reg = Active.FirstOrDefault(r => r.PersonId == person);
        if (reg is null)
        {
            return waited ? null : Refuse.NotFound("not-registered", "That person isn't registered for this game night.");
        }

        reg.Withdraw(now);
        return null;
    }

    public void Cancel() => Status = GameNightStatus.Cancelled;

    /// <summary>A cancelled night is back on (a skipped date unskipped); its registrations are kept.</summary>
    public void Restore()
    {
        if (Status == GameNightStatus.Cancelled)
        {
            Status = GameNightStatus.Open;
        }
    }

    public void Close() => Status = GameNightStatus.Closed;

    public void Move(DateOnly date) => Date = date;

    public void Edit(TimeOnly? start, TimeOnly? closing, string? venue, int? tables, int? capacity)
    {
        StartTime = start ?? StartTime;
        ClosingTime = closing ?? ClosingTime;
        Venue = venue ?? Venue;
        Tables = tables is 0 ? null : tables ?? Tables;
        Capacity = capacity is 0 ? null : capacity ?? Capacity;
    }

    /// <summary>Repoint a merged person's registration to their account.</summary>
    public void Repoint(PersonId from, PersonId to)
    {
        foreach (var r in _registrations.Where(r => r.PersonId == from).ToList())
        {
            var own = _registrations.FirstOrDefault(x => x.PersonId == to);
            if (own is not null && (own.Withdrawn == false || r.Withdrawn))
            {
                // The account's own registration wins unless it was withdrawn and this one wasn't.
                _registrations.Remove(r);
                continue;
            }

            if (own is not null)
            {
                _registrations.Remove(own);
            }

            r.Repoint(to);
        }

        // The name's place may now be the account's: someone coming is never also waiting. The rest keep their order.
        if (IsRegistered(to))
        {
            LeaveWaitingList(to);
        }

        // Waiting list entries move too; the account's own (a place on the night or on the list) wins.
        foreach (var r in _waitingList.Where(r => r.PersonId == from).ToList())
        {
            if (IsRegistered(to) || IsWaiting(to))
            {
                _waitingList.Remove(r);
                continue;
            }

            r.Repoint(to);
        }
    }

    /// <summary>The registrations of these people as they stand, kept by a merge record (FR-006a).</summary>
    public IReadOnlyList<RegistrationSnapshot> SnapshotOf(PersonId a, PersonId b) =>
        _registrations.Where(r => r.PersonId == a || r.PersonId == b)
            .Select(r => new RegistrationSnapshot(r.PersonId.Value, r.RegisteredAt, r.Channel, r.Withdrawn, r.WithdrawnAt))
            .ToList();

    /// <summary>The waiting list entries of these people as they stand, kept by a merge record (#113).</summary>
    public IReadOnlyList<WaitingListSnapshot> WaitingListOf(PersonId a, PersonId b) =>
        _waitingList.Where(r => r.PersonId == a || r.PersonId == b)
            .Select(r => new WaitingListSnapshot(r.PersonId.Value, r.AskedAt, r.Channel, r.Sequence))
            .ToList();

    /// <summary>
    /// Undo a merge (FR-006a): both people's sign-ups and places on the waiting list go back as they were at the merge, but a
    /// place the merged person was given since then is never taken back. It stays with whoever was waiting for it: the account,
    /// unless only the name was. Someone who joined the list since then keeps their place on it too, unless they are coming or
    /// waiting again anyway. With both sign-ups back the night may stand over its limit, as when an organiser lowers it.
    /// </summary>
    /// <param name="waiting">Null in a merge record from before the waiting list, which then stays as it is.</param>
    public void UndoMerge(PersonId name, PersonId account, IReadOnlyList<RegistrationSnapshot> coming, IReadOnlyList<WaitingListSnapshot>? waiting)
    {
        var since = Active.FirstOrDefault(r => r.PersonId == account && !coming.Any(s => !s.Withdrawn && s.RegisteredAt == r.RegisteredAt));
        Restore(name, account, coming);
        if (waiting is not null)
        {
            RestoreWaitingList(name, account, waiting);
        }

        if (since is null)
        {
            return;
        }

        var waited = (waiting ?? []).Select(w => new PersonId(w.Person)).ToHashSet();
        var holder = waited.Contains(name) && !waited.Contains(account) ? name : account;
        if (!IsRegistered(holder))
        {
            GivePlace(holder, since.Channel, since.RegisteredAt);
        }

        LeaveWaitingList(holder);
    }

    /// <summary>
    /// Undo a merge: these people's waiting list entries go back as the snapshot holds them, in their places. Someone who joined
    /// since may have been given the same place in the order: whoever asked first keeps it and the rest follow. An entry of
    /// theirs made since stays, unless they are coming or have the entry the snapshot gives back.
    /// </summary>
    public void RestoreWaitingList(PersonId a, PersonId b, IEnumerable<WaitingListSnapshot> snapshot)
    {
        var kept = snapshot.ToList();
        _waitingList.RemoveAll(r => (r.PersonId == a || r.PersonId == b)
            && (IsRegistered(r.PersonId) || kept.Any(s => s.Person == r.PersonId.Value || s.AskedAt == r.AskedAt)));
        _waitingList.AddRange(kept.Select(s => new WaitingListEntry(new PersonId(s.Person), s.AskedAt, s.Channel, s.Sequence)));
        var inOrder = WaitingInOrder.ToList();
        for (var i = 1; i < inOrder.Count; i++)
        {
            inOrder[i].Follow(inOrder[i - 1]);
        }

        _waitingList.Clear();
        _waitingList.AddRange(inOrder);
    }

    /// <summary>Undo a merge: these people's registrations go back exactly as the snapshot holds them.</summary>
    public void Restore(PersonId a, PersonId b, IEnumerable<RegistrationSnapshot> snapshot)
    {
        _registrations.RemoveAll(r => r.PersonId == a || r.PersonId == b);
        _registrations.AddRange(snapshot.Select(Registration.From));
    }
}

/// <summary>One waiting list entry as it stood before a merge (#113).</summary>
public sealed record WaitingListSnapshot(Guid Person, DateTimeOffset AskedAt, Channel Channel, int Sequence);

/// <summary>One registration as it stood before a merge.</summary>
public sealed record RegistrationSnapshot(Guid Person, DateTimeOffset RegisteredAt, Channel Channel, bool Withdrawn, DateTimeOffset? WithdrawnAt);

/// <summary>A member's place on a game night's list. Registration, not voting, holds a place.</summary>
public sealed class Registration
{
    private Registration() { }

    internal Registration(PersonId person, DateTimeOffset at, Channel channel)
    {
        PersonId = person;
        RegisteredAt = at;
        Channel = channel;
    }

    public PersonId PersonId { get; private set; }
    public DateTimeOffset RegisteredAt { get; private set; }
    public Channel Channel { get; private set; }
    public bool Withdrawn { get; private set; }
    public DateTimeOffset? WithdrawnAt { get; private set; }

    internal void Withdraw(DateTimeOffset at)
    {
        Withdrawn = true;
        WithdrawnAt = at;
    }

    internal void Reinstate(Channel channel, DateTimeOffset at)
    {
        Withdrawn = false;
        WithdrawnAt = null;
        Channel = channel;
        RegisteredAt = at;
    }

    internal void Repoint(PersonId to) => PersonId = to;

    internal static Registration From(RegistrationSnapshot s) =>
        new(new PersonId(s.Person), s.RegisteredAt, s.Channel) { Withdrawn = s.Withdrawn, WithdrawnAt = s.WithdrawnAt };
}

/// <summary>
/// One person on a full night's waiting list (#113, FR-008). Ordered by when they joined, as Sequence counts it.
/// </summary>
public sealed class WaitingListEntry
{
    private WaitingListEntry() { }

    internal WaitingListEntry(PersonId person, DateTimeOffset askedAt, Channel channel, int sequence)
    {
        PersonId = person;
        AskedAt = askedAt;
        Channel = channel;
        Sequence = sequence;
    }

    public PersonId PersonId { get; private set; }
    public DateTimeOffset AskedAt { get; private set; }
    /// <summary>How they joined, kept for the registration they get.</summary>
    public Channel Channel { get; private set; }
    /// <summary>Their place in the order of joining.</summary>
    public int Sequence { get; private set; }

    /// <summary>After the entry before it: its place moves only when that one has it.</summary>
    internal void Follow(WaitingListEntry before) => Sequence = Math.Max(Sequence, before.Sequence + 1);

    internal void Repoint(PersonId to) => PersonId = to;
}