using GameKnights.GameNights.Application;
using GameKnights.GameNights.Contracts;
using GameKnights.GameNights.Domain;
using GameKnights.Membership.Contracts;
using GameKnights.SharedKernel.Events;
using GameKnights.SharedKernel;
using GameKnights.Tests.Fakes;
using Microsoft.Extensions.Time.Testing;

namespace GameKnights.Tests.Unit.GameNights;

/// <summary>
/// "last came {date}" on a join suggestion (FR-101-4, board 17d): the date of the last night, not cancelled, up to the
/// given date, that each person was registered for; nobody who never came has a date.
/// </summary>
public class LastNightRegisteredTests
{
    private readonly InMemoryGameNights _nights = new();
    private readonly FakeMembership _membership = new();
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 11, 1, 12, 0, 0, TimeSpan.Zero));
    private readonly PersonId _organiser = PersonId.New();
    private readonly ScheduleNights _schedule;

    public LastNightRegisteredTests()
    {
        _membership.Roles[_organiser] = RoleDto.Organiser;
        _membership.Settings = new ClubSettingsDto(
            "Club", "The Hall", new TimeOnly(23, 0), "Europe/London", 4, 6, 15,
            new BordaWeights(3, 2, 1, 0.5m), 3, 3, true);
        _schedule = new ScheduleNights(_nights, _membership, new OpenNextNights(_nights, _membership, _clock), _clock);
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<GameNightDto> Night(DateOnly date, params PersonId[] registered)
    {
        var night = (await _schedule.CreateOneOffAsync(new OneOffNightRequest(date, new TimeOnly(19, 0), null, null, null, null), _organiser, Ct)).Value!;
        foreach (var p in registered)
        {
            _nights.All.Single(n => n.Id == night.Id).Register(p, Channel.OpenLink, _clock.GetUtcNow(), byOrganiser: false);
        }

        return night;
    }

    [Fact]
    public async Task Each_person_gets_the_date_of_their_last_night_and_someone_who_never_came_gets_none()
    {
        var ann = PersonId.New();
        var ben = PersonId.New();
        var cat = PersonId.New();
        await Night(new DateOnly(2026, 11, 9), ann, ben);
        await Night(new DateOnly(2026, 11, 23), ann);
        var cancelled = await Night(new DateOnly(2026, 11, 30), ben);
        await _schedule.CancelAsync(cancelled.Id, _organiser, Ct);
        await Night(new DateOnly(2026, 12, 7), ben);

        var last = await new GameNightQueries(_nights, _membership, _clock)
            .LastNightRegisteredAsync([ann, ben, cat], new DateOnly(2026, 12, 1), Ct);

        Assert.Equal(new DateOnly(2026, 11, 23), last[ann]);
        Assert.Equal(new DateOnly(2026, 11, 9), last[ben]);
        Assert.False(last.ContainsKey(cat));
    }
}
