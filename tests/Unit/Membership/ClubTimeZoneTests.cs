using GameKnights.Membership.Application;
using GameKnights.Membership.Contracts;
using GameKnights.Membership.Domain;
using GameKnights.People.Domain;
using GameKnights.SharedKernel;
using GameKnights.Tests.Fakes;
using Microsoft.Extensions.Time.Testing;

namespace GameKnights.Tests.Unit.Membership;

/// <summary>No built-in club values (T206): a new club has no time zone, and is read in UTC until it sets one.</summary>
public class ClubTimeZoneTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 14, 18, 0, 0, TimeSpan.Zero);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public void A_new_club_has_no_time_zone() => Assert.Equal("", new ClubSettings().TimeZone);

    [Fact]
    public async Task A_club_with_no_time_zone_is_read_in_utc_until_it_sets_one()
    {
        var club = new InMemoryMemberships();
        var alex = Person.CreateAccount("Alex", "alex@example.com", new SignInIdentity("test", "Alex"), Now).Value!;
        Assert.True((await new SetUpTheClub(club, new FakeTimeProvider(Now)).SetUpAsync(alex.Id, new ClubSettingsChange(), Ct)).IsSuccess);
        Assert.Equal("UTC", (await new MembershipQueries(club).GetClubSettingsAsync(Ct)).TimeZone);

        var set = await new ChangeClubSettings(club, new FakeTimeProvider(Now)).ChangeAsync(new ClubSettingsChange(TimeZone: "Europe/Dublin"), alex.Id, Ct);
        Assert.True(set.IsSuccess);
        Assert.Equal("Europe/Dublin", (await new MembershipQueries(club).GetClubSettingsAsync(Ct)).TimeZone);
    }
}
