using GameKnights.SharedKernel;

namespace GameKnights.Selection.Domain.Settings;

/// <summary>
/// The club's default selection mode (#117), Selection's own: the mode a new night's settings snapshot takes. One row;
/// a club that has set none names no mode, and Selection's mode resolver picks the one a night runs.
/// </summary>
public sealed class ClubSelectionDefaults
{
    /// <summary>No mode named: the resolver picks.</summary>
    public const string Unset = "";

    private ClubSelectionDefaults() { }

    public int Id { get; private set; } = 1;

    public string Mode { get; private set; } = Unset;

    public static ClubSelectionDefaults Start(string mode) => new() { Mode = mode };

    public void Set(string mode) => Mode = mode;
}
