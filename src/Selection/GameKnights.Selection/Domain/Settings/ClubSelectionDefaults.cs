using GameKnights.SharedKernel;

namespace GameKnights.Selection.Domain.Settings;

/// <summary>
/// The club's default selection mode (#117), Selection's own: the mode a new night's settings snapshot takes. One row;
/// a club that has set none has Democracy.
/// </summary>
public sealed class ClubSelectionDefaults
{
    public const string Unset = "Democracy";

    private ClubSelectionDefaults() { }

    public int Id { get; private set; } = 1;

    public string Mode { get; private set; } = Unset;

    public static ClubSelectionDefaults Start(string mode) => new() { Mode = mode };

    public void Set(string mode) => Mode = mode;
}
