using GameKnights.Membership.Contracts;
using GameKnights.SharedKernel;

namespace GameKnights.Api.Screens;

/// <summary>
/// A list's <c>from</c> and <c>to</c> filters: dates in the club's local time, both included (the audit trail, FR-031, and the
/// feedback about the app, #113), as the times to look between.
/// </summary>
internal static class ClubDays
{
    /// <summary>An end date before the start date is refused; null when the two can be used.</summary>
    public static Refusal? Refused(DateOnly? from, DateOnly? to) =>
        from is { } f && to is { } t && t < f ? Refuse.Invalid("dates-invalid", "The end date is before the start date.") : null;

    /// <summary>At or after the start of the first day and before the end of the last; null where that end is open.</summary>
    public static (DateTimeOffset? From, DateTimeOffset? Before) Between(DateOnly? from, DateOnly? to, ClubSettingsDto club)
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById(club.TimeZone);
        DateTimeOffset StartOf(DateOnly day)
        {
            var local = day.ToDateTime(TimeOnly.MinValue);
            return new DateTimeOffset(local, zone.GetUtcOffset(local));
        }

        return (from is { } first ? StartOf(first) : null, to is { } last ? StartOf(last.AddDays(1)) : null);
    }
}