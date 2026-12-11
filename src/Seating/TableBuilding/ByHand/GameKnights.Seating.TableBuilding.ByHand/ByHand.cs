using GameKnights.Seating.Contracts;
using GameKnights.SharedKernel.Options;

namespace GameKnights.Seating.TableBuilding.ByHand;

/// <summary>By hand's settings. It has none: the organiser picks the games and seats everyone.</summary>
public sealed record ByHandSettings;

/// <summary>
/// The organiser ticks the games that run and seats people by hand. By hand proposes nothing of its
/// own: it keeps the draft as it is. It is the default strategy (FR-019).
/// </summary>
public sealed class ByHand : ITableBuildingStrategy
{
    public string Name => "ByHand";

    public OptionDescription Description { get; } = new(
        "By hand",
        "The organiser ticks the games that run and puts each person at a table; points and voters show to help.",
        []);

    public Type SettingsType => typeof(ByHandSettings);

    public string PlainName => "By hand";

    public string Plainly => "You seat everyone yourself; nothing is placed for you.";

    public TableProposal Propose(TableBuildingInput input) => new(input.Draft);
}
