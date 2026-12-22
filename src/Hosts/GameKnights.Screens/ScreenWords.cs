namespace GameKnights.Screens;

/// <summary>Words more than one page shows, as the boards write them. They are the screens' own: the system has its own names.</summary>
public static class ScreenWords
{
    /// <summary>What someone who will play any game shows in place of picks (#113; the club's sheet's own words).</summary>
    public const string AnyGame = "Any Game (No Preference)";

    /// <summary>Host games, before hosts can offer.</summary>
    public const string OfferingNotOpen = "Offering isn't open yet, so no game can be added.";

    /// <summary>Host games, once hosts can no longer offer.</summary>
    public const string OfferingClosed = "Offering has closed, so no game can be added or changed.";

    /// <summary>
    /// Why someone who isn't coming can't offer a game (#113, FR-008), in Host games on Sheet view and the Night page: they
    /// are waiting for a place, the night is full, or its free places are kept for the people waiting.
    /// </summary>
    public static string NoPlaceToOffer(bool waiting, bool full) =>
        waiting ? "You're on the Reserves List. You can offer games once you have a place."
        : full ? "This night is full. Join the reserves, and once you have a place you can offer a game."
        : "This night's free places are kept for the people on the Reserves List. Join the reserves, and once you have a place you can offer a game.";
}