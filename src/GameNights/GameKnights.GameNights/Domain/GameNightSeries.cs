using System.Text.Json;
using GameKnights.GameNights.Contracts;

namespace GameKnights.GameNights.Domain;

/// <summary>
/// Nights that repeat (FR-008): every N weeks on a weekday, or monthly on a weekday (the 2nd Monday, the
/// last Friday), from a first night to an optional last one,
/// except the skipped dates. Venue, capacity and the phase schedule override the club's when set.
/// The recurrence is kept as an iCalendar RRULE (FREQ=WEEKLY;INTERVAL=N;BYDAY=XX, or FREQ=MONTHLY;BYDAY=2MO
/// with -1 for the last). Each skipped date may carry a reason ("Christmas week").
/// </summary>
public sealed class GameNightSeries
{
    private GameNightSeries() { }

    public Guid Id { get; private set; }
    public string Name { get; private set; } = "";
    public DayOfWeek Weekday { get; private set; }
    public int EveryWeeks { get; private set; } = 1;
    /// <summary>Null repeats every <see cref="EveryWeeks"/> weeks; 1 to 4 is that weekday of each month, -1 the last.</summary>
    public int? WeekOfMonth { get; private set; }
    public TimeOnly StartTime { get; private set; }
    public TimeOnly ClosingTime { get; private set; }
    public string? Venue { get; private set; }
    public int? Capacity { get; private set; }
    public DateOnly FirstNight { get; private set; }
    public DateOnly? LastNight { get; private set; }
    /// <summary>Skipped dates, yyyy-MM-dd, comma separated.</summary>
    public string Skipped { get; private set; } = "";
    /// <summary>The reasons given for skipped dates, JSON {"yyyy-MM-dd": "reason"}; null when none.</summary>
    public string? SkipReasons { get; private set; }
    /// <summary>The phase schedule (see <see cref="Domain.PhaseSchedule"/>); null uses the club's.</summary>
    public string? PhaseSchedule { get; private set; }
    /// <summary>The series' selection mode (FR-039), a name the club offers; null uses the club's.</summary>
    public string? SelectionMode { get; private set; }
    /// <summary>The table building strategy Build tables opens with for its nights; null uses the club's.</summary>
    public string? TableBuilding { get; private set; }
    /// <summary>The series' table limit (FR-008); null uses the club's.</summary>
    public int? Tables { get; private set; }
    public bool Ended { get; private set; }

    public string RRule => WeekOfMonth is { } n
        ? $"FREQ=MONTHLY;BYDAY={n}{Weekday.ToString()[..2].ToUpperInvariant()}"
        : $"FREQ=WEEKLY;INTERVAL={EveryWeeks};BYDAY={Weekday.ToString()[..2].ToUpperInvariant()}";

    /// <summary>The reason given for each skipped date that has one.</summary>
    public IReadOnlyDictionary<DateOnly, string> SkipReasonsByDate =>
        SkipReasons is null ? new Dictionary<DateOnly, string>()
        : JsonSerializer.Deserialize<Dictionary<string, string>>(SkipReasons)!.ToDictionary(p => DateOnly.ParseExact(p.Key, "yyyy-MM-dd"), p => p.Value);

    public IReadOnlyList<DateOnly> SkippedDates =>
        Skipped.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(d => DateOnly.ParseExact(d, "yyyy-MM-dd")).Order().ToList();

    /// <summary>What is wrong with the request, or null; <paramref name="phases"/> are the ones its selection mode declares, which its schedule may name.</summary>
    public static string? Problem(SeriesRequest r, IReadOnlyList<string>? phases = null) =>
        string.IsNullOrWhiteSpace(r.Name) ? "Give the series a name."
        : r.EveryWeeks is < 1 or > 8 ? "A series repeats every 1 to 8 weeks."
        : r.WeekOfMonth is { } n && n is not (>= 1 and <= 4 or -1) ? "A monthly series meets on the first to fourth, or the last, weekday of the month."
        : r.FirstNight.DayOfWeek != r.Weekday ? $"The first night must be a {r.Weekday}."
        : r.WeekOfMonth is { } w && !IsWeekOfMonth(r.FirstNight, w) ? $"The first night must be the {Ordinal(w)} {r.Weekday} of its month."
        : r.LastNight is { } last && last < r.FirstNight ? "The last night can't be before the first."
        : r.Capacity is < 0 ? "A participant limit can't be negative."
        : r.Tables is < 0 ? "A table limit can't be negative."
        : PhaseScheduleProblem(r, phases);

