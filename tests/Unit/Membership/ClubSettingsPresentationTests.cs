using GameKnights.Membership.Application;
using GameKnights.Membership.Contracts;
using GameKnights.Membership.Domain;
using GameKnights.People.Contracts;
using GameKnights.People.Domain;
using GameKnights.SharedKernel;
using GameKnights.Tests.Fakes;
using Microsoft.Extensions.Time.Testing;

namespace GameKnights.Tests.Unit.Membership;

/// <summary>
/// #113: the club's Default view and "Show the view switch" (data-model.md Membership (club settings)
/// ClubSettings.NightPresentation, ClubSettings.OfferNightPresentationChoice).
/// </summary>
public class ClubSettingsPresentationTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 20, 18, 0, 0, TimeSpan.Zero);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public void A_new_club_starts_on_Sheet_view_with_the_view_switch_shown()
    {
        var club = new ClubSettings();

        Assert.Equal(NightPresentation.WholeNight, club.NightPresentation);
        Assert.True(club.OfferNightPresentationChoice);
    }

    private static async Task<(InMemoryMemberships Club, PersonId Organiser)> SetUpAsync()
    {
        var club = new InMemoryMemberships();
        var alex = Person.CreateAccount("Alex", "alex@example.com", new SignInIdentity("test", "Alex"), Now).Value!;
        Assert.True((await new SetUpTheClub(club, new FakeTimeProvider(Now)).SetUpAsync(alex.Id, new ClubSettingsChange(), Ct)).IsSuccess);
        return (club, alex.Id);
    }

    [Fact]
    public async Task A_set_up_club_reads_the_defaults()
    {
        var (club, _) = await SetUpAsync();

        var settings = await new MembershipQueries(club).GetClubSettingsAsync(Ct);

        Assert.Equal(NightPresentation.WholeNight, settings.NightPresentation);
        Assert.True(settings.OfferNightPresentationChoice);
    }

    [Fact]
    public async Task An_organiser_sets_the_default_view_and_hides_the_switch()
    {
        var (club, alex) = await SetUpAsync();

        var set = await new ChangeClubSettings(club, new FakeTimeProvider(Now))
            .ChangeAsync(new ClubSettingsChange(NightPresentation: NightPresentation.Guided, OfferNightPresentationChoice: false), alex, Ct);

        Assert.True(set.IsSuccess);
        var settings = await new MembershipQueries(club).GetClubSettingsAsync(Ct);
        Assert.Equal(NightPresentation.Guided, settings.NightPresentation);
        Assert.False(settings.OfferNightPresentationChoice);
    }

    [Fact]
    public async Task Saving_other_settings_keeps_both()
    {
        var (club, alex) = await SetUpAsync();
        var change = new ChangeClubSettings(club, new FakeTimeProvider(Now));
        await change.ChangeAsync(new ClubSettingsChange(NightPresentation: NightPresentation.Guided, OfferNightPresentationChoice: false), alex, Ct);

        await change.ChangeAsync(new ClubSettingsChange(Venue: "The Hall"), alex, Ct);

        var settings = await new MembershipQueries(club).GetClubSettingsAsync(Ct);
        Assert.Equal(NightPresentation.Guided, settings.NightPresentation);
        Assert.False(settings.OfferNightPresentationChoice);
    }

    [Fact]
    public async Task An_unknown_default_view_is_refused()
    {
        var (club, alex) = await SetUpAsync();

        var set = await new ChangeClubSettings(club, new FakeTimeProvider(Now))
            .ChangeAsync(new ClubSettingsChange(NightPresentation: (NightPresentation)42), alex, Ct);

        Assert.Equal("presentation-unknown", set.Refusal!.Code);
    }
}
