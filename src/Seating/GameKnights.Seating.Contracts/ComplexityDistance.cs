using GameKnights.Library.Contracts;
using GameKnights.Selection.Contracts;

namespace GameKnights.Seating.Contracts;

/// <summary>
/// How far a game is from how heavy someone on any game would like (#113, FR-027): the least is the nearest. A game of the weight
/// asked for is no distance; then by weight from the edge of what they asked for, the lighter of two equally far; a game with no
/// weight is last. For someone with no preference every game is equally near.
/// </summary>
public static class ComplexityDistance
{
    public static (bool Other, bool NoWeight, decimal Apart, decimal Weight) Between(PreferredComplexity? wanted, decimal weight)
    {
        if (wanted is not { } asked || PreferredComplexities.Of(weight) == asked)
        {
            return default;
        }

        if (weight <= 0)
        {
            return (true, true, 0, 0);
        }

        // As screens show it, to one decimal: two games that look equally far are.
        var shown = Math.Round(weight, 1, MidpointRounding.AwayFromZero);
        var edge = asked switch
        {
            PreferredComplexity.Light => WeightBands.MediumFrom,
            PreferredComplexity.Medium => weight < WeightBands.MediumFrom ? WeightBands.MediumFrom : WeightBands.HeavyFrom,
            _ => WeightBands.HeavyFrom,
        };
        return (true, false, Math.Abs(shown - edge), shown);
    }
}