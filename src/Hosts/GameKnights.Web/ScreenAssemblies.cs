using System.Reflection;
using GameKnights.Api.Client.Screens;

namespace GameKnights.Web;

/// <summary>
/// The .Razor projects whose pages the screens serve: each capability's shared screens and each
/// option's own. The Router and the host's component endpoints both read this list.
/// </summary>
public static class ScreenAssemblies
{
    public static IReadOnlyList<Assembly> All { get; } =
    [
        typeof(GameKnights.GameNights.Razor.Pages.OpenLink.GameNightPage).Assembly,
        typeof(GameKnights.Selection.Razor.PhaseBanner).Assembly,
        typeof(GameKnights.Selection.HostSelection.Volunteer.Razor.Pages.HostCall).Assembly,
        typeof(GameKnights.Selection.GameOffering.HostPicks.Razor.NominateGames).Assembly,
        typeof(GameKnights.Selection.ParticipantChoice.RankedChoice.Razor.EditPicks).Assembly,
        typeof(GameKnights.Selection.Modes.Democracy.Razor.SheetView).Assembly,
        typeof(GameKnights.Library.Razor.GameCard).Assembly,
        typeof(GameKnights.Seating.Razor.Pages.Organiser.Seating).Assembly,
        typeof(GameKnights.Membership.Razor.Pages.Organiser.Members).Assembly,
        typeof(GameKnights.Notifications.Razor.Pages.Me.Channels).Assembly,
        typeof(GameKnights.Stats.Razor.Pages.Stats).Assembly,
    ];

    /// <summary>
    /// The selection mode a screen belongs to: the one whose own screens project it is in
    /// (GameKnights.Selection.Modes.&lt;mode&gt;.Razor), so the mode's name is never written here.
    /// </summary>
    private static string ModeOf(Type screen) => screen.Assembly.GetName().Name!.Split('.')[^2];

    /// <summary>
    /// The components options bring to shared screens' areas: one option per slot today. A selection mode's own screens
    /// are registered with their mode, so only its nights show them.
    /// </summary>
    public static ScreenAreas Areas() => new ScreenAreas()
        .Add(ScreenAreas.GameOffering, typeof(GameKnights.Selection.GameOffering.HostPicks.Razor.NominateGames))
        .Add(ScreenAreas.ParticipantChoice, typeof(GameKnights.Selection.ParticipantChoice.RankedChoice.Razor.EditPicks))
        .Add(ScreenAreas.NightView, typeof(GameKnights.Selection.Modes.Democracy.Razor.SheetView), ModeOf(typeof(GameKnights.Selection.Modes.Democracy.Razor.SheetView)))
        .Add(ScreenAreas.NightViewSwitch, typeof(GameKnights.Selection.Modes.Democracy.Razor.ViewLine), ModeOf(typeof(GameKnights.Selection.Modes.Democracy.Razor.ViewLine)))
        .Add(ScreenAreas.JoinName, typeof(GameKnights.GameNights.Razor.Pages.OpenLink.JoinName));
}
