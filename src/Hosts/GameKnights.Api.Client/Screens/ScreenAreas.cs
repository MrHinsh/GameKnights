namespace GameKnights.Api.Client.Screens;

/// <summary>
/// The components options bring to the named areas of shared screens (docs/archive/design.md, Option
/// screens). The screen host fills it from the option .Razor projects it serves; a shared screen asks
/// for its area's component by name and renders it with DynamicComponent, so it never names an option.
/// An area with no component shows nothing.
/// </summary>
public sealed class ScreenAreas
{
    /// <summary>The host page's "Offer games" area: where a host offers the games they'll bring.</summary>
    public const string GameOffering = "GameOffering";

    /// <summary>The game night page's "Players choose" area: where a participant's choice is edited.</summary>
    public const string ParticipantChoice = "ParticipantChoice";

    /// <summary>
    /// The Night page's other view of a night (#113): the selection mode's own layout, such as Democracy's Sheet view. The
    /// Night page shows it in place of its own content when the night opens in that view.
    /// </summary>
    public const string NightView = "NightView";

    /// <summary>The view line on the Night page (#113): switches to the mode's own view of the night, such as Sheet view.</summary>
    public const string NightViewSwitch = "NightViewSwitch";

    /// <summary>The one name field of "Join name" (the Night page, Nights and Sheet view's sheet, #113).</summary>
    public const string JoinName = "JoinName";

    private readonly Dictionary<(string Area, string? Mode), Type> _areas = [];

    /// <summary>
    /// Fills an area. A screen a selection mode brings names its <paramref name="mode"/>, so only that mode's nights show
    /// it; one with no mode shows on every night.
    /// </summary>
    public ScreenAreas Add(string area, Type component, string? mode = null)
    {
        _areas[(area, mode)] = component;
        return this;
    }

    /// <summary>The component every night shows in the area, or null when no option fills it for every night.</summary>
    public Type? For(string area) => _areas.GetValueOrDefault((area, null));

    /// <summary>
    /// The component for the area on a night of the mode: the mode's own, else the one every night shows; null when
    /// there is neither. The page passes the night's mode and never compares its name.
    /// </summary>
    public Type? For(string area, string? mode) => _areas.GetValueOrDefault((area, mode)) ?? For(area);
}
