using GameKnights.GameNights.Application;
using GameKnights.GameNights.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.Notifications.Application;
using GameKnights.Notifications.Domain;
using GameKnights.People.Domain;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;
using GameKnights.Tests.Fakes;
using Microsoft.Extensions.Time.Testing;

namespace GameKnights.Tests.Unit.Notifications;

/// <summary>
/// #114 SC-002, SC-004a: the phase messages come from what the strategies declare, and every one is what members got
/// before, field by field, by email and in the browser; the My messages list is today's twelve, in today's order.
/// </summary>
[Trait("Category", "Unit")]
public class PhaseMessagesTests
{
    private const string Day = "Tuesday 22 December";
    private const string Footer = "\n\nTuesday 22 December, 19:00, The Hall\n\nYou get this because you're a member of Club. Turn these emails off: /me/notifications";

    private readonly InMemoryGameNights _nights = new();
    private readonly InMemoryPeople _people = new();
    private readonly FakeMembership _membership = new();
    private readonly BrowserPushTests.Store _store = new();
    private readonly BrowserPushTests.FakePush _push = new();
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero));
    private readonly PersonId _organiser = PersonId.New();

    public PhaseMessagesTests()
    {
        _membership.Roles[_organiser] = RoleDto.Organiser;
        _membership.Settings = new ClubSettingsDto(
            "Club", "The Hall", new TimeOnly(23, 0), "Europe/London", 4, 6, 15,
            new BordaWeights(3, 2, 1, 0.5m), 3, 3, true);
        // The club's phase schedule is GameNights' (#117).
        _nights.ClubSchedule = GameKnights.GameNights.Domain.ClubPhaseSchedule.Start("HostCall=Tue 09:00/Wed 00:00;Voting=/Thu 00:00/720,300,60");
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private SendMessages Send => new(_store, new BrowserPushTests.Links(), _people, new GameNightQueries(_nights, _membership, _clock), _membership, _clock, _store);

    private DateTimeOffset Deadline => _clock.GetUtcNow().AddHours(5);

    private async Task<(GameNightDto Night, PersonId Ann)> NightWithAnnOnBothChannels(string kind)
    {
        var p = Person.CreateAccount("Ann", "ann@example.test", new SignInIdentity("test", "Ann"), _clock.GetUtcNow()).Value!;
        _people.Add(p);
        _membership.Roles[p.Id] = RoleDto.Member;
        await new ChannelPreferences(_store, new GameNightQueries(_nights, _membership, _clock), new DemocracyMessages()).SetBrowserAsync(p.Id, kind, true, Ct);
        await new BrowserPush(_store, _push, _clock).SubscribeAsync(p.Id, "https://push.example.test/ann", "k", "a", Ct);
        var schedule = new ScheduleNights(_nights, _membership, new OpenNextNights(_nights, _membership, _clock), _clock);
        var night = (await schedule.CreateOneOffAsync(new OneOffNightRequest(new DateOnly(2026, 12, 22), new TimeOnly(19, 0), null, null, null, null), _organiser, Ct)).Value!;
        return (night, p.Id);
    }

    private void AssertQueued(MessageKind kind, string subject, string lead, string button, string link)
    {
        var email = Assert.Single(_store.Messages, m => m.Channel == MessageChannel.Email);
        Assert.Equal(kind, email.Kind);
        Assert.Equal("ann@example.test", email.Address);
        Assert.Equal(subject, email.Subject);
        Assert.Equal($"{lead}\n\n{button}: {link}{Footer}", email.Body);
        Assert.Equal(link, email.Link);

        var browser = Assert.Single(_store.Messages, m => m.Channel == MessageChannel.Browser);
        Assert.Equal(kind, browser.Kind);
        Assert.Equal(subject, browser.Subject);
        Assert.Equal(lead, browser.Body);
        Assert.Equal(link, browser.Link);
    }

    public static TheoryData<string, bool, string, string, string, string, string> Opened => new()
    {
        { "HostCall", true, nameof(MessageKind.NominationsOpen), $"Nominations are open for {Day}",
            $"Hosting a game at Club on {Day}? Nominate what you'll bring by Tuesday 17:00.", "Nominate games", "/host" },
        { "HostCall", false, nameof(MessageKind.NominationsOpen), $"Nominations are open for {Day}",
            $"Hosting a game at Club on {Day}? Nominate what you'll bring.", "Nominate games", "/host" },
        { "Voting", true, nameof(MessageKind.VotingOpen), $"Voting is open for {Day}",
            $"Rank the games you'd like to play at Club on {Day}. Voting closes Tuesday 17:00.", "Vote now", "/club" },
        { "Voting", false, nameof(MessageKind.VotingOpen), $"Voting is open for {Day}",
            $"Rank the games you'd like to play at Club on {Day}.", "Vote now", "/club" },
    };

    [Theory]
    [MemberData(nameof(Opened))]
    public async Task A_phase_opening_sends_todays_message(string phase, bool scheduled, string kind, string subject, string lead, string button, string link)
    {
        var (night, _) = await NightWithAnnOnBothChannels(kind);

        await new TellMembersPhaseOpened(Send, new DemocracyMessages()).HandleAsync(new PhaseOpened(night.Id, phase, scheduled ? Deadline : null), Ct);

        AssertQueued(Enum.Parse<MessageKind>(kind), subject, lead, button, link);
    }

    [Theory]
    [InlineData(0, nameof(MessageKind.VotingClosesSoon))]
    [InlineData(1, nameof(MessageKind.VotingClosesSoon))]
    [InlineData(2, nameof(MessageKind.VotingClosesSoon2))]
    [InlineData(3, nameof(MessageKind.VotingClosesSoon3))]
    [InlineData(5, nameof(MessageKind.VotingClosesSoon3))]
    public async Task Each_voting_reminder_sends_todays_message(int reminder, string kind)
    {
        var (night, _) = await NightWithAnnOnBothChannels(kind);

        await new TellMembersPhaseClosingSoon(Send, new DemocracyMessages()).HandleAsync(new PhaseClosingSoon(night.Id, "Voting", Deadline, reminder), Ct);

        AssertQueued(Enum.Parse<MessageKind>(kind), "Voting closes Tuesday 17:00",
            $"Voting for Club on {Day} closes Tuesday 17:00. If you haven't ranked your games yet, there's still time.", "Vote now", "/club");
    }

    [Fact]
    public async Task The_host_call_sends_no_reminder_and_a_phase_with_no_declared_message_sends_nothing()
    {
        var (night, _) = await NightWithAnnOnBothChannels(nameof(MessageKind.NominationsOpen));

        await new TellMembersPhaseClosingSoon(Send, new DemocracyMessages()).HandleAsync(new PhaseClosingSoon(night.Id, "HostCall", Deadline, 1), Ct);
        await new TellMembersPhaseOpened(Send, new DemocracyMessages()).HandleAsync(new PhaseOpened(night.Id, "NoSuchPhase", null), Ct);

        Assert.Empty(_store.Messages);
    }

    [Fact]
    public async Task My_messages_lists_todays_twelve_in_todays_order_with_todays_labels_and_reminder_times()
    {
        var view = await new ChannelPreferences(_store, new GameNightQueries(_nights, _membership, _clock), new DemocracyMessages()).GetAsync(PersonId.New(), Ct);

        Assert.Equal(
            ["NominationsOpen", "VotingOpen", "VotingClosesSoon", "VotingClosesSoon2", "VotingClosesSoon3", "ReserveGotPlace", "TablesPublished", "SeatChanged", "NightCancelled", "NightMoved", "RoleChanged", "NameClaimed"],
            view.Select(v => v.Kind));
        Assert.Equal(
            ["Nominations open", "Voting open", "Voting closes soon · 1st reminder", "Voting closes soon · 2nd reminder", "Voting closes soon · 3rd reminder",
             "You have a place", "Tables published", "Your seat changed", "Game night cancelled", "Game night moved", "Your role in the club", "A member claimed a name"],
            view.Select(v => v.Label));
        Assert.Equal(Today.When, view.Select(v => v.When));
        Assert.Equal(Today.Help, view.Select(v => v.Help));
        Assert.All(view, v => Assert.True(v.On));
        Assert.All(view, v => Assert.False(v.Browser));
    }

    [Fact]
    public void Each_strategy_declares_the_help_text_the_page_has_always_shown()
    {
        var help = DemocracyMessages.Owners.For(new SelectionClubSettings()).ToDictionary(d => d.Message.Kind, d => d.Message.Help);

        Assert.Equal("When the Host call opens and hosts can put games forward", help["NominationsOpen"]);
        Assert.Equal("When sign-up and picks open", help["VotingOpen"]);
        Assert.Equal("Only where voting's close is scheduled", help["VotingClosesSoon"]);
        Assert.Equal("", help["VotingClosesSoon2"]);
        Assert.Equal("", help["VotingClosesSoon3"]);
    }
}
