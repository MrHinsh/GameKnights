using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;

namespace GameKnights.GameNights.Contracts;

/// <summary>A weekday and time, counted back from the night (the last one at or before it starts).</summary>
public sealed record WeekTimeDto(DayOfWeek Day, TimeOnly Time);

/// <summary>When one phase opens and closes on a schedule; a null close means the organiser closes it.</summary>
public sealed record PhaseRuleDto(string Phase, WeekTimeDto? Opens, WeekTimeDto? Closes);

/// <summary>One phase's times for one night; null means "when the organiser decides".</summary>
public sealed record PhaseTimesDto(string Phase, DateTimeOffset? OpensAt, DateTimeOffset? ClosesAt);

/// <summary>How a series repeats: every N weeks on a weekday (iCalendar FREQ=WEEKLY;INTERVAL=N;BYDAY=..).</summary>
public sealed record GameNightSeriesDto(
    Guid Id,
    string Name,
    DayOfWeek Weekday,
    int EveryWeeks,
    TimeOnly StartTime,
    TimeOnly ClosingTime,
    string? Venue,
    int? Capacity,
    DateOnly FirstNight,
    DateOnly? LastNight,
    IReadOnlyList<DateOnly> SkippedDates,
    IReadOnlyList<PhaseRuleDto>? PhaseSchedule,
    string RRule,
    DateOnly? NextNight,
    bool Ended);

/// <summary>Create or edit a series. Venue, capacity and the phase schedule fall back to the club's when empty.</summary>
public sealed record SeriesRequest(
    string Name,
    DayOfWeek Weekday,
    int EveryWeeks,
    TimeOnly StartTime,
    TimeOnly ClosingTime,
    string? Venue,
    int? Capacity,
    DateOnly FirstNight,
    DateOnly? LastNight,
    IReadOnlyList<PhaseRuleDto>? PhaseSchedule);

/// <summary>A one-off night. Empty times, venue and capacity come from the club; FitPhases uses the club's phase schedule.</summary>
public sealed record OneOffNightRequest(
    DateOnly Date,
    TimeOnly? StartTime,
    TimeOnly? ClosingTime,
    string? Name,
    string? Venue,
    int? Capacity,
    bool FitPhases = true);

public interface IScheduleNights
{
    Task<Result<IReadOnlyList<GameNightSeriesDto>>> ListSeriesAsync(PersonId organiser, CancellationToken ct);
    Task<Result<GameNightSeriesDto>> CreateSeriesAsync(SeriesRequest request, PersonId organiser, CancellationToken ct);
    Task<Result<GameNightSeriesDto>> EditSeriesAsync(Guid seriesId, SeriesRequest request, PersonId organiser, CancellationToken ct);
    /// <summary>End a series: no more nights open; nights already open stay.</summary>
    Task<Result<GameNightSeriesDto>> EndSeriesAsync(Guid seriesId, PersonId organiser, CancellationToken ct);
    /// <summary>Skip a date: no night is created then; an open night on that date is cancelled.</summary>
    Task<Result<GameNightSeriesDto>> SkipAsync(Guid seriesId, DateOnly date, PersonId organiser, CancellationToken ct);
    Task<Result<GameNightSeriesDto>> UnskipAsync(Guid seriesId, DateOnly date, PersonId organiser, CancellationToken ct);
    Task<Result<GameNightDto>> CreateOneOffAsync(OneOffNightRequest request, PersonId organiser, CancellationToken ct);
    Task<Result<GameNightDto>> CancelAsync(GameNightId nightId, PersonId organiser, CancellationToken ct);
    Task<Result<GameNightDto>> MoveAsync(GameNightId nightId, DateOnly to, PersonId organiser, CancellationToken ct);
    /// <summary>Registration: close now, or reopen (until a time, or until closed by hand when null).</summary>
    Task<Result<GameNightDto>> CloseRegistrationAsync(GameNightId nightId, PersonId organiser, CancellationToken ct);
    Task<Result<GameNightDto>> ReopenRegistrationAsync(GameNightId nightId, DateTimeOffset? until, PersonId organiser, CancellationToken ct);
    Task<Result<GameNightDto>> ExtendRegistrationAsync(GameNightId nightId, DateTimeOffset until, PersonId organiser, CancellationToken ct);
}

/// <summary>Opens the next night of each active series; safe to run twice (the minute worker runs it).</summary>
public interface IOpenNextNights
{
    Task<int> OpenDueAsync(CancellationToken ct);
}

public sealed record SeriesChanged(Guid SeriesId, string Change, string? Detail, PersonId? Actor) : DomainEvent, IAuditableEvent
{
    public Channel Channel => Channel.SignedIn;
    public string Action => $"Series{Change}";
    public string Subject => SeriesId.ToString();
    public string? Before => null;
    public string? After => Detail;
}

public sealed record RegistrationWindowChanged(GameNightId GameNightId, string Change, DateTimeOffset? ClosesAt, PersonId? Actor) : DomainEvent, IAuditableEvent
{
    public Channel Channel => Channel.SignedIn;
    public string Action => $"Registration{Change}";
    public string Subject => GameNightId.ToString();
    public string? Before => null;
    public string? After => ClosesAt?.ToString("O");
}

/// <summary>A phase schedule as text, as the club's settings store it: "HostCall=Tue 09:00/Wed 00:00;Voting=/Thu 00:00".</summary>
public static class PhaseRules
{
    public static IReadOnlyList<PhaseRuleDto> Parse(string? text)
    {
        var rules = new List<PhaseRuleDto>();
        foreach (var part in (text ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var bits = part.Split('=', 2);
            var sides = (bits.Length > 1 ? bits[1] : "").Split('/');
            rules.Add(new PhaseRuleDto(bits[0], ParseTime(sides[0]), sides.Length > 1 ? ParseTime(sides[1]) : null));
        }

        return rules;
    }

    public static string Format(IEnumerable<PhaseRuleDto> rules) =>
        string.Join(';', rules.Where(r => r.Opens is not null || r.Closes is not null).Select(r => $"{r.Phase}={Format(r.Opens)}/{Format(r.Closes)}"));

    private static WeekTimeDto? ParseTime(string text)
    {
        var bits = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (bits.Length != 2)
        {
            return null;
        }

        var days = Enum.GetValues<DayOfWeek>().Where(d => bits[0].Length >= 2 && d.ToString().StartsWith(bits[0], StringComparison.OrdinalIgnoreCase)).ToList();
        return days.Count == 1 && TimeOnly.TryParseExact(bits[1], "HH:mm", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var time)
            ? new WeekTimeDto(days[0], time)
            : null;
    }

    private static string Format(WeekTimeDto? t) =>
        t is null ? "" : $"{t.Day.ToString()[..3]} {t.Time.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture)}";
}
