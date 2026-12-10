using GameKnights.GameNights.Application;
using GameKnights.GameNights.Contracts;
using GameKnights.GameNights.Domain;
using GameKnights.Membership.Contracts;
using GameKnights.SharedKernel;
using GameKnights.Tests.Fakes;
using Microsoft.Extensions.Time.Testing;

namespace GameKnights.Tests.Unit.GameNights;

/// <summary>
/// FR-008, design board 12: a series that meets monthly on a weekday (the 2nd Monday, the last Monday),
/// and a reason kept with each skipped date ("Christmas week"). Weekly series are unchanged.
/// </summary>
public class MonthlySeriesTests
{
    private readonly InMemoryGameNights _nights = new();
    private readonly FakeMembership _membership = new();
    // Tuesday 1 December 2026, noon in London.
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero));
    private readonly PersonId _organiser = PersonId.New();
    private readonly ScheduleNights _schedule;

    public MonthlySeriesTests()
    {
        _membership.Roles[_organiser] = RoleDto.Organiser;
        _membership.Settings = new ClubSettingsDto(
            "Club", "The Hall", new TimeOnly(23, 0), "Europe/London", 4, 6, 15,
            new BordaWeights(3, 2, 1, 0.5m), 3, 3, true, PhaseSchedule: "");
        _schedule = new ScheduleNights(_nights, _membership, new OpenNextNights(_nights, _membership, _clock), _clock);
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static SeriesRequest Monthly(int week, DateOnly first) =>
        new("Monthly meetup", DayOfWeek.Monday, 1, new TimeOnly(19, 0), new TimeOnly(23, 0), null, null, first, null, null, week);

    private static List<DateOnly> Dates(GameNightSeries s, DateOnly from, int count)
    {
        var dates = new List<DateOnly>();
        for (var d = s.NextDate(from); d is { } next && dates.Count < count; d = s.NextDate(next.AddDays(1)))
        {
            dates.Add(next);
        }

        return dates;
    }

    [Fact]
    public void The_second_Monday_of_each_month()
    {
        var s = GameNightSeries.Create(Monthly(2, new DateOnly(2026, 12, 14)));

        Assert.Equal([new DateOnly(2026, 12, 14), new DateOnly(2027, 1, 11), new DateOnly(2027, 2, 8), new DateOnly(2027, 3, 8)],
            Dates(s, new DateOnly(2026, 12, 1), 4));
        Assert.Equal("FREQ=MONTHLY;BYDAY=2MO", s.RRule);
    }

    [Fact]
    public void The_last_Monday_is_the_fifth_in_a_month_with_five()
    {
        var s = GameNightSeries.Create(Monthly(-1, new DateOnly(2026, 12, 28)));

        // March 2027 has five Mondays (1, 8, 15, 22, 29): the last is the fifth.
        Assert.Equal([new DateOnly(2026, 12, 28), new DateOnly(2027, 1, 25), new DateOnly(2027, 2, 22), new DateOnly(2027, 3, 29)],
            Dates(s, new DateOnly(2026, 12, 1), 4));
        Assert.Equal("FREQ=MONTHLY;BYDAY=-1MO", s.RRule);
    }

    [Fact]
    public void The_fourth_Monday_is_not_the_fifth()
    {
        var s = GameNightSeries.Create(Monthly(4, new DateOnly(2027, 3, 22)));

        Assert.True(s.Occurs(new DateOnly(2027, 3, 22)));
        Assert.False(s.Occurs(new DateOnly(2027, 3, 29)));
    }

    [Fact]
    public void The_first_night_must_be_that_weekday_of_its_month()
    {
        Assert.Equal("The first night must be the second Monday of its month.", GameNightSeries.Problem(Monthly(2, new DateOnly(2026, 12, 7))));
        Assert.NotNull(GameNightSeries.Problem(Monthly(5, new DateOnly(2026, 12, 28))));
        Assert.Null(GameNightSeries.Problem(Monthly(1, new DateOnly(2026, 12, 7))));
    }

    [Fact]
    public void A_weekly_series_is_unchanged()
    {
        var s = GameNightSeries.Create(new SeriesRequest("Weekly", DayOfWeek.Monday, 2, new TimeOnly(19, 0), new TimeOnly(23, 0), null, null,
            new DateOnly(2026, 12, 7), null, null));

        Assert.Null(s.WeekOfMonth);
        Assert.Equal([new DateOnly(2026, 12, 7), new DateOnly(2026, 12, 21), new DateOnly(2027, 1, 4)], Dates(s, new DateOnly(2026, 12, 1), 3));
    }

    [Fact]
    public async Task A_monthly_series_opens_its_first_night_and_lists_how_it_repeats()
    {
        var series = (await _schedule.CreateSeriesAsync(Monthly(2, new DateOnly(2026, 12, 14)), _organiser, Ct)).Value!;

        Assert.Equal(2, series.WeekOfMonth);
        Assert.Equal(new DateOnly(2026, 12, 14), Assert.Single(_nights.All).Date);
    }

    [Fact]
    public async Task A_skipped_date_keeps_its_reason_until_it_is_unskipped()
    {
        var series = (await _schedule.CreateSeriesAsync(Monthly(2, new DateOnly(2026, 12, 14)), _organiser, Ct)).Value!;

        var skipped = (await _schedule.SkipAsync(series.Id, new DateOnly(2026, 12, 14), " Christmas week ", _organiser, Ct)).Value!;
        skipped = (await _schedule.SkipAsync(series.Id, new DateOnly(2027, 1, 11), null, _organiser, Ct)).Value!;

        Assert.Equal([new SkippedDateDto(new DateOnly(2026, 12, 14), "Christmas week"), new SkippedDateDto(new DateOnly(2027, 1, 11), null)], skipped.Skips);
        Assert.Equal(new DateOnly(2027, 2, 8), skipped.NextNight);

        var unskipped = (await _schedule.UnskipAsync(series.Id, new DateOnly(2026, 12, 14), _organiser, Ct)).Value!;
        Assert.Equal([new SkippedDateDto(new DateOnly(2027, 1, 11), null)], unskipped.Skips);
        Assert.Null((await _nights.GetSeriesAsync(series.Id, Ct))!.SkipReasons);
    }

    [Fact]
    public async Task Skipping_a_date_a_monthly_series_does_not_meet_on_is_refused()
    {
        var series = (await _schedule.CreateSeriesAsync(Monthly(2, new DateOnly(2026, 12, 14)), _organiser, Ct)).Value!;

        var r = await _schedule.SkipAsync(series.Id, new DateOnly(2026, 12, 21), "Christmas week", _organiser, Ct);

        Assert.Equal("not-a-series-date", r.Refusal!.Code);
    }
}
