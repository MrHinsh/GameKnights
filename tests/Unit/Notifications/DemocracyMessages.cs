using GameKnights.Tests.Fakes;
using GameKnights.Selection.Application;
using GameKnights.Selection.Contracts;
using GameKnights.Selection.GameOffering.HostPicks;
using GameKnights.Selection.HostSelection.Volunteer;
using GameKnights.Selection.Modes.Democracy;
using GameKnights.Selection.ParticipantChoice.RankedChoice;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Options;

namespace GameKnights.Tests.Unit.Notifications;

/// <summary>Selection as Notifications reads it for a Democracy club: the phase messages the real strategies declare.</summary>
internal sealed class DemocracyMessages : InMemorySelection
{
    public static PhaseMessageOwners Owners { get; } = new(
        new NightPhaseList(new NightSettingsSnapshot(null!, null!, null!, TimeProvider.System), new OptionRegistry<ISelectionMode>([new Democracy()])),
        new OptionRegistry<IHostSelectionPolicy>([new Volunteer()]),
        new OptionRegistry<IGameOfferingPolicy>([new HostPicks()]),
        new OptionRegistry<IParticipantChoicePolicy>([new RankedChoice()]));

    public override Task<IReadOnlyList<(string Phase, PhaseMessage Message)>> GetPhaseMessagesAsync(GameNightId? night, CancellationToken ct) =>
        Task.FromResult(Owners.For(new SelectionClubSettings()));
}
