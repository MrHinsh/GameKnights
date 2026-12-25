using GameKnights.GameNights.Application;
using GameKnights.GameNights.Contracts;
using GameKnights.GameNights.Domain;
using GameKnights.Membership.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;
using GameKnights.Tests.Fakes;
using Microsoft.Extensions.Time.Testing;

namespace GameKnights.Tests.Unit.GameNights;

/// <summary>
/// T069, FR-008 to FR-011: series open their next night by themselves, skipped dates never open, one-off
/// nights, cancel and move, the registration window, no capacity by default, and phase times counted from
/// the night across a clock change. The clock is moved by hand (time travel).
/// </summary>
public class WeeklyCycleTests
{
    private readonly InMemoryGameNights _nights = new();
    private readonly FakeMembership _membership = new();
    // Tuesday 1 December 2026, noon in London.
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero));
    private readonly PersonId _organiser = PersonId.New();
    private readonly ScheduleNights _schedule;
    private readonly OpenNextNights _openNext;

    public WeeklyCycleTests()
    {
        _membership.Roles[_organiser] = RoleDto.Organiser;
        _membership.Settings = Club();
        _openNext = new OpenNextNights(_nights, _membership, _clock);
        _schedule = new ScheduleNights(_nights, _membership, _openNext, _clock);
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static ClubSettingsDto Club(int? capacity = null) => new(
        "Club", "The Hall", new TimeOnly(23, 0), "Europe/London", 4, 6, 15,
        new BordaWeights(3, 2, 1, 0.5m), 3, 3, true, Capacity: capacity);

    private static SeriesRequest Mondays(string name = "Monday meetup", int every = 1, string? venue = null, IReadOnlyList<PhaseRuleDto>? schedule = null) =>
        new(name, DayOfWeek.Monday, every, new TimeOnly(19, 0), new TimeOnly(23, 0), venue, null, new DateOnly(2026, 12, 7), null, schedule);

    private List<GameNight> OpenNights => _nights.All.Where(n => n.Status == GameNightStatus.Open).OrderBy(n => n.Date).ToList();

    [Fact]
    public async Task Creating_a_series_opens_its_next_night_with_its_own_settings()
    {
        var series = (await _schedule.CreateSeriesAsync(Mondays(venue: "Back room"), _organiser, Ct)).Value!;

        var night = Assert.Single(_nights.All);
        Assert.Equal(new DateOnly(2026, 12, 7), night.Date);
        Assert.Equal("Back room", night.Venue);
        Assert.Equal("Monday meetup", night.Name);
        Assert.Equal(series.Id, night.SeriesId);
        Assert.Null(night.Capacity);
        Assert.Equal("FREQ=WEEKLY;INTERVAL=1;BYDAY=MO", series.RRule);
        Assert.Single(_nights.Events.Events.OfType<GameNightOpened>());
    }

    [Fact]
    public async Task Two_series_each_open_their_own_next_night()
    {
        await _schedule.CreateSeriesAsync(Mondays(), _organiser, Ct);
        await _schedule.CreateSeriesAsync(
            new SeriesRequest("Big game Saturday", DayOfWeek.Saturday, 2, new TimeOnly(12, 0), new TimeOnly(18, 0), null, 30,
                new DateOnly(2026, 12, 5), null, null), _organiser, Ct);

        Assert.Equal(2, OpenNights.Count);
        var saturday = OpenNights.Single(n => n.Date.DayOfWeek == DayOfWeek.Saturday);
        Assert.Equal(new DateOnly(2026, 12, 5), saturday.Date);
        Assert.Equal(30, saturday.Capacity);
        Assert.Equal("The Hall", saturday.Venue);
    }

    [Fact]
    public async Task The_next_night_opens_once_the_last_one_is_past_and_running_twice_opens_nothing_more()
    {
        await _schedule.CreateSeriesAsync(Mondays(), _organiser, Ct);
        Assert.Equal(0, await _openNext.OpenDueAsync(Ct));

        _clock.Advance(TimeSpan.FromDays(7)); // Tuesday 8 December: Monday 7 is past.
        Assert.Equal(1, await _openNext.OpenDueAsync(Ct));
        Assert.Equal(0, await _openNext.OpenDueAsync(Ct));
        Assert.Equal(new DateOnly(2026, 12, 14), _nights.All.Max(n => n.Date));
    }

    [Fact]
    public async Task Every_other_week_skips_a_week()
    {
        await _schedule.CreateSeriesAsync(Mondays(every: 2), _organiser, Ct);
        _clock.Advance(TimeSpan.FromDays(7));
        await _openNext.OpenDueAsync(Ct);

        Assert.Equal(new DateOnly(2026, 12, 21), _nights.All.Max(n => n.Date));
    }

    [Fact]
    public async Task Skipping_the_open_date_cancels_it_and_opens_the_next_and_the_date_never_comes_back()
    {
        var series = (await _schedule.CreateSeriesAsync(Mondays(), _organiser, Ct)).Value!;

        var skipped = (await _schedule.SkipAsync(series.Id, new DateOnly(2026, 12, 7), null, _organiser, Ct)).Value!;

        Assert.Equal([new DateOnly(2026, 12, 7)], skipped.SkippedDates);
        Assert.Equal(GameNightStatus.Cancelled, _nights.All.Single(n => n.Date == new DateOnly(2026, 12, 7)).Status);
        Assert.Equal(new DateOnly(2026, 12, 14), Assert.Single(OpenNights).Date);
        Assert.Equal(new DateOnly(2026, 12, 14), skipped.NextNight);

        var unskipped = (await _schedule.UnskipAsync(series.Id, new DateOnly(2026, 12, 7), _organiser, Ct)).Value!;
        Assert.Empty(unskipped.SkippedDates);
        // The night the skip cancelled is back on, beside the next one that opened (T072).
        Assert.Equal([new DateOnly(2026, 12, 7), new DateOnly(2026, 12, 14)], OpenNights.Select(n => n.Date));
    }

    [Fact]
    public async Task Skipping_a_date_the_series_does_not_meet_on_is_refused()
    {
        var series = (await _schedule.CreateSeriesAsync(Mondays(), _organiser, Ct)).Value!;

        var r = await _schedule.SkipAsync(series.Id, new DateOnly(2026, 12, 8), null, _organiser, Ct);

        Assert.Equal("not-a-series-date", r.Refusal!.Code);
    }

    [Fact]
    public async Task An_ended_series_opens_no_more_nights()
    {
        var series = (await _schedule.CreateSeriesAsync(Mondays(), _organiser, Ct)).Value!;
        await _schedule.EndSeriesAsync(series.Id, _organiser, Ct);
        _clock.Advance(TimeSpan.FromDays(14));

        Assert.Equal(0, await _openNext.OpenDueAsync(Ct));
    }

    [Fact]
    public async Task Ending_a_series_cancels_its_future_nights_with_no_sign_ups_and_keeps_those_with_some()
    {
        var series = (await _schedule.CreateSeriesAsync(Mondays(), _organiser, Ct)).Value!;
        await _schedule.SkipAsync(series.Id, new DateOnly(2026, 12, 7), null, _organiser, Ct);
        await _schedule.UnskipAsync(series.Id, new DateOnly(2026, 12, 7), _organiser, Ct); // 7 and 14 December both open
        var signedUp = _nights.All.Single(n => n.Date == new DateOnly(2026, 12, 14));
        Assert.True(signedUp.Register(PersonId.New(), Channel.OpenLink, _clock.GetUtcNow(), byOrganiser: false).IsSuccess);

        await _schedule.EndSeriesAsync(series.Id, _organiser, Ct);

        Assert.Equal(GameNightStatus.Cancelled, _nights.All.Single(n => n.Date == new DateOnly(2026, 12, 7)).Status);
        Assert.Equal(GameNightStatus.Open, signedUp.Status);
    }

    /// <summary>Someone waiting for a place has done something too: their night is kept like one with sign-ups (#113).</summary>
    [Fact]
    public async Task Ending_a_series_keeps_a_night_with_only_people_waiting()
    {
        var series = (await _schedule.CreateSeriesAsync(Mondays(), _organiser, Ct)).Value!;
        var night = _nights.All.Single(n => n.Date > new DateOnly(2026, 12, 6) && n.Status == GameNightStatus.Open);
        night.Edit(null, null, null, null, 1);
        var (came, waits) = (PersonId.New(), PersonId.New());
        Assert.True(night.Register(came, Channel.OpenLink, _clock.GetUtcNow(), byOrganiser: false).IsSuccess);
        Assert.True(night.WaitForPlace(waits, Channel.OpenLink, _clock.GetUtcNow()).IsSuccess);
        Assert.Null(night.Withdraw(came, _clock.GetUtcNow()));

        await _schedule.EndSeriesAsync(series.Id, _organiser, Ct);

        Assert.Equal(GameNightStatus.Open, night.Status);
        Assert.Equal([waits], night.WaitingList.Select(w => w.PersonId).ToArray());
    }

    [Fact]
    public async Task Members_cannot_schedule()
    {
        var member = PersonId.New();
        _membership.Roles[member] = RoleDto.Member;

        Assert.Equal("organisers-only", (await _schedule.CreateSeriesAsync(Mondays(), member, Ct)).Refusal!.Code);
        Assert.Equal("organisers-only", (await _schedule.CreateOneOffAsync(new OneOffNightRequest(new DateOnly(2026, 12, 22), null, null, null, null, null), member, Ct)).Refusal!.Code);
    }

    [Fact]
    public async Task A_one_off_night_takes_the_clubs_defaults_and_can_be_moved_and_cancelled()
    {
        var night = (await _schedule.CreateOneOffAsync(new OneOffNightRequest(new DateOnly(2026, 12, 22), new TimeOnly(18, 0), null, "Festive games night", null, null), _organiser, Ct)).Value!;

        Assert.Equal("The Hall", night.Venue);
        Assert.Equal(new TimeOnly(23, 0), night.ClosingTime);
        Assert.Null(night.Capacity);
        Assert.Null(night.SeriesId);

        var moved = (await _schedule.MoveAsync(night.Id, new DateOnly(2026, 12, 23), _organiser, Ct)).Value!;
        Assert.Equal(new DateOnly(2026, 12, 23), moved.Date);
        Assert.Single(_nights.Events.Events.OfType<GameNightMoved>());

        var cancelled = (await _schedule.CancelAsync(night.Id, _organiser, Ct)).Value!;
        Assert.Equal(GameNightStatusDto.Cancelled, cancelled.Status);
        Assert.Equal("night-not-open", (await _schedule.CancelAsync(night.Id, _organiser, Ct)).Refusal!.Code);
    }

    [Fact]
    public async Task With_no_schedule_nothing_closes_by_itself()
    {
        await _schedule.CreateSeriesAsync(Mondays(), _organiser, Ct);

        var opened = Assert.Single(_nights.Events.Events.OfType<GameNightOpened>());
        Assert.Empty(opened.Phases!);
    }

    [Fact]
    public async Task A_series_schedule_is_counted_back_from_the_night()
    {
        PhaseRuleDto Rule(string phase, DayOfWeek? opens, DayOfWeek closes, int hour) =>
            new(phase, opens is { } o ? new WeekTimeDto(o, new TimeOnly(9, 0)) : null, new WeekTimeDto(closes, new TimeOnly(hour, 0)));
        await _schedule.CreateSeriesAsync(Mondays(schedule: [
            Rule("HostCall", DayOfWeek.Tuesday, DayOfWeek.Wednesday, 0),
            Rule("Voting", null, DayOfWeek.Thursday, 17)]), _organiser, Ct);

        var opened = Assert.Single(_nights.Events.Events.OfType<GameNightOpened>());
        var host = opened.Phases!.Single(p => p.Phase == "HostCall");
        Assert.Equal(new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero), host.OpensAt);
        Assert.Equal(new DateTimeOffset(2026, 12, 2, 0, 0, 0, TimeSpan.Zero), host.ClosesAt);
        Assert.Equal(new DateTimeOffset(2026, 12, 3, 17, 0, 0, TimeSpan.Zero), opened.Phases!.Single(p => p.Phase == "Voting").ClosesAt);
    }

    [Fact]
    public async Task A_one_off_night_needs_a_start_time_as_the_club_has_no_usual_one()
    {
        var refused = await _schedule.CreateOneOffAsync(new OneOffNightRequest(new DateOnly(2026, 12, 22), null, null, null, null, null), _organiser, Ct);

        Assert.Equal("start-time-required", refused.Refusal!.Code);
    }

    [Fact]
    public async Task A_one_off_night_always_follows_the_clubs_phase_schedule()
    {
        // The club's phase schedule is GameNights' (#117).
        _nights.ClubSchedule = ClubPhaseSchedule.Start("Voting=/Sun 12:00");

        await _schedule.CreateOneOffAsync(new OneOffNightRequest(new DateOnly(2026, 12, 22), new TimeOnly(19, 0), null, null, null, null), _organiser, Ct);

        var opened = Assert.Single(_nights.Events.Events.OfType<GameNightOpened>());
        Assert.Equal(new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero), opened.Phases!.Single(p => p.Phase == "Voting").ClosesAt);
    }

    [Fact]
    public void Schedule_times_follow_the_clocks_going_forward()
    {
        var schedule = PhaseSchedule.Parse("Voting=/Thu 23:00;HostCall=/Sun 12:00");
        var zone = TimeZoneInfo.FindSystemTimeZoneById("Europe/London");

        // Monday 30 March 2026; the clocks went forward on Sunday 29 March.
        var times = schedule.For(new DateOnly(2026, 3, 30), new TimeOnly(19, 0), zone);

        Assert.Equal(new DateTimeOffset(2026, 3, 26, 23, 0, 0, TimeSpan.Zero), times.Single(t => t.Phase == "Voting").ClosesAt);
        Assert.Equal(new DateTimeOffset(2026, 3, 29, 12, 0, 0, TimeSpan.FromHours(1)), times.Single(t => t.Phase == "HostCall").ClosesAt);
        Assert.Equal("Voting=/Thu 23:00;HostCall=/Sun 12:00", schedule.ToString());
    }

    [Fact]
    public void An_old_schedule_with_a_registration_phase_reads_as_host_call_then_voting()
    {
        // There is no registration phase: voting is how people sign up. Stored schedules that had one still read.
        var rules = PhaseRules.Parse("HostCall=/Tue 23:59;Voting=/Wed 23:59;Registration=/Mon 17:00");

        Assert.Equal(["HostCall", "Voting"], rules.Select(r => r.Phase));
        Assert.Equal(["HostCall", "Voting"], PhaseSchedule.Phases);
    }
}

