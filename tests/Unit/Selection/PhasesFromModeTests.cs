using System.Text.Json;
using GameKnights.GameNights.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.Selection.Application;
using GameKnights.Selection.Contracts;
using GameKnights.Selection.GameOffering.HostPicks;
using GameKnights.Selection.HostSelection.Volunteer;
using GameKnights.Selection.Modes.Democracy;
using GameKnights.Selection.ParticipantChoice.RankedChoice;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Data;
using GameKnights.SharedKernel.Options;
using GameKnights.Tests.Fakes;
using Microsoft.Extensions.Time.Testing;

namespace GameKnights.Tests.Unit.Selection;

/// <summary>
/// #114 SC-001, SC-004, FR-003: a night's phases come from its own selection mode. Democracy's are today's, a mode
/// with phases of its own gets those without any edit to Selection, and a phase name is checked against the night's list.
/// </summary>
[Trait("Category", "Unit")]
public class PhasesFromModeTests
{
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero));
    private readonly PhaseTests.PhaseRepository _repo = new();
    private readonly FakeMembership _membership = new();
    private readonly PersonId _organiser = PersonId.New();
    private readonly GameNightId _night = GameNightId.New();

    public PhasesFromModeTests() => _membership.Roles[_organiser] = RoleDto.Organiser;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private DateTimeOffset Now => _clock.GetUtcNow();

    private Task Open(NightPhaseList list, params PhaseTimesDto[] times) =>
        new SetUpPhases(_repo, list).HandleAsync(
            new GameNightOpened(_night, new DateOnly(2026, 12, 7), new TimeOnly(19, 0), new TimeOnly(23, 0), "Hall", 6, null, times) { OccurredAt = Now }, Ct);

    private ControlPhases Control(NightPhaseList list) => new(_repo, new SelectionContext(_repo, _membership, _clock, list));

    [Fact]
    public async Task A_Democracy_night_with_no_schedule_gets_todays_phases()
    {
        await Open(DemocracyPhases.List(_repo, _membership, _clock));

        Assert.Equal(["HostCall", "Voting"], _repo.Phases.Select(p => p.Kind));
        var (host, voting) = (_repo.Phases[0], _repo.Phases[1]);
        Assert.Equal((Now, (DateTimeOffset?)null, ""), (host.OpensAt!.Value, host.ClosesAt, host.Reminders));
        Assert.Equal(((DateTimeOffset?)null, (DateTimeOffset?)null, ""), (voting.OpensAt, voting.ClosesAt, voting.Reminders));
    }

    [Fact]
    public async Task A_Democracy_night_with_a_schedule_gets_todays_phases_times_and_reminders()
    {
        var hostOpens = Now.AddHours(1);
        var hostCloses = Now.AddDays(1);
        var votingCloses = Now.AddDays(2);

        await Open(DemocracyPhases.List(_repo, _membership, _clock),
            new PhaseTimesDto("HostCall", hostOpens, hostCloses, [60]),
            new PhaseTimesDto("Voting", null, votingCloses, [60, 720, 300]));

        Assert.Equal(["HostCall", "Voting"], _repo.Phases.Select(p => p.Kind));
        Assert.Equal((hostOpens, hostCloses, "60"), (_repo.Phases[0].OpensAt!.Value, _repo.Phases[0].ClosesAt!.Value, _repo.Phases[0].Reminders));
        // Voting opens when the host call closes, at its scheduled close.
        Assert.Equal((hostCloses, votingCloses, "720,300,60"), (_repo.Phases[1].OpensAt!.Value, _repo.Phases[1].ClosesAt!.Value, _repo.Phases[1].Reminders));
    }

    [Fact]
    public async Task A_mode_with_its_own_phases_gets_them_without_any_edit_to_Selection()
    {
        // The club's default mode is Selection's (#117).
        _repo.ClubDefaults = GameKnights.Selection.Domain.Settings.ClubSelectionDefaults.Start("OwnPhases");
        var list = DemocracyPhases.List(_repo, _membership, _clock, new Democracy(), new OwnPhases());
        var firstCloses = Now.AddHours(2);

        await Open(list, new PhaseTimesDto("Propose", null, firstCloses, null));

        Assert.Equal(["Propose", "Vote"], _repo.Phases.Select(p => p.Kind));
        Assert.Equal(firstCloses, _repo.Phases[1].OpensAt);

        // Closing the first by hand opens the second then: "the phase after it" is the mode's order.
        await Control(list).CloseAsync(_night, "Propose", _organiser, Ct);
        Assert.Equal(Now, _repo.Phases[1].OpensAt);
    }

    /// <summary>#115: Selection's rules find the host call and voting by purpose, whatever the mode calls them and whichever stage runs them.</summary>
    [Fact]
    public async Task A_nights_host_call_and_voting_are_found_by_purpose()
    {
        _repo.ClubDefaults = GameKnights.Selection.Domain.Settings.ClubSelectionDefaults.Start("OwnPhases");
        var list = DemocracyPhases.List(_repo, _membership, _clock, new Democracy(), new OwnPhases());
        await Open(list);
        var context = new SelectionContext(_repo, _membership, _clock, list);

        Assert.Equal("Propose", (await context.PhaseAsync(_night, PhasePurpose.HostCall, Ct))!.Kind);
        Assert.Equal("Vote", (await context.PhaseAsync(_night, PhasePurpose.Voting, Ct))!.Kind);
    }

    /// <summary>#113, FR-008: whichever of its phases a mode opens, by hand or on its schedule, GameNights is told once, so free places are given then.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Each_phase_a_mode_opens_is_said_once(bool scheduled)
    {
        _repo.ClubDefaults = GameKnights.Selection.Domain.Settings.ClubSelectionDefaults.Start("OwnPhases");
        var list = DemocracyPhases.List(_repo, _membership, _clock, new Democracy(), new OwnPhases());
        var advance = new AdvanceDuePhases(_repo, _clock);
        await Open(list, new PhaseTimesDto("Propose", null, scheduled ? Now.AddHours(1) : null, null));
        await advance.AdvanceAsync(Ct);
        Assert.Single(_repo.Events.Events.OfType<PhaseOpenedOrReopened>());
        await advance.AdvanceAsync(Ct);
        Assert.Single(_repo.Events.Events.OfType<PhaseOpenedOrReopened>());

        if (scheduled)
        {
            _clock.Advance(TimeSpan.FromMinutes(61));
            await advance.AdvanceAsync(Ct);
        }
        else
        {
            await Control(list).CloseAsync(_night, "Propose", _organiser, Ct);
        }

        Assert.Equal([_night, _night], _repo.Events.Events.OfType<PhaseOpenedOrReopened>().Select(e => e.GameNightId));
    }
    [Fact]
    public async Task A_night_whose_mode_is_no_longer_offered_gets_the_first_registered_modes_phases()
    {
        _repo.ClubDefaults = GameKnights.Selection.Domain.Settings.ClubSelectionDefaults.Start("Retired");

        await Open(DemocracyPhases.List(_repo, _membership, _clock));

        Assert.Equal(["HostCall", "Voting"], _repo.Phases.Select(p => p.Kind));
    }

    [Theory]
    [InlineData("HostCall")]
    [InlineData("hostcall")]
    [InlineData("HOSTCALL")]
    [InlineData("0")]
    public async Task A_phase_is_named_as_the_API_always_took_it_and_audited_under_its_id(string name)
    {
        var list = DemocracyPhases.List(_repo, _membership, _clock);
        await Open(list);

        var closed = await Control(list).CloseAsync(_night, name, _organiser, Ct);

        Assert.True(closed.IsSuccess);
        Assert.Equal("HostCall", closed.Value!.Kind);
        Assert.Single(_repo.Events.Events.OfType<PhaseChanged>(), e => e.Kind == "HostCall" && e.Subject == $"{_night}/HostCall");
    }

    [Theory]
    [InlineData("Shortlist")]
    [InlineData("2")]
    [InlineData("")]
    public async Task A_name_not_in_the_nights_phase_list_is_refused_and_nothing_changes(string name)
    {
        var list = DemocracyPhases.List(_repo, _membership, _clock);
        await Open(list);

        var refused = await Control(list).CloseAsync(_night, name, _organiser, Ct);

        Assert.Equal("phase-not-found", refused.Refusal!.Code);
        Assert.Equal("That phase doesn't exist for this game night.", refused.Refusal.Message);
        Assert.Empty(_repo.Events.Events);
        Assert.All(_repo.Phases, p => Assert.Null(p.ClosesAt));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("NoSuchMode")]
    public void A_blank_or_unknown_mode_name_runs_the_hosts_first_registered_mode(string? name)
    {
        var first = new Democracy();
        var choice = new SelectionModeForNight(new OptionRegistry<ISelectionMode>([first]));

        Assert.Same(first, choice.ModeFor(name));
    }

    [Fact]
    public void Two_strategies_declaring_one_message_kind_are_refused_at_start_up()
    {
        var list = DemocracyPhases.List(_repo, _membership, _clock);

        var refused = Assert.Throws<InvalidOperationException>(() => new PhaseMessageOwners(
            list,
            new OptionRegistry<IHostSelectionPolicy>([new Volunteer()]),
            new OptionRegistry<IGameOfferingPolicy>([new HostPicks()]),
            new OptionRegistry<IParticipantChoicePolicy>([new RankedChoice(), new AlsoNominations()])));

        Assert.Contains("NominationsOpen", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Democracy_maps_each_phase_to_the_strategy_whose_messages_it_sends()
    {
        var owners = new PhaseMessageOwners(
            DemocracyPhases.List(_repo, _membership, _clock),
            new OptionRegistry<IHostSelectionPolicy>([new Volunteer()]),
            new OptionRegistry<IGameOfferingPolicy>([new HostPicks()]),
            new OptionRegistry<IParticipantChoicePolicy>([new RankedChoice()]));

        Assert.Equal(
            [("HostCall", "NominationsOpen"), ("Voting", "VotingOpen"), ("Voting", "VotingClosesSoon"), ("Voting", "VotingClosesSoon2"), ("Voting", "VotingClosesSoon3")],
            owners.For(new SelectionClubSettings()).Select(d => (d.Phase, d.Message.Kind)));
    }

    /// <summary>A payload as the outbox stored it before #114: the phase as the number its enum had (0 the host call, 1 voting).</summary>
    private static string Stored<T>(T e, string kind, int before) where T : class =>
        JsonSerializer.Serialize(e, OutboxDbContextBase.JsonOptions).Replace($"\"kind\":\"{kind}\"", $"\"kind\":{before}", StringComparison.Ordinal);

    [Theory]
    [InlineData(0, "HostCall")]
    [InlineData(1, "Voting")]
    public void An_outbox_row_stored_before_phases_were_named_still_reads(int before, string kind)
    {
        var payload = Stored(new PhaseOpened(_night, kind, null), kind, before);
        Assert.Contains($"\"kind\":{before}", payload, StringComparison.Ordinal);

        var e = JsonSerializer.Deserialize<PhaseOpened>(payload, OutboxDbContextBase.JsonOptions)!;

        Assert.Equal(kind, e.Kind);
        Assert.Contains($"\"kind\":\"{kind}\"", JsonSerializer.Serialize(e, OutboxDbContextBase.JsonOptions), StringComparison.Ordinal);
    }

    [Fact]
    public void Every_phase_event_reads_a_stored_number()
    {
        var o = OutboxDbContextBase.JsonOptions;
        Assert.Equal("Voting", JsonSerializer.Deserialize<PhaseClosingSoon>(Stored(new PhaseClosingSoon(_night, "Voting", Now, 2), "Voting", 1), o)!.Kind);
        Assert.Equal("HostCall", JsonSerializer.Deserialize<PhaseClosed>(Stored(new PhaseClosed(_night, "HostCall"), "HostCall", 0), o)!.Kind);
        Assert.Equal("Voting", JsonSerializer.Deserialize<PhaseChanged>(Stored(new PhaseChanged(_night, "Voting", "Closed", null, null), "Voting", 1), o)!.Kind);
    }
    /// <summary>A mode that lives only in this test: its own two phases, one for each purpose, voting run by the game offering stage.</summary>
    private sealed class OwnPhases : ISelectionMode
    {
        public string Name => "OwnPhases";
        public OptionDescription Description { get; } = new("Own phases", "Test only.", ["Propose", "Vote"]);
        public Type SettingsType => typeof(object);
        public bool PicksFillInOrder => false;
        public SelectionStages Stages(SelectionClubSettings club) => new("Volunteer", "HostPicks", "RankedChoice");

        public IReadOnlyList<ModePhase> Phases(SelectionClubSettings club) =>
            [new("Propose", SelectionStage.HostSelection, PhasePurpose.HostCall), new("Vote", SelectionStage.GameOffering, PhasePurpose.Voting)];
    }

    /// <summary>A participant choice that also claims "nominations open".</summary>
    private sealed class AlsoNominations : IParticipantChoicePolicy
    {
        public string Name => "AlsoNominations";
        public OptionDescription Description { get; } = new("Also", "Test only.", []);
        public Type SettingsType => typeof(object);

        public IReadOnlyList<PhaseMessage> Messages { get; } =
            [new("NominationsOpen", PhaseMessageTrigger.Opened, "s", "l", "b", PhaseMessageLink.NightPage, "x", "", 9)];

        public Refusal? Validate(
            IReadOnlyList<GameId> ranks, IReadOnlyCollection<GameId> ok, IReadOnlyCollection<GameId> no,
            IReadOnlySet<GameId> offered, SelectionClubSettings club) => null;
    }
}
