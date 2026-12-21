using GameKnights.People.Contracts;

namespace GameKnights.Api.Client.Screens;

/// <summary>
/// Which view a night opens in (#113). Sheet view and the "Sheet view | Night page" line are a Democracy night's alone:
/// a night of any other selection mode is only ever the Night page.
/// </summary>
public static class NightViewChoice
{
    /// <summary>The selection mode Sheet view belongs to.</summary>
    public const string DemocracyMode = "Democracy";

    /// <summary>True when the night's selection mode is Democracy.</summary>
    public static bool IsDemocracy(string? mode) => string.Equals(mode, DemocracyMode, StringComparison.Ordinal);

    /// <summary>
    /// True when the night opens in Sheet view: a Democracy night, and this visit's ?view= if it names a view, else the
    /// view this browser remembers, else the night's own (the person's view, else the club's Default view).
    /// </summary>
    public static bool OpensInSheet(string? mode, string? asked, DemocracyView? remembered, DemocracyView effective) =>
        IsDemocracy(mode)
        && (Enum.TryParse<DemocracyView>(asked, ignoreCase: true, out var v) ? v : remembered ?? effective) == DemocracyView.SheetView;
}
