using GameKnights.SharedKernel;

namespace GameKnights.Selection.Domain.Settings;

/// <summary>
/// The club's default selection mode (#117), Selection's own: the mode a new night's settings snapshot takes. One row;
/// a club that has set none names no mode, and Selection's SelectionModeForNight picks the one a night runs.
/// </summary>
public sealed class ClubSelectionDefaults
{
    /// <summary>
    /// The defaults of a club that has set none: no mode named, so the host's first registered mode runs. A fresh
    /// instance each time, so nothing can change the shared default.
    /// </summary>
    public static ClubSelectionDefaults Unset => new() { Mode = "" };

    private ClubSelectionDefaults() { }

    public int Id { get; private set; } = 1;

    public string Mode { get; private set; } = "";

    public static ClubSelectionDefaults Start(string mode) => new() { Mode = mode };

    public void Set(string mode) => Mode = mode;
}
