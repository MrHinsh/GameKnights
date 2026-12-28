using GameKnights.Seating.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Options;

namespace GameKnights.Seating.PlacementRules.KeepApart;

/// <summary>Keep-apart pairs has no settings: its data is the list of pairs.</summary>
public sealed record KeepApartSettings;

/// <summary>The rule's own data: the pairs the organisers keep apart. Only organisers read it.</summary>
public sealed class KeepApartData
{
    public List<KeepApartPair> Pairs { get; set; } = [];
}

public sealed record KeepApartPair(Guid Id, Guid PersonA, Guid PersonB);

/// <summary>
/// Keep-apart pairs (hard; FR-046): two people the organisers have paired are never seated at the same
/// table by a strategy. The reason names the other person for organisers; anyone else sees a neutral one.
/// </summary>
public sealed class KeepApart : IPlacementRule
{
    public string Name => "KeepApart";

    public OptionDescription Description { get; } = new(
        "Keep-apart pairs",
        "Two people the organisers have paired are never seated at the same table.",
        []);

    public Type SettingsType => typeof(KeepApartSettings);

    public PolicyFeature Feature => PolicyFeature.KeepApart;

    public PlacementRuleKind Kind => PlacementRuleKind.Hard;

    public PlacementRuleNeeds Needs => PlacementRuleNeeds.None;

    public string Help =>
        "Add a pair of people who should not sit at the same table. Table building never seats them together; you can still do it by hand, and the seat shows a warning. Only organisers see the pairs.";

    public PlacementCheck Check(PersonId person, PlacementTable table, PlacementSnapshot snapshot)
    {
        var at = table.Seated.Append(table.Host).Where(p => p != person).Select(p => p.Value).ToHashSet();
        var clash = snapshot.DataFor<KeepApartData>(Name).Pairs
            .FirstOrDefault(p => (p.PersonA == person.Value && at.Contains(p.PersonB)) || (p.PersonB == person.Value && at.Contains(p.PersonA)));
        return clash is null
            ? PlacementCheck.Allowed
            : PlacementCheck.Block("Kept apart from someone at this table (Keep-apart pairs).", "A placement rule the organisers set keeps this seat free.");
    }
}
