using GameKnights.Seating.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Options;

namespace GameKnights.Seating.PlacementRules.NewcomersAtTeachingTables;

/// <summary>No settings of its own.</summary>
public sealed record NewcomersAtTeachingTablesSettings;

/// <summary>
/// Newcomers at teaching tables (soft; FR-046): prefers a newcomer at a table whose host is willing to
/// teach. It leaves alone a newcomer who answered for the game ("Knows the game" needs no teach, and
/// "Needs a teach" is Players who need a teach's to prefer), so the two rules count once on one seat.
/// </summary>
public sealed class NewcomersAtTeachingTables : IPlacementRule
{
    public string Name => "NewcomersAtTeachingTables";

    public OptionDescription Description { get; } = new(
        "Newcomers at teaching tables",
        "Prefers seating a newcomer at a table whose host is willing to teach.",
        []);

    public Type SettingsType => typeof(NewcomersAtTeachingTablesSettings);

    public PolicyFeature Feature => PolicyFeature.Newcomers;

    public PlacementRuleKind Kind => PlacementRuleKind.Soft;

    public PlacementRuleNeeds Needs => PlacementRuleNeeds.Newcomers;

    public string Help =>
        "When there is a choice, people new to the club are seated where the host said Willing to teach. A preference only: nobody is kept off a table by it.";

    public PlacementCheck Check(PersonId person, PlacementTable table, PlacementSnapshot snapshot) =>
        person != table.Host && table.WillingToTeach && snapshot.IsNew(person) && snapshot.NeedsTeach(person, table.GameId) is null
            ? PlacementCheck.Prefer("New to the club, at a teaching table (Newcomers at teaching tables).")
            : PlacementCheck.Allowed;
}
