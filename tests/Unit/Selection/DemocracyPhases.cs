using GameKnights.GameNights.Application;
using GameKnights.Membership.Contracts;
using GameKnights.Selection.Application;
using GameKnights.Selection.Contracts;
using GameKnights.Selection.Modes.Democracy;
using GameKnights.SharedKernel.Options;
using GameKnights.Tests.Fakes;

namespace GameKnights.Tests.Unit.Selection;

/// <summary>A night's phase list for tests: the club's modes (Democracy unless others are given), read through the night's settings.</summary>
internal static class DemocracyPhases
{
    /// <summary>A club on Democracy, unless the test already gave the fake its settings.</summary>
    public static NightPhaseList List(ISelectionRepository repo, FakeMembership membership, TimeProvider clock, params ISelectionMode[] modes)
    {
        membership.Settings ??= Club();
        return new(new NightSettingsSnapshot(repo, membership, new GameNightQueries(new InMemoryGameNights(), membership, clock), clock), new OptionRegistry<ISelectionMode>(modes.Length == 0 ? [new Democracy()] : modes));
    }

    public static ClubSettingsDto Club() =>
        new("Club", "The Hall", new TimeOnly(23, 0), "Europe/London", 4, 6, 15, new BordaWeights(3, 2, 1, 0.5m), 3, 3, true);
}
