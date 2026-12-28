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
internal sealed class DemocracyMessages : ISelectionQueries
{
    public static PhaseMessageOwners Owners { get; } = new(
        new NightPhaseList(new NightSettingsSnapshot(null!, null!, null!, TimeProvider.System), new OptionRegistry<ISelectionMode>([new Democracy()])),
        new OptionRegistry<IHostSelectionPolicy>([new Volunteer()]),
        new OptionRegistry<IGameOfferingPolicy>([new HostPicks()]),
        new OptionRegistry<IParticipantChoicePolicy>([new RankedChoice()]));

    public Task<IReadOnlyList<(string Phase, PhaseMessage Message)>> GetPhaseMessagesAsync(GameNightId? night, CancellationToken ct) =>
        Task.FromResult(Owners.For(new SelectionClubSettings()));

    public Task<IReadOnlyDictionary<GameNightId, IReadOnlyList<PhaseDto>>> GetPhasesAsync(IReadOnlyCollection<GameNightId> nights, CancellationToken ct) => EachNight.Of(nights, n => GetPhasesAsync(n, ct));
    public Task<IReadOnlyDictionary<GameNightId, IReadOnlyList<OfferedGameDto>>> GetOfferedGamesAsync(IReadOnlyCollection<GameNightId> nights, CancellationToken ct) => EachNight.Of(nights, n => GetOfferedGamesAsync(n, ct));
    public Task<IReadOnlyDictionary<GameNightId, IReadOnlyList<BallotDto>>> GetBallotsAsync(IReadOnlyCollection<GameNightId> nights, CancellationToken ct) => EachNight.Of(nights, n => GetBallotsAsync(n, ct));
    public Task<IReadOnlyList<PhaseDto>> GetPhasesAsync(GameNightId night, CancellationToken ct) => Task.FromResult<IReadOnlyList<PhaseDto>>([]);

    public Task<IReadOnlyList<OfferedGameDto>> GetOfferedGamesAsync(GameNightId night, CancellationToken ct) => Task.FromResult<IReadOnlyList<OfferedGameDto>>([]);

    public Task<BallotDto?> GetBallotAsync(GameNightId night, PersonId person, CancellationToken ct) => Task.FromResult<BallotDto?>(null);

    public Task<IReadOnlyList<BallotDto>> GetBallotsAsync(GameNightId night, CancellationToken ct) => Task.FromResult<IReadOnlyList<BallotDto>>([]);

    public Task<SelectionClubSettings> GetNightSettingsAsync(GameNightId night, CancellationToken ct) => Task.FromResult(new SelectionClubSettings());
    public Task<RememberedMarksDto> GetRememberedMarksAsync(GameNightId night, PersonId person, CancellationToken ct) => Task.FromResult(new RememberedMarksDto([], []));
}
