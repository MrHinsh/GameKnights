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

    private readonly Dictionary<string, Type> _areas = new(StringComparer.Ordinal);

    public ScreenAreas Add(string area, Type component)
    {
        _areas[area] = component;
        return this;
    }

    /// <summary>The component for the area, or null when no option fills it.</summary>
    public Type? For(string area) => _areas.GetValueOrDefault(area);
}
