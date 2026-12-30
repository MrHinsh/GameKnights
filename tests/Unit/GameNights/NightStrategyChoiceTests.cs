using GameKnights.GameNights.Application;
using GameKnights.GameNights.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.SharedKernel;
using GameKnights.Tests.Fakes;
using Microsoft.Extensions.Time.Testing;

namespace GameKnights.Tests.Unit.GameNights;

/// <summary>
/// T070, T100 (board 13): a one-off night keeps the selection mode and the table building strategy the
/// organiser chose, from those the club offers; left empty, it takes the club's.
/// </summary>
[Trait("Category", "Unit")]
public class NightStrategyChoiceTests
{
    private readonly InMemoryGameNights _nights = new();
    private readonly FakeMembership _membership = new();
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero));
    private readonly PersonId _organiser = PersonId.New();
    private readonly ScheduleNights _schedule;

    public NightStrategyChoiceTests()
    {
        _membership.Roles[_organiser] = RoleDto.Organiser;
        _membership.Settings = new ClubSettingsDto(
            "Club", "The Hall", new TimeOnly(23, 0), "Europe/London", 4, null, 15,
            new BordaWeights(3, 2, 1, 0.5m), 3, 3, true, SelectionMode: "Democracy", TableBuilding: "ByHand");
        _schedule = new ScheduleNights(_nights, _membership, new OpenNextNights(_nights, _membership, _clock), _clock, new Offered());
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static OneOffNightRequest Night(string? mode = null, string? tables = null) =>
        new(new DateOnly(2026, 12, 22), new TimeOnly(18, 0), null, "Festive games night", null, null, mode, tables);

    [Fact]
    public async Task A_one_off_night_keeps_the_mode_and_table_building_chosen()
    {
        var created = await _schedule.CreateOneOffAsync(Night("democracy", "borda"), _organiser, Ct);

        Assert.True(created.IsSuccess);
        var night = Assert.Single(_nights.All);
        Assert.Equal("Democracy", night.SelectionMode);
        Assert.Equal("Borda", night.TableBuilding);
        Assert.Equal("Borda", created.Value!.TableBuilding);
        Assert.Equal("Democracy", created.Value.SelectionMode);
    }

    [Fact]
    /// <summary>#117 (FR-006, Q-1): GameNights reads no club default; Selection and Seating fix the night's own when it opens.</summary>
    public async Task Left_empty_the_night_stores_no_mode_or_table_building_of_its_own()
    {
        var created = await _schedule.CreateOneOffAsync(Night(), _organiser, Ct);

        Assert.Null(created.Value!.SelectionMode);
        Assert.Null(created.Value.TableBuilding);
    }

    [Theory]
    [InlineData("Sortition", null, "mode-unavailable")]
    [InlineData(null, "Coin toss", "strategy-unavailable")]
    public async Task A_mode_or_strategy_the_club_does_not_offer_is_refused(string? mode, string? tables, string code)
    {
        var created = await _schedule.CreateOneOffAsync(Night(mode, tables), _organiser, Ct);

        Assert.False(created.IsSuccess);
        Assert.Equal(code, created.Refusal!.Code);
        Assert.Empty(_nights.All);
    }

    private sealed class Offered : IOfferedNightStrategies
    {
        private static readonly string[] Modes = ["Democracy"];
        private static readonly string[] Strategies = ["ByHand", "Borda", "Stv"];

        public string? SelectionMode(string name) => Modes.FirstOrDefault(m => string.Equals(m, name, StringComparison.OrdinalIgnoreCase));

        public Task<IReadOnlyList<string>?> PhasesOfAsync(string? selectionMode, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<string>?>(string.IsNullOrEmpty(selectionMode) || SelectionMode(selectionMode) is not null ? ["HostCall", "Voting"] : null);

        public string? TableBuilding(string name) => Strategies.FirstOrDefault(s => string.Equals(s, name, StringComparison.OrdinalIgnoreCase));
    }
}
