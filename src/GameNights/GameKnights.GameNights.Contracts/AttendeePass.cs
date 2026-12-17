namespace GameKnights.GameNights.Contracts;

/// <summary>
/// What this browser's attendee cookie says: it came through the club's link (an open link or the
/// invite link) and, once they gave it, the name-only member it belongs to. Never an account. <paramref name="Browser"/>
/// is a random id for this browser, kept for the cookie's life, so limits count each browser on its own (FR-101-4).
/// </summary>
public sealed record AttendeePass(string Link, Guid? PersonId, Guid? Browser = null);

/// <summary>
/// Reads the attendee cookie of the browser request being rendered. Only a page rendered from a
/// browser request (prerendering) can read it; an interactive page keeps what it read then.
/// </summary>
public interface IAttendeePassReader
{
    AttendeePass? Read();
}

/// <summary>Where a page sends the browser to remember a name or forget it (set by the API's cookie endpoints).</summary>
public static class AttendeePassPaths
{
    public static string Remember(string link, Guid personId, string returnUrl) =>
        $"/attend/remember?link={Uri.EscapeDataString(link)}&person={personId}&returnUrl={Uri.EscapeDataString(returnUrl)}";

    public static string Forget(string returnUrl) => $"/attend/forget?returnUrl={Uri.EscapeDataString(returnUrl)}";
}
