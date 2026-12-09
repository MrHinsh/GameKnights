using GameKnights.GameNights.Contracts;

namespace GameKnights.GameNights.Domain;

/// <summary>
/// Nights that repeat (FR-008): every N weeks on a weekday, from a first night to an optional last one,
/// except the skipped dates. Venue, capacity and the phase schedule override the club's when set.
/// The recurrence is kept as an iCalendar RRULE (FREQ=WEEKLY;INTERVAL=N;BYDAY=XX); only weekly rules
/// are offered in this slice.
/// </summary>
public sealed class GameNightSeries
{
    private GameNightSeries() { }

    public Guid Id { get; private set; }
    public string Name { get; private set; } = "";
    public DayOfWeek Weekday { get; private set; }
    public int EveryWeeks { get; private set; } = 1;
    public TimeOnly StartTime { get; private set; }
    public TimeOnly ClosingTime { get; private set; }
    public string? Venue { get; private set; }
    public int? Capacity { get; private set; }
    public DateOnly FirstNight { get; private set; }
    public DateOnly? LastNight { get; private set; }
    /// <summary>Skipped dates, yyyy-MM-dd, comma separated.</summary>
    public string Skipped { get; private set; } = "";
    /// <summary>The phase schedule (see <see cref="Domain.PhaseSchedule"/>); null uses the club's.</summary>
    public string? PhaseSchedule { get; private set; }
    public bool Ended { get; private set; }

    public string RRule => $"FREQ=WEEKLY;INTERVAL={EveryWeeks};BYDAY={Weekday.ToString()[..2].ToUpperInvariant()}";

    public IReadOnlyList<DateOnly> SkippedDates =>
        Skipped.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(d => DateOnly.ParseExact(d, "yyyy-MM-dd")).Order().ToList();

    public static string? Problem(SeriesRequest r) =>
        string.IsNullOrWhiteSpace(r.Name) ? "Give the series a name."
        : r.EveryWeeks is < 1 or > 8 ? "A series repeats every 1 to 8 weeks."
        : r.FirstNight.DayOfWeek != r.Weekday ? $"The first night must be a {r.Weekday}."
        : r.LastNight is { } last && last < r.FirstNight ? "The last night can't be before the first."
        : r.Capacity is < 0 ? "An attendee limit can't be negative."
        : PhaseScheduleProblem(r);

    private static string? PhaseScheduleProblem(SeriesRequest r) => Domain.PhaseSchedule.Problem(r.PhaseSchedule);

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
        EveryWeeks = r.EveryWeeks;
        StartTime = r.StartTime;
        ClosingTime = r.ClosingTime;
        Venue = string.IsNullOrWhiteSpace(r.Venue) ? null : r.Venue.Trim();
        Capacity = r.Capacity is null or 0 ? null : r.Capacity;
        FirstNight = r.FirstNight;
        LastNight = r.LastNight;
        PhaseSchedule = r.PhaseSchedule is null ? null : Domain.PhaseSchedule.From(r.PhaseSchedule).ToString();
    }

    public void End() => Ended = true;

    public void Skip(DateOnly date) =>
        Skipped = string.Join(',', SkippedDates.Append(date).Distinct().Order().Select(d => d.ToString("yyyy-MM-dd")));

    public void Unskip(DateOnly date) =>
        Skipped = string.Join(',', SkippedDates.Where(d => d != date).Select(d => d.ToString("yyyy-MM-dd")));

    public bool Occurs(DateOnly date) =>
        date >= FirstNight && (LastNight is not { } last || date <= last) && date.DayOfWeek == Weekday
        && (date.DayNumber - FirstNight.DayNumber) / 7 % EveryWeeks == 0;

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
