using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;

namespace GameKnights.GameNights.Contracts;

/// <summary>A weekday and time, counted back from the night (the last one at or before it starts).</summary>
public sealed record WeekTimeDto(DayOfWeek Day, TimeOnly Time);

/// <summary>
/// When one phase opens and closes on a schedule; a null close means the organiser closes it. Up to 3
/// "closes soon" reminders, each so many minutes before a scheduled close (FR-056); none unless set.
/// </summary>
public sealed record PhaseRuleDto(string Phase, WeekTimeDto? Opens, WeekTimeDto? Closes, IReadOnlyList<int>? RemindMinutesBefore = null);

/// <summary>One phase's times for one night; null means "when the organiser decides".</summary>
public sealed record PhaseTimesDto(string Phase, DateTimeOffset? OpensAt, DateTimeOffset? ClosesAt, IReadOnlyList<int>? RemindMinutesBefore = null);

/// <summary>
/// How a series repeats: every N weeks on a weekday (iCalendar FREQ=WEEKLY;INTERVAL=N;BYDAY=..), or, when
/// WeekOfMonth is set, monthly on that weekday (1 to 4, or -1 for the last; FREQ=MONTHLY;BYDAY=2MO).
/// Skips lists each skipped date with the reason given, if any.
/// </summary>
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
    bool Ended,
    int? WeekOfMonth = null,
    IReadOnlyList<SkippedDateDto>? Skips = null,
    string? SelectionMode = null,
    string? TableBuilding = null,
    int? Tables = null);

/// <summary>A series as another module needs it: what it is called, when and where it meets, its skipped dates and whether it has ended.</summary>
public sealed record GameNightSeriesSummaryDto(
    Guid Id, string Name, DayOfWeek Weekday, TimeOnly StartTime, TimeOnly ClosingTime, string? Venue, IReadOnlyList<DateOnly> SkippedDates, bool Ended);

/// <summary>A skipped date of a series and the reason given for it ("Christmas week"), if any.</summary>
public sealed record SkippedDateDto(DateOnly Date, string? Reason);

/// <summary>
/// Create or edit a series. Venue, capacity, table limit, the phase schedule (with its "closes soon" reminders), the
/// selection mode and the table building strategy fall back to the club's when empty (FR-008, FR-039). SelectionMode and
/// TableBuilding are names the club offers; Tables is the most tables a night may run (0 or empty: the club's).
/// </summary>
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
    IReadOnlyList<PhaseRuleDto>? PhaseSchedule,
    int? WeekOfMonth = null,
    string? SelectionMode = null,
    string? TableBuilding = null,
    int? Tables = null);

/// <summary>
/// A one-off night. The start time is required; an empty end time, venue and capacity come from the club; its
/// phases follow the club's phase schedule. SelectionMode and TableBuilding name the night's selection mode and
/// the table building strategy Build tables opens with (T070, T100), from those the club offers; empty uses the club's.
/// </summary>
public sealed record OneOffNightRequest(
    DateOnly Date,
    TimeOnly? StartTime,
    TimeOnly? ClosingTime,
    string? Name,
    string? Venue,
    int? Capacity,
    string? SelectionMode = null,
    string? TableBuilding = null);

/// <summary>
/// The selection modes and table building strategies the club offers, by option name (the host answers from
/// Selection's and Seating's registries), so a night is only given one that exists. Each answers the stored
/// name for a name in any case, or null when the club doesn't offer it.
/// </summary>
public interface IOfferedNightStrategies
{
    string? SelectionMode(string name);
    string? TableBuilding(string name);

    /// <summary>
    /// The phases of a selection mode, by the ids it gives them, in order: what a phase schedule may name. An empty name is the
    /// club's own mode; null when the club doesn't offer the mode.
    /// </summary>
    Task<IReadOnlyList<string>?> PhasesOfAsync(string? selectionMode, CancellationToken ct);

    /// <summary>
    /// A night as the API answers it (#117, FR-007): GameNights stores a selection mode and table building strategy only
    /// when one was chosen, so the host fills the rest from Selection (the night's mode) and Seating (the night's strategy).
    /// </summary>
    Task<GameNightDto> AnswerAsync(GameNightDto night, CancellationToken ct) => Task.FromResult(night);
}

public interface IScheduleNights
{
    Task<Result<IReadOnlyList<GameNightSeriesDto>>> ListSeriesAsync(PersonId organiser, CancellationToken ct);
    Task<Result<GameNightSeriesDto>> CreateSeriesAsync(SeriesRequest request, PersonId organiser, CancellationToken ct);
    Task<Result<GameNightSeriesDto>> EditSeriesAsync(Guid seriesId, SeriesRequest request, PersonId organiser, CancellationToken ct);
    /// <summary>End a series: no more nights open. Its open nights after today are cancelled when nobody has signed up or is waiting for a place; today's, and any with someone on it, stay.</summary>
    Task<Result<GameNightSeriesDto>> EndSeriesAsync(Guid seriesId, PersonId organiser, CancellationToken ct);
    /// <summary>Skip a date, with an optional reason: no night is created then; an open night on that date is cancelled.</summary>
    Task<Result<GameNightSeriesDto>> SkipAsync(Guid seriesId, DateOnly date, string? reason, PersonId organiser, CancellationToken ct);
    Task<Result<GameNightSeriesDto>> UnskipAsync(Guid seriesId, DateOnly date, PersonId organiser, CancellationToken ct);
    Task<Result<GameNightDto>> CreateOneOffAsync(OneOffNightRequest request, PersonId organiser, CancellationToken ct);
    Task<Result<GameNightDto>> CancelAsync(GameNightId nightId, PersonId organiser, CancellationToken ct);
    Task<Result<GameNightDto>> MoveAsync(GameNightId nightId, DateOnly to, PersonId organiser, CancellationToken ct);
    /// <summary>Change an open night's venue, closing time, attendee limit or table limit (M50); what is left empty stays, 0 clears a limit.</summary>
    Task<Result<GameNightDto>> ChangeAsync(GameNightId nightId, NightChange change, PersonId organiser, CancellationToken ct);
}

