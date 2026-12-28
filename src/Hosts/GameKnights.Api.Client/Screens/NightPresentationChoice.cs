using GameKnights.People.Contracts;

namespace GameKnights.Api.Client.Screens;

/// <summary>
/// How a night is presented when it opens (#113). The whole night at once, and the switch between it and guided, are a
/// Democracy night's alone: a night of any other selection mode is only ever guided.
/// </summary>
public static class NightPresentationChoice
{
    /// <summary>The selection mode the whole-night presentation belongs to.</summary>
    public const string DemocracyMode = "Democracy";

    /// <summary>True when the night's selection mode is Democracy.</summary>
    public static bool IsDemocracy(string? mode) => string.Equals(mode, DemocracyMode, StringComparison.Ordinal);

    /// <summary>
    /// True when the night opens whole: a Democracy night, and this visit's ?view= if it names a presentation, else the
    /// one this browser remembers, else the night's own (the person's, else the club's).
    /// </summary>
    public static bool OpensWholeNight(string? mode, string? asked, NightPresentation? remembered, NightPresentation? effective) =>
        IsDemocracy(mode)
        && (NightPresentationName.Parse(asked) ?? remembered ?? effective) == NightPresentation.WholeNight;
}
