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


        // Only a limit the club set turns anyone away; with none (the default) nobody is refused (FR-011).
        if (!byOrganiser && Capacity is { } limit && Active.Count() >= limit)
        {
            return Refuse.Conflict("night-full", $"Sorry, this game night is full: the club set a limit of {limit}.");
        }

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

    public Refusal? Withdraw(PersonId person, DateTimeOffset now)
    {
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
    }

    /// <summary>The registrations of these people as they stand, kept by a merge record (FR-006a).</summary>
    public IReadOnlyList<RegistrationSnapshot> SnapshotOf(PersonId a, PersonId b) =>
        _registrations.Where(r => r.PersonId == a || r.PersonId == b)
            .Select(r => new RegistrationSnapshot(r.PersonId.Value, r.RegisteredAt, r.Channel, r.Withdrawn, r.WithdrawnAt))
            .ToList();

    /// <summary>Undo a merge: these people's registrations go back exactly as the snapshot holds them.</summary>
    public void Restore(PersonId a, PersonId b, IEnumerable<RegistrationSnapshot> snapshot)
    {
        _registrations.RemoveAll(r => r.PersonId == a || r.PersonId == b);
        _registrations.AddRange(snapshot.Select(Registration.From));
    }
}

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
