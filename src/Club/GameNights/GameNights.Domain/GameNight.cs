using BoardGameClub.SharedKernel;
using BoardGameClub.SharedKernel.Events;

namespace BoardGameClub.GameNights.Domain;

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
    public int Tables { get; private set; }
    public int Capacity { get; private set; }
    public GameNightStatus Status { get; private set; }
    /// <summary>Bumped when an organiser replaces the open link; older links stop working.</summary>
    public int OpenLinkVersion { get; private set; } = 1;
    /// <summary>When closed, only signed-in members can make changes.</summary>
    public bool OpenLinkClosed { get; private set; }
    public IReadOnlyList<Registration> Registrations => _registrations;

    public IEnumerable<Registration> Active => _registrations.Where(r => !r.Withdrawn);

    public static GameNight Schedule(DateOnly date, TimeOnly start, TimeOnly closing, string venue, int tables, int capacity, Guid? seriesId = null) =>
        new()
        {
            Id = GameNightId.New(),
            SeriesId = seriesId,
            Date = date,
            StartTime = start,
            ClosingTime = closing,
            Venue = venue,
            Tables = Math.Max(1, tables),
            Capacity = Math.Max(1, capacity),
            Status = GameNightStatus.Open,
        };

    public bool IsRegistered(PersonId person) => Active.Any(r => r.PersonId == person);

    /// <summary>Register a person. Organisers may register even after the window (principle III).</summary>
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

        if (!byOrganiser && Active.Count() >= Capacity)
        {
            return Refuse.Conflict("night-full", "Sorry, this game night is full.");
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

    public void ReplaceOpenLink()
    {
        OpenLinkVersion++;
        OpenLinkClosed = false;
    }

    public void CloseOpenLink() => OpenLinkClosed = true;

    public void Cancel() => Status = GameNightStatus.Cancelled;

    public void Close() => Status = GameNightStatus.Closed;

    public void Move(DateOnly date) => Date = date;

    public void Edit(TimeOnly? start, TimeOnly? closing, string? venue, int? tables, int? capacity)
    {
        StartTime = start ?? StartTime;
        ClosingTime = closing ?? ClosingTime;
        Venue = venue ?? Venue;
        Tables = tables ?? Tables;
        Capacity = capacity ?? Capacity;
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
}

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
}
