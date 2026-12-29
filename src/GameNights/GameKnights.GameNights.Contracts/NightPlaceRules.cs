namespace GameKnights.GameNights.Contracts;

/// <summary>When a night is full, and when someone must wait for a place (#113, docs/specs/game-nights/behaviour.md).</summary>
public static class NightPlaceRules
{
    /// <summary>Full only when a limit is set and reached; a night with no limit never fills.</summary>
    public static bool IsFull(int? attendeeLimit, int registered) => attendeeLimit is { } limit && registered >= limit;

    /// <summary>Places are kept for the people waiting (FR-008): the night is full, or anyone is on its waiting list.</summary>
    public static bool MustWaitForPlace(int? attendeeLimit, int registered, int waiting) =>
        IsFull(attendeeLimit, registered) || waiting > 0;
}
