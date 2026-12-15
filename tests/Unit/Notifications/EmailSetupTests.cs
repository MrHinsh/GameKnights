using GameKnights.Notifications.Application;
using GameKnights.Notifications.Contracts;
using GameKnights.Notifications.Domain;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;
using GameKnights.Tests.Fakes;

namespace GameKnights.Tests.Unit.Notifications;

/// <summary>
/// The club's own mail account, set up by an organiser in the app (docs/archive/design.md, Email): off until it is
/// set up, the password stored only encrypted and never read back, and each change audited without it.
/// </summary>
public class EmailSetupTests
{
    private static readonly PersonId Organiser = PersonId.New();

    private static EmailSetupChange Account(string? password = "s3cret") =>
        new(true, "smtp.example.org", 587, "club@example.org", "club", password, true);

    [Fact]
    public async Task Email_is_off_until_an_organiser_sets_it_up()
    {
        var (setup, _) = New();

        Assert.False((await setup.GetAsync(TestContext.Current.CancellationToken)).On);
        Assert.Null(await ((ISmtpSettings)setup).GetAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task The_password_is_stored_encrypted_never_shown_and_given_only_to_the_channel()
    {
        var (setup, store) = New();

        var saved = await setup.SaveAsync(Account(), Organiser, TestContext.Current.CancellationToken);

        Assert.True(saved.IsSuccess);
        Assert.True(saved.Value!.HasPassword);
        Assert.DoesNotContain("s3cret", store.Setup!.ProtectedPassword!, StringComparison.Ordinal);
        var smtp = await ((ISmtpSettings)setup).GetAsync(TestContext.Current.CancellationToken);
        Assert.Equal("s3cret", smtp!.Password);
        Assert.Equal("club@example.org", smtp.From);
    }

    [Fact]
    public async Task A_blank_password_keeps_the_saved_one_and_an_empty_one_removes_it()
    {
        var (setup, store) = New();
        await setup.SaveAsync(Account(), Organiser, TestContext.Current.CancellationToken);
        var kept = store.Setup!.ProtectedPassword;

        await setup.SaveAsync(Account(password: null) with { Port = 465 }, Organiser, TestContext.Current.CancellationToken);
        Assert.Equal(kept, store.Setup.ProtectedPassword);

        var removed = await setup.SaveAsync(Account(password: ""), Organiser, TestContext.Current.CancellationToken);
        Assert.False(removed.Value!.HasPassword);
    }

    [Fact]
    public async Task Each_change_is_audited_with_the_organiser_and_without_the_password()
    {
        var (setup, store) = New();

        await setup.SaveAsync(Account(), Organiser, TestContext.Current.CancellationToken);

        var e = Assert.IsType<EmailSetupChanged>(Assert.Single(store.Events.Events));
        Assert.Equal(Organiser, e.Actor);
        Assert.DoesNotContain("s3cret", e.After!, StringComparison.Ordinal);
        Assert.Contains("password changed", e.After!, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Switching_on_without_a_server_or_from_address_is_refused()
    {
        var (setup, store) = New();

        var refused = await setup.SaveAsync(Account() with { Host = " " }, Organiser, TestContext.Current.CancellationToken);

        Assert.False(refused.IsSuccess);
        Assert.Equal("email-incomplete", refused.Refusal!.Code);
        Assert.Empty(store.Events.Events);
    }

    [Fact]
    public async Task Switched_off_the_channel_gets_nothing_even_with_an_account_saved()
    {
        var (setup, _) = New();
        await setup.SaveAsync(Account() with { On = false }, Organiser, TestContext.Current.CancellationToken);

        Assert.Null(await ((ISmtpSettings)setup).GetAsync(TestContext.Current.CancellationToken));
    }

    private static (EmailSetupUseCases Setup, Store Store) New()
    {
        var store = new Store();
        return (new EmailSetupUseCases(store, new ReversingProtector(), TimeProvider.System), store);
    }

    private sealed class Store : IEmailSetupStore
    {
        public EmailSetup? Setup { get; private set; }
        public ListOutbox Events { get; } = new();
        public IOutbox Outbox => Events;
        public Task<EmailSetup?> GetAsync(CancellationToken ct) => Task.FromResult(Setup);
        public void Add(EmailSetup setup) => Setup = setup;
        public Task SaveAsync(CancellationToken ct) => Task.CompletedTask;
    }

    /// <summary>Stands in for Data Protection: anything but the plain text.</summary>
    private sealed class ReversingProtector : ISecretProtector
    {
        public string Protect(string secret) => "enc:" + new string([.. secret.Reverse()]);
        public string Unprotect(string protectedSecret) => new([.. protectedSecret["enc:".Length..].Reverse()]);
    }
}
