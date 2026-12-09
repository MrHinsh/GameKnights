using System.Globalization;
using GameKnights.GameNights.Contracts;

namespace GameKnights.GameNights.Domain;

/// <summary>
/// When each phase opens and closes, counted from the night (FR-009). A phase with no close here closes
/// when the organiser closes it, the default; nothing is scheduled unless the club, a series or a night
/// says so. Stored as text: "HostCall=Tue 09:00/Tue 23:59;Voting=/Wed 23:59;Registration=/Mon 17:00",
/// each side optional (empty opens: when the phase before closes, or at once for the first).
/// </summary>
public sealed record PhaseSchedule(IReadOnlyList<PhaseRuleDto> Rules)
{
    public static readonly string[] Phases = ["HostCall", "Voting", "Registration"];

    public static PhaseSchedule Manual { get; } = new([]);

    public bool IsManual => Rules.All(r => r.Closes is null && r.Opens is null);

    public PhaseRuleDto? For(string phase) => Rules.FirstOrDefault(r => r.Phase == phase);

    public static PhaseSchedule Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return Manual;
        }

        var rules = new List<PhaseRuleDto>();
        foreach (var part in text.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var (phase, times) = (part.Split('=')[0], part.Contains('=') ? part.Split('=')[1] : "");
            var sides = times.Split('/');
            rules.Add(new PhaseRuleDto(phase, ParseTime(sides[0]), sides.Length > 1 ? ParseTime(sides[1]) : null));
        }

        return new(rules);
    }

    /// <summary>Checks a schedule from a request; null when it is fine.</summary>
    public static string? Problem(IReadOnlyList<PhaseRuleDto>? rules)
    {
        foreach (var r in rules ?? [])
        {
            if (!Phases.Contains(r.Phase))
            {
                return $"There's no phase called \"{r.Phase}\".";
            }
        }

        return null;
    }

    public static PhaseSchedule From(IReadOnlyList<PhaseRuleDto>? rules) =>
        new((rules ?? []).Where(r => r.Opens is not null || r.Closes is not null).ToList());

    public override string ToString() =>
        string.Join(';', Rules.Select(r => $"{r.Phase}={Format(r.Opens)}/{Format(r.Closes)}"));

    /// <summary>
    /// The times for one night: each weekday and time is the last one at or before the night starts, in
    /// the club's time zone.
    /// </summary>
    public IReadOnlyList<PhaseTimesDto> For(DateOnly date, TimeOnly start, TimeZoneInfo zone) =>
        Rules.Select(r => new PhaseTimesDto(r.Phase, At(r.Opens, date, start, zone), At(r.Closes, date, start, zone))).ToList();

    private static DateTimeOffset? At(WeekTimeDto? t, DateOnly date, TimeOnly start, TimeZoneInfo zone)
    {
        if (t is null)
        {
            return null;
        }

        var night = date.ToDateTime(start);
        var day = date;
        while (day.DayOfWeek != t.Day || day.ToDateTime(t.Time) > night)
        {
            day = day.AddDays(-1);
        }

        var local = day.ToDateTime(t.Time);
        return new DateTimeOffset(local, zone.GetUtcOffset(local));
    }

    private static WeekTimeDto? ParseTime(string text)
    {
        var bits = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (bits.Length != 2)
        {
            return null;
        }

        var day = Enum.GetValues<DayOfWeek>().First(d => d.ToString().StartsWith(bits[0], StringComparison.OrdinalIgnoreCase));
        return new WeekTimeDto(day, TimeOnly.ParseExact(bits[1], "HH:mm", CultureInfo.InvariantCulture));
    }

    private static string Format(WeekTimeDto? t) =>
        t is null ? "" : $"{t.Day.ToString()[..3]} {t.Time.ToString("HH:mm", CultureInfo.InvariantCulture)}";
}
