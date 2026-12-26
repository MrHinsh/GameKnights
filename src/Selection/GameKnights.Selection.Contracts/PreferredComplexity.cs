using GameKnights.SharedKernel;

namespace GameKnights.Selection.Contracts;

/// <summary>
/// How heavy a game someone on any game would like (#113, FR-027), by BoardGameGeek weight: a wish, not a limit. None stated is
/// no preference.
/// </summary>
public enum PreferredComplexity
{
    /// <summary>A weight under 2.</summary>
    Light,

    /// <summary>A weight from 2 to under 3.</summary>
    Medium,

    /// <summary>A weight of 3 or more.</summary>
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
    public static PreferredComplexity? Of(decimal weight) => weight switch
    {
        <= 0 => null,
        < 2 => PreferredComplexity.Light,
        < 3 => PreferredComplexity.Medium,
        _ => PreferredComplexity.Heavy,
    };
}