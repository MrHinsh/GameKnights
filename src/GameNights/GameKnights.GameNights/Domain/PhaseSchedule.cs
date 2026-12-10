using GameKnights.GameNights.Contracts;

namespace GameKnights.GameNights.Domain;

/// <summary>
/// When each phase opens and closes, counted from the night (FR-009). A phase with no close here closes
/// when the organiser closes it, the default; nothing is scheduled unless the club, a series or a night
/// says so. Stored as text: "HostCall=Tue 09:00/Tue 23:59;Voting=/Wed 23:59", each side optional (empty
/// opens: when the phase before closes, or at once for the first). A night has two phases; voting is how
/// people sign up, so an old "Registration=" rule is read and dropped.
/// </summary>
public sealed record PhaseSchedule(IReadOnlyList<PhaseRuleDto> Rules)
{
    public static readonly string[] Phases = ["HostCall", "Voting"];

    public static PhaseSchedule Manual { get; } = new([]);

    public bool IsManual => Rules.All(r => r.Closes is null && r.Opens is null);

    public PhaseRuleDto? For(string phase) => Rules.FirstOrDefault(r => r.Phase == phase);

    public static PhaseSchedule Parse(string? text) => new(PhaseRules.Parse(text));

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

        return PhaseRules.ReminderProblem(rules);
    }

    public static PhaseSchedule From(IReadOnlyList<PhaseRuleDto>? rules) =>
        new((rules ?? []).Where(r => r.Opens is not null || r.Closes is not null).ToList());

    public override string ToString() => PhaseRules.Format(Rules);

    /// <summary>
    /// The times for one night: each weekday and time is the last one at or before the night starts, in
    /// the club's time zone.
    /// </summary>
    public IReadOnlyList<PhaseTimesDto> For(DateOnly date, TimeOnly start, TimeZoneInfo zone) =>
        Rules.Select(r => new PhaseTimesDto(r.Phase, At(r.Opens, date, start, zone), At(r.Closes, date, start, zone),
            r.Closes is null ? null : r.RemindMinutesBefore)).ToList();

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
}
