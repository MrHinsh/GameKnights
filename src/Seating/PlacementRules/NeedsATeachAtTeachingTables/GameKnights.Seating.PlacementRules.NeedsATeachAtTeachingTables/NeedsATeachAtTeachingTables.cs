using GameKnights.Seating.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Options;

namespace GameKnights.Seating.PlacementRules.NeedsATeachAtTeachingTables;

/// <summary>No settings or data of its own: it reads the voters' teach answers.</summary>
public sealed record NeedsATeachAtTeachingTablesSettings;

/// <summary>
/// Players who need a teach at teaching tables (soft; FR-046a): prefers a person who said "Needs a teach"
/// for a game at a table of that game whose host is willing to teach.
/// </summary>
public sealed class NeedsATeachAtTeachingTables : IPlacementRule
{
    public string Name => "NeedsATeachAtTeachingTables";

    public OptionDescription Description { get; } = new(
        "Players who need a teach at teaching tables",
        "Prefers seating someone who said Needs a teach for a game at a table of that game whose host is willing to teach.",
        []);

    public Type SettingsType => typeof(NeedsATeachAtTeachingTablesSettings);

    public PolicyFeature Feature => PolicyFeature.Teaching;

    public PlacementRuleKind Kind => PlacementRuleKind.Soft;

    public PlacementRuleNeeds Needs => PlacementRuleNeeds.None;

    public string Help =>
        "When there is a choice, people who said Needs a teach for a game are seated where its host said Willing to teach. A preference only.";

    public PlacementCheck Check(PersonId person, PlacementTable table, PlacementSnapshot snapshot) =>
        person != table.Host && table.WillingToTeach && snapshot.NeedsTeach(person, table.GameId) == true
            ? PlacementCheck.Prefer("Needs a teach, at a table whose host will teach (Players who need a teach at teaching tables).")
            : PlacementCheck.Allowed;
}
