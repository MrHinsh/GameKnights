using GameKnights.Seating.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Options;

namespace GameKnights.Seating.PlacementRules.NewcomersOffHeavyGames;

/// <summary>The BGG weight at or above which a newcomer is kept off a game they did not ask for (default 3.0).</summary>
public sealed record NewcomersOffHeavyGamesSettings(decimal WeightLimit = 3.0m)
{
    public NewcomersOffHeavyGamesSettings() : this(3.0m) { }
}

/// <summary>
/// Newcomers off heavy games (hard; FR-046): a newcomer is not seated at a game at or above the weight
/// limit unless they ranked it themselves, or are on any game and said heavy (#113, FR-027).
/// </summary>
public sealed class NewcomersOffHeavyGames : IPlacementRule
{
    public string Name => "NewcomersOffHeavyGames";

    public OptionDescription Description { get; } = new(
        "Newcomers off heavy games",
        "A newcomer is not seated at a game whose BoardGameGeek weight is at the limit or above (3.0 by default), unless they ranked it or asked for heavy.",
        []);

    public Type SettingsType => typeof(NewcomersOffHeavyGamesSettings);

    public PolicyFeature Feature => PolicyFeature.Newcomers;

    public PlacementRuleKind Kind => PlacementRuleKind.Hard;

    public PlacementRuleNeeds Needs => PlacementRuleNeeds.Weights | PlacementRuleNeeds.Newcomers;

    public string Help =>
        "Keeps people who are new to the club away from heavy games they did not choose. Set the weight limit: BoardGameGeek rates games from 1 (light) to 5 (heavy).";

    /// <summary>BoardGameGeek rates games from 1 to 5, so a limit outside that is a slip.</summary>
    public string? WhySettingsRefused(object settings) =>
        settings is NewcomersOffHeavyGamesSettings { WeightLimit: >= 1 and <= 5 } ? null : "The weight limit is from 1 (light) to 5 (heavy).";

    public PlacementCheck Check(PersonId person, PlacementTable table, PlacementSnapshot snapshot)
    {
        var limit = snapshot.SettingsFor<NewcomersOffHeavyGamesSettings>(Name).WeightLimit;
        if (person == table.Host || !snapshot.IsNew(person) || table.Weight < limit || snapshot.Ranked(person, table.GameId) || snapshot.AskedForHeavy(person))
        {
            return PlacementCheck.Allowed;
        }

        var reason = $"New to the club, and this game's weight is {table.Weight:0.0} (limit {limit:0.0}) (Newcomers off heavy games).";
        return PlacementCheck.Block(reason, reason);
    }
}