/// <summary>What changes on an open night (M50, `change_night`): empty leaves it as it is; 0 clears the attendee or table limit.</summary>
public sealed record NightChange(string? Venue = null, TimeOnly? ClosingTime = null, int? Capacity = null, int? Tables = null);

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

/// <summary>No longer raised (there is no registration phase); kept so events already stored still read.</summary>
public sealed record RegistrationWindowChanged(GameNightId GameNightId, string Change, DateTimeOffset? ClosesAt, PersonId? Actor) : DomainEvent, IAuditableEvent
{
    public Channel Channel => Channel.SignedIn;
    public string Action => $"Registration{Change}";
    public string Subject => GameNightId.ToString();
    public string? Before => null;
    public string? After => ClosesAt?.ToString("O");
}

/// <summary>
/// A phase schedule as text, as the club's settings store it: "HostCall=Tue 09:00/Wed 00:00;Voting=/Thu 00:00/180,60",
/// the optional third side being the "closes soon" reminders in minutes before the close.
/// </summary>
public static class PhaseRules
{
    public static IReadOnlyList<PhaseRuleDto> Parse(string? text)
    {
        var rules = new List<PhaseRuleDto>();
        foreach (var part in (text ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var bits = part.Split('=', 2);
            // Older schedules had a Registration phase; signing up is now part of voting, so it is read and dropped.
            if (bits[0].Equals("Registration", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var sides = (bits.Length > 1 ? bits[1] : "").Split('/');
            rules.Add(new PhaseRuleDto(bits[0], ParseTime(sides[0]), sides.Length > 1 ? ParseTime(sides[1]) : null,
                sides.Length > 2 ? ParseMinutes(sides[2]) : null));
        }

        return rules;
    }

    public static string Format(IEnumerable<PhaseRuleDto> rules) =>
        string.Join(';', rules.Where(r => r.Opens is not null || r.Closes is not null).Select(r =>
            $"{r.Phase}={Format(r.Opens)}/{Format(r.Closes)}" + (r.RemindMinutesBefore is { Count: > 0 } m ? "/" + string.Join(',', m) : "")));

    /// <summary>Up to 3 "closes soon" reminders per phase (FR-056, decided 2026-12-10).</summary>
    public const int MaxReminders = 3;

    /// <summary>The longest lead time: a week before the close.</summary>
    public const int MaxReminderMinutes = 7 * 24 * 60;

    /// <summary>What is wrong when a schedule names a phase its selection mode doesn't declare (<paramref name="phases"/>; null when they are not known); null when it is fine.</summary>
    public static string? UnknownPhaseProblem(IEnumerable<PhaseRuleDto>? rules, IReadOnlyList<string>? phases) =>
        phases is not null && (rules ?? []).FirstOrDefault(r => !phases.Contains(r.Phase)) is { } unknown ? $"There's no phase called \"{unknown.Phase}\"." : null;

    /// <summary>The rules for these phases only: a schedule kept from another selection mode names phases this one doesn't have. With no phases known, every rule.</summary>
    public static IReadOnlyList<PhaseRuleDto> For(IReadOnlyList<PhaseRuleDto> rules, IReadOnlyCollection<string> phases) =>
        phases.Count == 0 ? rules : rules.Where(r => phases.Contains(r.Phase)).ToList();

    /// <summary>What is wrong with a schedule's reminders; null when they are fine.</summary>
    public static string? ReminderProblem(IEnumerable<PhaseRuleDto>? rules)
    {
        foreach (var r in rules ?? [])
        {
            if (r.RemindMinutesBefore is not { Count: > 0 } reminders)
            {
                continue;
            }

            if (r.Closes is null)
            {
                return $"Reminders need a scheduled close, and {r.Phase} closes by hand.";
            }

            if (reminders.Count > MaxReminders)
            {
                return $"A phase can have up to {MaxReminders} \"closes soon\" reminders.";
            }

            if (reminders.Any(m => m <= 0 || m > MaxReminderMinutes) || reminders.Distinct().Count() != reminders.Count)
            {
                return $"Each reminder is a different number of minutes before the close, from 1 to {MaxReminderMinutes} (a week).";
            }
        }

        return null;
    }

    private static List<int>? ParseMinutes(string text)
    {
        var minutes = text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(s => int.TryParse(s, System.Globalization.CultureInfo.InvariantCulture, out var m) ? m : 0).Where(m => m > 0).ToList();
        return minutes.Count > 0 ? minutes : null;
    }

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