    private static string? PhaseScheduleProblem(SeriesRequest r, IReadOnlyList<string>? phases) => Domain.PhaseSchedule.Problem(r.PhaseSchedule, phases);

    public static GameNightSeries Create(SeriesRequest r)
    {
        var s = new GameNightSeries { Id = Guid.NewGuid() };
        s.Edit(r);
        return s;
    }

    public void Edit(SeriesRequest r)
    {
        Name = r.Name.Trim();
        Weekday = r.Weekday;
        WeekOfMonth = r.WeekOfMonth;
        EveryWeeks = r.WeekOfMonth is null ? r.EveryWeeks : 1;
        StartTime = r.StartTime;
        ClosingTime = r.ClosingTime;
        Venue = string.IsNullOrWhiteSpace(r.Venue) ? null : r.Venue.Trim();
        Capacity = r.Capacity is null or 0 ? null : r.Capacity;
        FirstNight = r.FirstNight;
        LastNight = r.LastNight;
        PhaseSchedule = r.PhaseSchedule is null ? null : Domain.PhaseSchedule.From(r.PhaseSchedule).ToString();
        Tables = r.Tables is null or 0 ? null : r.Tables;
    }

    /// <summary>The series' selection mode and table building strategy, already checked against what the club offers; null uses the club's.</summary>
    public void UseStrategies(string? selectionMode, string? tableBuilding)
    {
        SelectionMode = selectionMode;
        TableBuilding = tableBuilding;
    }

    public void End() => Ended = true;

    /// <summary>Skip a date, with an optional reason; skipping it again replaces the reason.</summary>
    public void Skip(DateOnly date, string? reason = null)
    {
        Skipped = string.Join(',', SkippedDates.Append(date).Distinct().Order().Select(d => d.ToString("yyyy-MM-dd")));
        var reasons = SkipReasonsByDate.ToDictionary();
        reasons.Remove(date);
        if (!string.IsNullOrWhiteSpace(reason))
        {
            reasons[date] = reason.Trim();
        }

        SetReasons(reasons);
    }

    public void Unskip(DateOnly date)
    {
        Skipped = string.Join(',', SkippedDates.Where(d => d != date).Select(d => d.ToString("yyyy-MM-dd")));
        var reasons = SkipReasonsByDate.ToDictionary();
        reasons.Remove(date);
        SetReasons(reasons);
    }

    private void SetReasons(Dictionary<DateOnly, string> reasons) =>
        SkipReasons = reasons.Count == 0 ? null
            : JsonSerializer.Serialize(reasons.OrderBy(p => p.Key).ToDictionary(p => p.Key.ToString("yyyy-MM-dd"), p => p.Value));

    /// <summary>Whether <paramref name="date"/> is the <paramref name="week"/>th (1 to 4) or last (-1) of its weekday in its month.</summary>
    public static bool IsWeekOfMonth(DateOnly date, int week) =>
        week == -1 ? date.AddDays(7).Month != date.Month : (date.Day - 1) / 7 + 1 == week;

    public static string Ordinal(int week) => week switch { 1 => "first", 2 => "second", 3 => "third", 4 => "fourth", _ => "last" };

    public bool Occurs(DateOnly date) =>
        date >= FirstNight && (LastNight is not { } last || date <= last) && date.DayOfWeek == Weekday
        && (WeekOfMonth is { } n ? IsWeekOfMonth(date, n) : (date.DayNumber - FirstNight.DayNumber) / 7 % EveryWeeks == 0);

    /// <summary>The first date on or after <paramref name="from"/> the series meets, skipped dates left out.</summary>
    public DateOnly? NextDate(DateOnly from)
    {
        if (Ended)
        {
            return null;
        }

        var skipped = SkippedDates.ToHashSet();
        var d = from < FirstNight ? FirstNight : from;
        for (var i = 0; i < 400; i++, d = d.AddDays(1))
        {
            if (LastNight is { } last && d > last)
            {
                return null;
            }

            if (Occurs(d) && !skipped.Contains(d))
            {
                return d;
            }
        }

        return null;
    }
}
