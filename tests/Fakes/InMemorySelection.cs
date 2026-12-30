using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;

namespace GameKnights.Tests.Fakes;

/// <summary>Selection's queries over what a test gives them, the same for every night; nothing is offered or chosen until it does.</summary>
public class InMemorySelection : ISelectionQueries
{
    public IReadOnlyList<OfferedGameDto> Offered { get; set; } = [];
    public IReadOnlyList<BallotDto> Ballots { get; set; } = [];
    public SelectionClubSettings NightSettings { get; set; } = new();

    public Task<IReadOnlyList<PhaseDto>> GetPhasesAsync(GameNightId night, CancellationToken ct) => Task.FromResult<IReadOnlyList<PhaseDto>>([]);
    public Task<IReadOnlyDictionary<GameNightId, IReadOnlyList<PhaseDto>>> GetPhasesAsync(IReadOnlyCollection<GameNightId> nights, CancellationToken ct) => EachNight.Of(nights, n => GetPhasesAsync(n, ct));

    public Task<IReadOnlyList<OfferedGameDto>> GetOfferedGamesAsync(GameNightId night, CancellationToken ct) => Task.FromResult(Offered);
    public Task<IReadOnlyDictionary<GameNightId, IReadOnlyList<OfferedGameDto>>> GetOfferedGamesAsync(IReadOnlyCollection<GameNightId> nights, CancellationToken ct) => EachNight.Of(nights, n => GetOfferedGamesAsync(n, ct));

    public virtual Task<IReadOnlyList<RankedCount>> GetRankedCountsAsync(GameNightId night, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<RankedCount>>(Offered.Select(o => new RankedCount(o.GameId.Value, Ballots.Count(b => b.Ranks.Contains(o.GameId)))).ToList());

    public Task<IReadOnlyList<PersonId>> GetHostsAsync(GameNightId night, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<PersonId>>(Offered.SelectMany(o => o.Hosts).Select(h => h.Host).Distinct().ToList());
    public Task<IReadOnlyDictionary<GameNightId, IReadOnlyList<PersonId>>> GetHostsAsync(IReadOnlyCollection<GameNightId> nights, CancellationToken ct) => EachNight.Of(nights, n => GetHostsAsync(n, ct));

    public Task<IReadOnlyList<PersonId>> GetPeopleWhoHaveChosenAsync(GameNightId night, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<PersonId>>(Ballots.Where(b => b.HasChosen).Select(b => b.PersonId).ToList());

    public Task<BallotDto?> GetBallotAsync(GameNightId night, PersonId person, CancellationToken ct) => Task.FromResult(Ballots.FirstOrDefault(b => b.PersonId == person));
    public virtual Task<IReadOnlyList<BallotDto>> GetBallotsAsync(GameNightId night, CancellationToken ct) => Task.FromResult(Ballots);
    public Task<IReadOnlyDictionary<GameNightId, IReadOnlyList<BallotDto>>> GetBallotsAsync(IReadOnlyCollection<GameNightId> nights, CancellationToken ct) => EachNight.Of(nights, n => GetBallotsAsync(n, ct));

    public Task<SelectionClubSettings> GetNightSettingsAsync(GameNightId night, CancellationToken ct) => Task.FromResult(NightSettings);
    public Task<IReadOnlySet<GameNightId>> GetNightsWithCompleteOwnPointsPerRankAsync(IReadOnlyCollection<GameNightId> nights, CancellationToken ct) => Task.FromResult<IReadOnlySet<GameNightId>>(new HashSet<GameNightId>());
    public Task<RememberedMarksDto> GetRememberedMarksAsync(GameNightId night, PersonId person, CancellationToken ct) => Task.FromResult(new RememberedMarksDto([], []));

    public virtual Task<IReadOnlyList<(string Phase, PhaseMessage Message)>> GetPhaseMessagesAsync(GameNightId? night, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<(string Phase, PhaseMessage Message)>>([]);
}
