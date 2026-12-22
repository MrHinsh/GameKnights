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
    private readonly List<GameNightReserve> _reserves = [];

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

    /// <summary>The Reserves List (#113), in join order: the first gets the next place at once.</summary>
    public IReadOnlyList<GameNightReserve> Reserves => _reserves;

    /// <summary>Full only when a limit is set and reached; a night with no limit (the default) never fills.</summary>
    public bool IsFull => Capacity is { } limit && Active.Count() >= limit;

    public bool IsReserve(PersonId person) => _reserves.Any(r => r.PersonId == person);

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

        // While anyone is on the Reserves List a free place is theirs (FR-008): after voting closes a freed place waits
        // for a reserve rather than going to whoever asks first, and a reserve gets it by moving up in order, never by
        // signing themself up (reserve #2 can't jump #1). Only an organiser signs anyone up then.
        return _reserves.Count > 0
            ? Refuse.Conflict("night-full", "Sorry, this game night's free places are kept for the people on its Reserves List.")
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

        // An organiser's sign-up of a reserve takes them off the list (an organiser is never refused).
        _reserves.RemoveAll(r => r.PersonId == person);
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
    /// Join the end of the Reserves List (#113): only on an open night whose limit is set and reached, or whose
    /// list already has anyone on it (FR-008), by someone neither coming nor already a reserve.
    /// </summary>
    public Result<GameNightReserve> JoinReserves(PersonId person, Channel channel, DateTimeOffset now)
    {
        if (Status != GameNightStatus.Open)
        {
            return Refuse.Conflict("night-not-open", "This game night is not taking registrations.");
        }

        if (IsRegistered(person))
        {
            return Refuse.Conflict("already-registered", "You're already registered for this game night.");
        }

        if (IsReserve(person))
        {
            return Refuse.Conflict("already-reserve", "You're already on the Reserves List for this game night.");
        }

        // The list takes names while the night is full or anyone is already on it (FR-008).
        if (!IsFull && _reserves.Count == 0)
        {
            return Refuse.Conflict("not-full", "This game night has room: sign up instead.");
        }

        var reserve = new GameNightReserve(person, now, channel, _reserves.Count == 0 ? 1 : _reserves.Max(r => r.Place) + 1);
        _reserves.Add(reserve);
        return Result<GameNightReserve>.Ok(reserve);
    }

    /// <summary>Leave the Reserves List; the order of the rest is kept. False when the person wasn't on it.</summary>
    public bool LeaveReserves(PersonId person) => _reserves.RemoveAll(r => r.PersonId == person) > 0;

    /// <summary>
    /// While the night has room (or no limit), the first reserve becomes a participant at once. Runs after a
    /// withdraw and after the limit is raised or removed; lowering the limit never removes anyone.
    /// </summary>
    public IReadOnlyList<PersonId> PromoteReserves(DateTimeOffset now)
    {
        var promoted = new List<PersonId>();
        while (Status == GameNightStatus.Open && !IsFull && _reserves.Count > 0)
        {
            var first = _reserves.OrderBy(r => r.Place).First();
            _reserves.Remove(first);
            var existing = _registrations.FirstOrDefault(r => r.PersonId == first.PersonId);
            if (existing is not null)
            {
                existing.Reinstate(first.Channel, now);
            }
            else
            {
                _registrations.Add(new Registration(first.PersonId, now, first.Channel));
            }

            promoted.Add(first.PersonId);
        }

        return promoted;
    }

    /// <summary>Withdraw a person: a participant gives up their place, a reserve leaves the list.</summary>
    public Refusal? Withdraw(PersonId person, DateTimeOffset now)
    {
        if (LeaveReserves(person))
        {
            return null;
        }

        var reg = Active.FirstOrDefault(r => r.PersonId == person);
        if (reg is null)
        {
            return Refuse.NotFound("not-registered", "That person isn't registered for this game night.");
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

        // Reserve entries move too; the account's own entry (a place or a reserve) wins.
        foreach (var r in _reserves.Where(r => r.PersonId == from).ToList())
        {
            if (IsRegistered(to) || IsReserve(to))
            {
                _reserves.Remove(r);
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

    /// <summary>The Reserves List entries of these people as they stand, kept by a merge record (#113).</summary>
    public IReadOnlyList<ReserveSnapshot> ReservesOf(PersonId a, PersonId b) =>
        _reserves.Where(r => r.PersonId == a || r.PersonId == b)
            .Select(r => new ReserveSnapshot(r.PersonId.Value, r.JoinedAt, r.Channel, r.Place))
            .ToList();

    /// <summary>Undo a merge: these people's reserve entries go back exactly as the snapshot holds them, in their places.</summary>
    public void RestoreReserves(PersonId a, PersonId b, IEnumerable<ReserveSnapshot> snapshot)
    {
        _reserves.RemoveAll(r => r.PersonId == a || r.PersonId == b);
        _reserves.AddRange(snapshot.Select(s => new GameNightReserve(new PersonId(s.Person), s.JoinedAt, s.Channel, s.Place)));
        _reserves.Sort((x, y) => x.Place.CompareTo(y.Place));
    }

    /// <summary>Undo a merge: these people's registrations go back exactly as the snapshot holds them.</summary>
    public void Restore(PersonId a, PersonId b, IEnumerable<RegistrationSnapshot> snapshot)
    {
        _registrations.RemoveAll(r => r.PersonId == a || r.PersonId == b);
        _registrations.AddRange(snapshot.Select(Registration.From));
    }
}

/// <summary>One Reserves List entry as it stood before a merge (#113).</summary>
public sealed record ReserveSnapshot(Guid Person, DateTimeOffset JoinedAt, Channel Channel, int Place);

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
/// One person on a full night's Reserves List (#113, data-model.md GameNightReserve.NightId, GameNightReserve.PersonId,
/// GameNightReserve.JoinedAt). Ordered by when they joined; ties by insertion (Place).
/// </summary>
public sealed class GameNightReserve
{
    private GameNightReserve() { }

    internal GameNightReserve(PersonId person, DateTimeOffset joinedAt, Channel channel, int place)
    {
        PersonId = person;
        JoinedAt = joinedAt;
        Channel = channel;
        Place = place;
    }

    public PersonId PersonId { get; private set; }
    public DateTimeOffset JoinedAt { get; private set; }
    /// <summary>How they joined, kept for the registration they get.</summary>
    public Channel Channel { get; private set; }
    /// <summary>Their place in the order of joining.</summary>
    public int Place { get; private set; }

    internal void Repoint(PersonId to) => PersonId = to;
}