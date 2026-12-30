using GameKnights.GameNights.Application;
using GameKnights.GameNights.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.SharedKernel;
using GameKnights.Tests.Fakes;
using Microsoft.Extensions.Time.Testing;

namespace GameKnights.Tests.Unit.GameNights;

/// <summary>
/// FR-008, FR-039: a series sets its own selection mode, table building strategy, table limit and phase schedule with
/// its "closes soon" reminders, from what the club offers; its nights open with them, and empty takes the club's.
/// </summary>
[Trait("Category", "Unit")]
public class SeriesSettingsTests
{
    private readonly InMemoryGameNights _nights = new();
    private readonly FakeMembership _membership = new();
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero));
    private readonly PersonId _organiser = PersonId.New();
    private readonly Offered _offered = new();
    private readonly ScheduleNights _schedule;

    public SeriesSettingsTests()
    {
        _membership.Roles[_organiser] = RoleDto.Organiser;
        _membership.Settings = new ClubSettingsDto(
            "Club", "The Hall", new TimeOnly(23, 0), "Europe/London", 4, null, 15,
            new BordaWeights(3, 2, 1, 0.5m), 3, 3, true, SelectionMode: "Democracy", TableBuilding: "ByHand");
        _schedule = new ScheduleNights(_nights, _membership, new OpenNextNights(_nights, _membership, _clock), _clock, _offered);
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static readonly IReadOnlyList<PhaseRuleDto> Schedule =
        [new("Voting", null, new WeekTimeDto(DayOfWeek.Sunday, new TimeOnly(23, 59)), [720, 300, 60])];

    private static SeriesRequest Series(string? mode = null, string? strategy = null, int? tables = null, IReadOnlyList<PhaseRuleDto>? schedule = null) =>
        new("Mondays", DayOfWeek.Monday, 1, new TimeOnly(18, 30), new TimeOnly(22, 30), null, null, new DateOnly(2026, 12, 7), null,
            schedule, null, mode, strategy, tables);

    [Fact]
    public async Task A_series_keeps_its_mode_strategy_table_limit_and_reminders_and_its_nights_open_with_them()
    {
        var created = await _schedule.CreateSeriesAsync(Series("democracy", "stv", 6, Schedule), _organiser, Ct);

        Assert.True(created.IsSuccess, created.Refusal?.Message);
        Assert.Equal("Democracy", created.Value!.SelectionMode);
        Assert.Equal("Stv", created.Value.TableBuilding);
        Assert.Equal(6, created.Value.Tables);
        Assert.Equal([720, 300, 60], Assert.Single(created.Value.PhaseSchedule!).RemindMinutesBefore!);

        var night = Assert.Single(_nights.All);
        Assert.Equal("Stv", night.TableBuilding);
        Assert.Equal("Democracy", night.SelectionMode);
        Assert.Equal(6, night.Tables);
    }

    [Fact]
    public async Task Editing_a_series_changes_them_and_empty_goes_back_to_the_clubs()
    {
        var created = await _schedule.CreateSeriesAsync(Series("democracy", "stv", 6), _organiser, Ct);

        var edited = await _schedule.EditSeriesAsync(created.Value!.Id, Series(), _organiser, Ct);

        Assert.True(edited.IsSuccess);
        Assert.Null(edited.Value!.SelectionMode);
        Assert.Null(edited.Value.TableBuilding);
        Assert.Null(edited.Value.Tables);
    }

    [Theory]
    [InlineData("Sortition", null, null, "mode-unavailable")]
    [InlineData(null, "Coin toss", null, "strategy-unavailable")]
    [InlineData(null, null, -1, "series-invalid")]
    public async Task A_mode_or_strategy_the_club_does_not_offer_or_a_negative_table_limit_is_refused(string? mode, string? strategy, int? tables, string code)
    {
        var created = await _schedule.CreateSeriesAsync(Series(mode, strategy, tables), _organiser, Ct);

        Assert.False(created.IsSuccess);
        Assert.Equal(code, created.Refusal!.Code);
        Assert.Empty(_nights.All);
    }

    [Fact]
    public async Task More_than_three_reminders_are_refused()
    {
        IReadOnlyList<PhaseRuleDto> four = [new("Voting", null, new WeekTimeDto(DayOfWeek.Sunday, new TimeOnly(23, 59)), [720, 300, 60, 30])];

        var created = await _schedule.CreateSeriesAsync(Series(schedule: four), _organiser, Ct);

        Assert.Equal("series-invalid", created.Refusal!.Code);
    }

    /// <summary>#115: GameNights keeps no list of phases; a schedule may name only the phases of the mode the series runs.</summary>
    [Fact]
    public async Task A_schedule_naming_a_phase_the_mode_does_not_have_is_refused_when_made_and_when_edited()
    {
        IReadOnlyList<PhaseRuleDto> other = [new("Raffle", null, new WeekTimeDto(DayOfWeek.Sunday, new TimeOnly(23, 59)), null)];

        var made = await _schedule.CreateSeriesAsync(Series(schedule: other), _organiser, Ct);
        Assert.Equal("series-invalid", made.Refusal!.Code);

        var kept = await _schedule.CreateSeriesAsync(Series(schedule: Schedule), _organiser, Ct);
        var edited = await _schedule.EditSeriesAsync(kept.Value!.Id, Series(schedule: other), _organiser, Ct);
        Assert.Equal("series-invalid", edited.Refusal!.Code);
    }

    /// <summary>#115: the mode's phases are asked for only when there is a schedule to check, and never for someone who may not edit.</summary>
    [Fact]
    public async Task The_modes_phases_are_asked_for_only_to_check_a_schedule_an_organiser_sent()
    {
        var made = await _schedule.CreateSeriesAsync(Series(), _organiser, Ct);
        await _schedule.EditSeriesAsync(made.Value!.Id, Series(schedule: []), _organiser, Ct);
        var refused = await _schedule.EditSeriesAsync(made.Value.Id, Series(schedule: Schedule), PersonId.New(), Ct);

        Assert.False(refused.IsSuccess);
        Assert.Equal(0, _offered.PhasesAsked);

        Assert.True((await _schedule.EditSeriesAsync(made.Value.Id, Series(schedule: Schedule), _organiser, Ct)).IsSuccess);
        Assert.Equal(1, _offered.PhasesAsked);
    }

    /// <summary>Changing the selection mode on Club settings or Series saves only the new mode's phases; with none known, nothing is dropped.</summary>
    [Fact]
    public void A_schedule_keeps_only_the_rules_for_the_phases_of_the_mode_it_is_saved_for()
    {
        var rules = PhaseRules.Parse("HostCall=Tue 09:00/;Raffle=/Wed 20:00;Voting=/Thu 20:00");

        Assert.Equal(["HostCall", "Voting"], PhaseRules.For(rules, ["HostCall", "Voting"]).Select(r => r.Phase));
        Assert.Equal(rules, PhaseRules.For(rules, []));
    }

    private sealed class Offered : IOfferedNightStrategies
    {
        public int PhasesAsked { get; private set; }

        private static readonly string[] Modes = ["Democracy"];
        private static readonly string[] Strategies = ["ByHand", "Borda", "Stv"];

        public string? SelectionMode(string name) => Modes.FirstOrDefault(m => string.Equals(m, name, StringComparison.OrdinalIgnoreCase));

        public Task<IReadOnlyList<string>?> PhasesOfAsync(string? selectionMode, CancellationToken ct)
        {
            PhasesAsked++;
            return Task.FromResult<IReadOnlyList<string>?>(string.IsNullOrEmpty(selectionMode) || SelectionMode(selectionMode) is not null ? ["HostCall", "Voting"] : null);
        }

        public string? TableBuilding(string name) => Strategies.FirstOrDefault(s => string.Equals(s, name, StringComparison.OrdinalIgnoreCase));
    }
}
