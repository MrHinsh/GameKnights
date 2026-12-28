using GameKnights.GameNights.Application;
using GameKnights.GameNights.Domain;
using GameKnights.Membership.Contracts;
using GameKnights.Seating.Application;
using GameKnights.Seating.Contracts;
using GameKnights.Seating.Domain;
using GameKnights.Seating.TableBuilding.Borda;
using GameKnights.Seating.TableBuilding.ByHand;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;
using GameKnights.SharedKernel.Options;
using GameKnights.Tests.Fakes;
using Microsoft.Extensions.Time.Testing;

namespace GameKnights.Tests.Unit.Seating;

/// <summary>
/// #55 WP1 (FR-001, FR-003; Story 1 scenarios 3 and 5): Build tables opens with the night's own strategy when the
/// club offers it, else By hand. The club's default strategy is never read for a night.
/// </summary>
public class NightStrategyTests
{
    private readonly InMemoryGameNights _nights = new();
    private readonly CountingMembership _membership = new();
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero));
    private readonly PersonId _organiser = PersonId.New();

    public NightStrategyTests()
    {
        _membership.Inner.Roles[_organiser] = RoleDto.Organiser;
        // The club's default is Borda: a night must not take it.
        _membership.Inner.Settings = new ClubSettingsDto(
            "Club", "The Hall", new TimeOnly(23, 0), "Europe/London", 4, 0, 15,
            new BordaWeights(3, 2, 1, 0.5m), 3, 3, true, TableBuilding: "Borda");
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<string> StrategyOfAsync(string? stored)
    {
        var night = GameNight.Schedule(new DateOnly(2026, 12, 7), new TimeOnly(19, 0), new TimeOnly(23, 0), "Hall", 0, null, tableBuilding: stored);
        _nights.Add(night);
        var seating = new ArrangeSeating(new Plans(), _membership, new GameNightQueries(_nights, _membership, _clock), new NoSelection(),
            new SeatingOptions(new OptionRegistry<ITableBuildingStrategy>([new ByHand(), new Borda()])), _clock);
        _membership.ClubSettingsReads = 0;
        var voters = (await seating.GetVotersAsync(night.Id, _organiser, Ct)).Value!;
        Assert.Equal(0, _membership.ClubSettingsReads);
        Assert.Equal(stored, night.TableBuilding);
        return voters.DefaultStrategy;
    }

    [Fact]
    public async Task The_nights_stored_strategy_is_used_when_offered() =>
        Assert.Equal("Borda", await StrategyOfAsync("borda"));

    [Fact]
    public async Task A_stored_strategy_the_club_does_not_offer_gives_by_hand_and_stays_stored() =>
        Assert.Equal("ByHand", await StrategyOfAsync("Retired"));

    [Fact]
    public async Task A_night_with_no_strategy_gives_by_hand_not_the_clubs_default() =>
        Assert.Equal("ByHand", await StrategyOfAsync(null));

    private sealed class CountingMembership : IMembershipQueries
    {
        public FakeMembership Inner { get; } = new();
        public int ClubSettingsReads { get; set; }

        public Task<ClubSettingsDto> GetClubSettingsAsync(CancellationToken ct)
        {
            ClubSettingsReads++;
            return Inner.GetClubSettingsAsync(ct);
        }

        public Task<RoleDto?> GetRoleAsync(PersonId person, CancellationToken ct) => Inner.GetRoleAsync(person, ct);
        public Task<IReadOnlyList<PersonId>> GetOrganisersAsync(CancellationToken ct) => Inner.GetOrganisersAsync(ct);
        public Task<bool> IsSystemAdminAsync(PersonId person, CancellationToken ct) => Inner.IsSystemAdminAsync(person, ct);
        public Task<IReadOnlyDictionary<PersonId, (RoleDto Role, bool IsSystemAdmin)>> GetRolesAsync(IReadOnlyCollection<PersonId> people, CancellationToken ct) => Inner.GetRolesAsync(people, ct);
        public Task<IReadOnlyList<AuditEntryDto>> GetAuditTrailAsync(int take, CancellationToken ct) => Inner.GetAuditTrailAsync(take, ct);
        public Task<AuditPageDto> FindAuditAsync(AuditFilter filter, CancellationToken ct) => Inner.FindAuditAsync(filter, ct);
        public Task<IReadOnlyCollection<string>> FindAuditIdsAsync(AuditFilter filter, CancellationToken ct) => Inner.FindAuditIdsAsync(filter, ct);
        public Task<IReadOnlyDictionary<PersonId, bool>> GetNewcomerMarksAsync(CancellationToken ct) => Inner.GetNewcomerMarksAsync(ct);
    }

    private sealed class Plans : ISeatingRepository
    {
        private readonly List<SeatingPlan> _all = [];
        public IOutbox Outbox { get; } = new ListOutbox();
        public Task<SeatingPlan?> GetAsync(GameNightId night, CancellationToken ct) => Task.FromResult(_all.FirstOrDefault(p => p.GameNightId == night));
        public Task<IReadOnlyList<SeatingPlan>> GetAllAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<SeatingPlan>>(_all.ToList());
        public Task<IReadOnlyDictionary<GameNightId, IReadOnlyList<Table>>> GetPublishedAsync(IReadOnlyCollection<GameNightId> nights, CancellationToken ct) =>
            Task.FromResult<IReadOnlyDictionary<GameNightId, IReadOnlyList<Table>>>(
                _all.Where(p => nights.Contains(p.GameNightId) && p.Published is not null).ToDictionary(p => p.GameNightId, p => p.Published!));
        public Task<IReadOnlySet<GameNightId>> GetNightsWithPublishedTablesAsync(IReadOnlyCollection<GameNightId> nights, CancellationToken ct) =>
            Task.FromResult<IReadOnlySet<GameNightId>>(_all.Where(p => nights.Contains(p.GameNightId) && p.Published is not null).Select(p => p.GameNightId).ToHashSet());
        public void Add(SeatingPlan plan) => _all.Add(plan);
        public async Task<SeatingPlan> GetOrStartAsync(GameNightId night, CancellationToken ct)
        {
            if (await GetAsync(night, ct) is { } found)
            {
                return found;
            }

            var plan = SeatingPlan.Start(night);
            _all.Add(plan);
            return plan;
        }
        public Task<IReadOnlyList<TablesBuild>> GetBuildsAsync(GameNightId night, CancellationToken ct) => Task.FromResult<IReadOnlyList<TablesBuild>>([]);
        public void AddBuild(TablesBuild build) { }
        public Task SaveAsync(CancellationToken ct) => Task.CompletedTask;
    }

    private sealed class NoSelection : ISelectionQueries
    {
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
}