/// <summary>FR-011: no capacity limit by default; a limit the club set is the only thing that turns anyone away.</summary>
public class CapacityTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void With_no_limit_nobody_is_ever_refused()
    {
        var night = GameNight.Schedule(new DateOnly(2026, 12, 7), new TimeOnly(19, 0), new TimeOnly(23, 0), "Hall", 2, null);

        for (var i = 0; i < 200; i++)
        {
            Assert.True(night.Register(PersonId.New(), Channel.OpenLink, Now, byOrganiser: false).IsSuccess);
        }
    }

    [Fact]
    public void A_limit_the_club_set_refuses_with_a_clear_message_but_not_an_organiser()
    {
        var night = GameNight.Schedule(new DateOnly(2026, 12, 7), new TimeOnly(19, 0), new TimeOnly(23, 0), "Hall", 2, 1);
        night.Register(PersonId.New(), Channel.OpenLink, Now, byOrganiser: false);

        var refused = night.Register(PersonId.New(), Channel.OpenLink, Now, byOrganiser: false).Refusal!;

        Assert.Equal("night-full", refused.Code);
        Assert.Contains("limit of 1", refused.Message);
        Assert.True(night.Register(PersonId.New(), Channel.Proxy, Now, byOrganiser: true).IsSuccess);
    }

    [Fact]
    public void Tables_never_limit_players()
    {
        var night = GameNight.Schedule(new DateOnly(2026, 12, 7), new TimeOnly(19, 0), new TimeOnly(23, 0), "Hall", 1, null);

        for (var i = 0; i < 20; i++)
        {
            Assert.True(night.Register(PersonId.New(), Channel.OpenLink, Now, byOrganiser: false).IsSuccess);
        }
    }
}
