using GameKnights.Library.Contracts;
using GameKnights.SharedKernel;

namespace GameKnights.Selection.Contracts;

/// <summary>
/// How heavy a game someone on any game would like (#113, FR-027), by weight band (<see cref="WeightBands"/>): a wish, not a limit. None stated is
/// no preference.
/// </summary>
public enum PreferredComplexity
{
    /// <summary>The light band.</summary>
    Light,

    /// <summary>The medium band.</summary>
    Medium,

    /// <summary>The heavy band, and the very heavy one.</summary>
    Heavy,
}

/// <summary>Reading how heavy from text, and which games it fits.</summary>
public static class PreferredComplexities
{
    /// <summary>What was sent, null when nothing was; a refusal (<c>complexity-unknown</c>) for any other text.</summary>
    public static (PreferredComplexity? Value, Refusal? Refused) Read(string? sent) =>
        sent is null ? (null, null)
        : Named(sent) is { } known ? (known, null)
        : (null, Refuse.Invalid("complexity-unknown", "Say Light, Medium or Heavy, or leave it out for no preference."));

    /// <summary>The value with this name; null for none, or for any other text.</summary>
    public static PreferredComplexity? Named(string? name) =>
        Enum.GetValues<PreferredComplexity>().Where(c => string.Equals(c.ToString(), name, StringComparison.OrdinalIgnoreCase)).Select(c => (PreferredComplexity?)c).FirstOrDefault();

    /// <summary>Which of the three a game of this weight is; null for one with no weight (0).</summary>
    public static PreferredComplexity? Of(decimal weight) => WeightBands.Of(weight) switch
    {
        WeightBands.NotRated => null,
        WeightBands.Light => PreferredComplexity.Light,
        WeightBands.Medium => PreferredComplexity.Medium,
        _ => PreferredComplexity.Heavy,
    };
}