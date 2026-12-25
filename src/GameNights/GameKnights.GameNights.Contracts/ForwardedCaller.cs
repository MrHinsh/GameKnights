namespace GameKnights.GameNights.Contracts;

/// <summary>
/// The browser behind a screen's API call (FR-101-4). The screens call the API from the server, so without this every
/// browser would look like the server itself. The web host seals a key for the browser with the app's Data Protection
/// keys under <see cref="Purpose"/> and sends it in <see cref="Header"/>; the API trusts the header only when it opens
/// with those keys, so a direct caller cannot make one up. It is used to count calls against limits, and by MemberAsking to prove that
/// a screen's call is for the name-only member this browser remembers (FR-101-12), so only that member reads their own
/// remembered marks, and by NightViewer to know who is looking at a night (#113).
/// </summary>
public static class ForwardedCaller
{
    public const string Header = "X-GameKnights-Caller";
    public const string Purpose = "GameKnights.ForwardedCaller.v1";

    /// <summary>How long a sealed key is accepted; each call seals a fresh one.</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);

    private const string Attendee = "attendee:";

    /// <summary>The key for a browser that remembers a name-only member, with the club link it came through (a reset link remembers nobody).</summary>
    public static string AttendeeKey(Guid person, string link) => $"{Attendee}{person}|{link}";

    /// <summary>The member and club link an opened key names; null when it is some other browser's key.</summary>
    public static (Guid PersonId, string Link)? ReadAttendee(string? key)
    {
        if (key is null || !key.StartsWith(Attendee, StringComparison.Ordinal))
        {
            return null;
        }

        var parts = key[Attendee.Length..].Split('|', 2);
        return Guid.TryParse(parts[0], out var person) ? (person, parts.Length > 1 ? parts[1] : "") : null;
    }
}
