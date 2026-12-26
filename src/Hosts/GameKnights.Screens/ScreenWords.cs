namespace GameKnights.Screens;

/// <summary>Words more than one page shows, as the boards write them. They are the screens' own: the system has its own names.</summary>
public static class ScreenWords
{
    /// <summary>What someone who will play any game shows in place of picks (#113; the club's sheet's own words).</summary>
    public const string AnyGame = "Any Game (No Preference)";

    /// <summary>The same, once they have said how heavy ("Light", "Medium" or "Heavy"; #113, FR-027): "Any Game (Light)".</summary>
    public static string AnyGameOf(string? preferredComplexity) => preferredComplexity is null ? AnyGame : $"Any Game ({preferredComplexity})";

    /// <summary>Host games, before hosts can offer.</summary>
    public const string OfferingNotOpen = "Offering isn't open yet, so no game can be added.";

    /// <summary>Host games, once hosts can no longer offer.</summary>
    public const string OfferingClosed = "Offering has closed, so no game can be added or changed.";

    /// <summary>Your choices on Sheet view, before picking opens, with when it does if the night has a time for it.</summary>
    public static string PickingNotOpen(DateTimeOffset? opens) =>
        "Picking isn't open yet." + (opens is { } at ? $" It opens {at.ToLocalTime():dddd d MMMM} at {at.ToLocalTime():HH:mm}." : "");

    /// <summary>Your choices on Sheet view, once picking has closed.</summary>
    public const string PickingClosed = "Picking has closed.";

    /// <summary>
    /// What someone on the Reserves List is told (#113): the next place that frees up is theirs until voting closes; after that an
    /// organiser gives the places (NightPage.html, NightsList.dc.html).
    /// </summary>
    public static string OnTheReservesList(bool votingClosed, string? night = null) =>
        $"You're on the Reserves List{(night is null ? "" : $" for {night}")}. {(votingClosed ? "An organiser can give you a place if one frees up." : "A reserve gets the next place that frees up.")}";

    /// <summary>
    /// Why someone who isn't coming can't offer a game (#113, FR-008), in Host games on Sheet view and the Night page: they
    /// are waiting for a place, or the night is full. Free places go to the reserves as soon as a phase opens, so a night with
    /// room that they are not in yet is a moment's state: it gets the full night's own words, without saying it is full.
    /// </summary>
    public static string NoPlaceToOffer(bool waiting, bool full) =>
        waiting ? "You're on the Reserves List. You can offer games once you have a place."
        : full ? "This night is full. Join the reserves, and once you have a place you can offer a game."
        : JoinTheReserves;

    /// <summary>What joining the reserves gives someone while the host call or voting is open (#113, FR-008).</summary>
    public const string JoinTheReserves = "Join the reserves and you get the next place that frees up.";

    /// <summary>"1st": a person's place on the Reserves List; null when they are not on it.</summary>
    public static string? ReservePlace(IEnumerable<Guid> waiting, Guid? person)
    {
        var at = waiting.Select((id, i) => (Id: id, Place: i + 1)).FirstOrDefault(x => x.Id == person).Place;
        return at switch
        {
            0 => null,
            _ when at % 100 is 11 or 12 or 13 => $"{at}th",
            _ => at + (at % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" },
        };
    }
}