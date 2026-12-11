using GameKnights.People.Application;
using GameKnights.People.Contracts;
using GameKnights.People.Domain;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;
using GameKnights.Tests.Fakes;

namespace GameKnights.Tests.Unit.People;

/// <summary>
/// FR-027b (T251): the sign-in is shown read only, and the notifications email, where the club's emails go,
/// starts as the verified sign-in email; the member changes or clears it, and the format is checked.
/// </summary>
public class NotificationsEmailTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 11, 18, 0, 0, TimeSpan.Zero);

    private static Person Google(string email) =>
        Person.CreateAccount("Sam", SignInEmail.Verified(email), new SignInIdentity("auth0", "google-oauth2|123"), Now).Value!;

    [Fact]
    public void A_new_account_starts_with_its_verified_sign_in_email_confirmed()
    {
        var sam = Google("sam@example.com");

        Assert.Equal("sam@example.com", sam.NotificationsEmail);
        Assert.True(sam.NotificationsEmailConfirmed);
    }

    [Fact]
    public void A_new_account_with_an_unverified_email_has_no_notifications_email()
    {
        var sam = Person.CreateAccount("Sam", SignInEmail.Unverified("sam@example.com"), new SignInIdentity("auth0", "auth0|9"), Now).Value!;

        Assert.Null(sam.NotificationsEmail);
    }

    [Fact]
    public void The_sign_in_is_shown_with_the_providers_name_and_the_sign_in_email()
    {
        Assert.Equal(("Google", "sam@example.com"), Google("sam@example.com").SignInShown());
        Assert.Equal("Microsoft", SignInProviders.Name(new SignInIdentity("auth0", "windowslive|1")));
        Assert.Equal("the development sign-in", SignInProviders.Name(new SignInIdentity("development", "sam@example.com")));
    }

    [Fact]
    public void A_changed_address_is_stored_as_entered_and_unconfirmed()
    {
        var sam = Google("sam@example.com");

        Assert.Null(sam.SetNotificationsEmail("  Sam.Games@Example.net "));

        Assert.Equal("Sam.Games@Example.net", sam.NotificationsEmail);
        Assert.False(sam.NotificationsEmailConfirmed);
        Assert.Equal("sam@example.com", sam.Email);
    }

    [Fact]
    public void Clearing_it_leaves_no_notifications_email()
    {
        var sam = Google("sam@example.com");

        Assert.Null(sam.SetNotificationsEmail(""));

        Assert.Null(sam.NotificationsEmail);
        Assert.False(sam.NotificationsEmailConfirmed);
    }

    [Theory]
    [InlineData("sam")]
    [InlineData("sam@")]
    [InlineData("@example.com")]
    [InlineData("sam@example")]
    [InlineData("sam @example.com")]
    [InlineData("sam@@example.com")]
    [InlineData("sam@example..com")]
    public void A_malformed_address_is_refused_and_nothing_changes(string address)
    {
        var sam = Google("sam@example.com");

        var refused = sam.SetNotificationsEmail(address);

        Assert.Equal("email-invalid", refused?.Code);
        Assert.Equal("sam@example.com", sam.NotificationsEmail);
    }

    [Fact]
    public async Task Changing_it_is_audited_without_the_address_and_the_same_one_again_is_not()
    {
        var people = new InMemoryPeople();
        var sam = Google("sam@example.com");
        people.Add(sam);
        var mine = new MyAccount(people, TimeProvider.System);
        var ct = TestContext.Current.CancellationToken;

        var set = await mine.SetNotificationsEmailAsync(sam.Id, "sam.games@example.net", ct);
        await mine.SetNotificationsEmailAsync(sam.Id, "sam.games@example.net", ct);

        Assert.True(set.IsSuccess);
        Assert.Equal("sam.games@example.net", set.Value!.NotificationsEmail);
        Assert.Equal("Google", set.Value.SignInProvider);
        var e = Assert.IsType<NotificationsEmailChanged>(Assert.Single(people.Events.Events));
        Assert.Equal(sam.Id, e.Actor);
        Assert.Equal(Channel.SignedIn, e.Channel);
        Assert.DoesNotContain("@", e.After);
    }

    [Fact]
    public async Task A_malformed_address_through_the_account_is_refused()
    {
        var people = new InMemoryPeople();
        var sam = Google("sam@example.com");
        people.Add(sam);

        var set = await new MyAccount(people, TimeProvider.System).SetNotificationsEmailAsync(sam.Id, "not an email", TestContext.Current.CancellationToken);

        Assert.False(set.IsSuccess);
        Assert.Equal("email-invalid", set.Refusal!.Code);
        Assert.Empty(people.Events.Events);
    }

    [Fact]
    public async Task Notifications_reads_the_notifications_email_and_none_once_cleared()
    {
        var people = new InMemoryPeople();
        var sam = Google("sam@example.com");
        people.Add(sam);
        var ct = TestContext.Current.CancellationToken;

        sam.SetNotificationsEmail("sam.games@example.net");
        Assert.Equal("sam.games@example.net", await people.GetNotificationsEmailAsync(sam.Id, ct));

        sam.SetNotificationsEmail(null);
        Assert.Null(await people.GetNotificationsEmailAsync(sam.Id, ct));
    }
}
