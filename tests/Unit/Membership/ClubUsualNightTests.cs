using GameKnights.Membership.Application;
using GameKnights.Membership.Contracts;
using GameKnights.People.Domain;
using GameKnights.SharedKernel;
using GameKnights.Tests.Fakes;
using Microsoft.Extensions.Time.Testing;

namespace GameKnights.Tests.Unit.Membership;

/// <summary>
/// Board 11 (Martin, 2026-12-10, overriding T206): the club has a usual night and start time again, the
/// starting day and time for a new series or one-off night. Neither has a built-in value; a change that
/// leaves them out keeps them, and Clear empties them.
/// </summary>
public class ClubUsualNightTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 18, 0, 0, TimeSpan.Zero);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private readonly InMemoryPeople people = new();
    private readonly InMemoryMemberships club = new();

    private async Task<PersonId> OrganiserAsync()
    {
        var p = Person.CreateAccount("Alex", "alex@example.com", new SignInIdentity("test", "Alex"), Now).Value!;
        people.Add(p);
        Assert.True((await new SetUpTheClub(club, new FakeTimeProvider(Now)).SetUpAsync(p.Id, new ClubSettingsChange(), Ct)).IsSuccess);
        return p.Id;
    }

    [Fact]
    public async Task A_new_club_has_no_usual_night_or_start_time()
    {
        await OrganiserAsync();

        var settings = await new MembershipQueries(club).GetClubSettingsAsync(Ct);

        Assert.Null(settings.MeetingDay);
        Assert.Null(settings.StartTime);
    }

    [Fact]
    public async Task The_organiser_sets_the_usual_night_and_start_time_and_a_later_change_keeps_them()
    {
        var alex = await OrganiserAsync();
        var change = new ChangeClubSettings(club, new FakeTimeProvider(Now));

        var set = await change.ChangeAsync(new ClubSettingsChange(MeetingDay: DayOfWeek.Monday, StartTime: new TimeOnly(19, 0)), alex, Ct);
        var later = await change.ChangeAsync(new ClubSettingsChange(Venue: "The Hall"), alex, Ct);

        Assert.Equal(DayOfWeek.Monday, set.Value!.MeetingDay);
        Assert.Equal(new TimeOnly(19, 0), later.Value!.StartTime);
        Assert.Equal(DayOfWeek.Monday, later.Value.MeetingDay);
    }

    [Fact]
    public async Task Clearing_empties_the_usual_night_and_start_time()
    {
        var alex = await OrganiserAsync();
        var change = new ChangeClubSettings(club, new FakeTimeProvider(Now));
        await change.ChangeAsync(new ClubSettingsChange(MeetingDay: DayOfWeek.Thursday, StartTime: new TimeOnly(18, 30)), alex, Ct);

        var cleared = await change.ChangeAsync(new ClubSettingsChange(ClearMeetingDay: true, ClearStartTime: true), alex, Ct);

        Assert.Null(cleared.Value!.MeetingDay);
        Assert.Null(cleared.Value.StartTime);
    }
}
