namespace GameKnights.Api.Client.Screens;

/// <summary>
/// How any game reads, once for the screens and for the files and views the API words itself (#113, FR-021, FR-027). How heavy is
/// "Light", "Medium" or "Heavy", or null for someone who didn't say.
/// </summary>
public static class AnyGameWords
{
    /// <summary>What someone who will play any game shows in place of picks (the club's sheet's own words).</summary>
    public const string NoPreference = "Any Game (No Preference)";

    /// <summary>In place of picks: "Any Game (Light)", or <see cref="NoPreference"/>.</summary>
    public static string InPlaceOfPicks(string? preferredComplexity) => preferredComplexity is null ? NoPreference : $"Any Game ({preferredComplexity})";

    /// <summary>Their badge at a table: "any light game", or "any game".</summary>
    public static string Badge(string? preferredComplexity) => preferredComplexity is null ? "any game" : $"any {preferredComplexity.ToLowerInvariant()} game";

    /// <summary>The badge as a line of its own, in Not seated: "Any light game", or "Any game".</summary>
    public static string NotSeated(string? preferredComplexity) => "A" + Badge(preferredComplexity)[1..];

    /// <summary>On the printed night: "Any Game (Light)", or "Any game" for someone who didn't say.</summary>
    public static string Printed(string? preferredComplexity) => preferredComplexity is null ? NotSeated(null) : InPlaceOfPicks(preferredComplexity);
}