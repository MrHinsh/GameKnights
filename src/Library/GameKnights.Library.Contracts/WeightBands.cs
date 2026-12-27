namespace GameKnights.Library.Contracts;

/// <summary>
/// The bands of BoardGameGeek weight: their names, where each starts, and which one a weight is in. Defined once, here, for every
/// filter, preference and distance that goes by how heavy a game is.
/// </summary>
public static class WeightBands
{
    public const string Light = "Light";
    public const string Medium = "Medium";
    public const string Heavy = "Heavy";
    public const string VeryHeavy = "Very heavy";

    /// <summary>A game with no weight: in no band, so a filter that offers it lists it beside them.</summary>
    public const string NotRated = "Not rated";

    public const decimal MediumFrom = 2;
    public const decimal HeavyFrom = 3;
    public const decimal VeryHeavyFrom = 4;

    /// <summary>The four bands, lightest first.</summary>
    public static IReadOnlyList<string> All { get; } = [Light, Medium, Heavy, VeryHeavy];

    /// <summary>The band a weight is in, or <see cref="NotRated"/> for no weight (0).</summary>
    public static string Of(decimal weight) => weight switch
    {
        <= 0 => NotRated,
        < MediumFrom => Light,
        < HeavyFrom => Medium,
        < VeryHeavyFrom => Heavy,
        _ => VeryHeavy,
    };
}
