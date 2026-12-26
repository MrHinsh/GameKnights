using GameKnights.People.Contracts;

namespace GameKnights.Api.Client.Screens;

/// <summary>
/// Which of the two presentations a night opens in (#113): the whole night at once, or guided. Only a night whose selection
/// mode brings a whole-night view has the choice; <see cref="ScreenAreas"/> says which do.
/// </summary>
public static class NightPresentationChoice
{
    /// <summary>
    /// True when the night opens whole: this visit's ?view= if it names a presentation, else the
    /// one this browser remembers, else the night's own (the person's, else the club's).
    /// </summary>
    public static bool OpensWholeNight(string? asked, NightPresentation? remembered, NightPresentation effective) =>
        (NightPresentationName.Parse(asked) ?? remembered ?? effective) == NightPresentation.WholeNight;
}
