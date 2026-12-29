using GameKnights.GameNights.Application;
using GameKnights.GameNights.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.Notifications.Application;
using GameKnights.Notifications.Contracts;
using GameKnights.Notifications.Domain;
using GameKnights.People.Domain;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;
using GameKnights.Tests.Fakes;
using Microsoft.Extensions.Time.Testing;

namespace GameKnights.Tests.Unit.Notifications;

/// <summary>
/// Board 19: browser notifications are a second channel beside email. A member's browsers subscribe, each
/// notification is ticked for email and for the browser separately, the three "closes soon" reminders are their
/// own rows, and a browser the push service has forgotten is forgotten here too.
/// </summary>
public class BrowserPushTests
{
    private readonly InMemoryGameNights _nights = new();
    private readonly InMemoryPeople _people = new();
    private readonly FakeMembership _membership = new();
    private readonly Store _store = new();
    private readonly FakePush _push = new();
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero));
    private readonly PersonId _organiser = PersonId.New();

    public BrowserPushTests()
    {
        _membership.Roles[_organiser] = RoleDto.Organiser;
        _membership.Settings = new ClubSettingsDto(
            "Club", "The Hall", new TimeOnly(23, 0), "Europe/London", 4, 6, 15,
            new BordaWeights(3, 2, 1, 0.5m), 3, 3, true);
        // The club's phase schedule is GameNights' (#117).
        _nights.ClubSchedule = GameKnights.GameNights.Domain.ClubPhaseSchedule.Start("HostCall=Tue 09:00/Wed 00:00;Voting=/Thu 00:00/720,300,60");
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private BrowserPush Push => new(_store, _push, _clock);

    private ChannelPreferences Preferences => new(_store, new GameNightQueries(_nights, _membership, _clock), new DemocracyMessages());

    private SendMessages Send => new(_store, new Links(), _people, new GameNightQueries(_nights, _membership, _clock), _membership, _clock, _store);

    private PersonId Member(string name)
    {
        var p = Person.CreateAccount(name, $"{name.ToLowerInvariant()}@example.test", new SignInIdentity("test", name), _clock.GetUtcNow()).Value!;
        _people.Add(p);
        _membership.Roles[p.Id] = RoleDto.Member;
        return p.Id;
    }

    private async Task<GameNightDto> Night()
    {
        var schedule = new ScheduleNights(_nights, _membership, new OpenNextNights(_nights, _membership, _clock), _clock);
        return (await schedule.CreateOneOffAsync(new OneOffNightRequest(new DateOnly(2026, 12, 22), new TimeOnly(19, 0), null, null, null, null), _organiser, Ct)).Value!;
    }

    [Fact]
    public async Task A_browser_subscribes_once_and_subscribing_again_renews_it()
    {
        var ann = Member("Ann");

        await Push.SubscribeAsync(ann, "https://push.example.test/abc", "key1", "auth1", Ct);
        var again = await Push.SubscribeAsync(ann, "https://push.example.test/abc", "key2", "auth2", Ct);

        Assert.Equal(1, again.Value!.Browsers);
        Assert.Equal("key2", Assert.Single(_store.Subscriptions).P256dh);
        Assert.Equal(_push.PublicKey, again.Value.PublicKey);
    }

    [Fact]
    public async Task A_subscription_without_a_secure_address_is_refused()
    {
        var r = await Push.SubscribeAsync(Member("Ann"), "http://push.example.test/abc", "key", "auth", Ct);

        Assert.False(r.IsSuccess);
        Assert.Empty(_store.Subscriptions);
    }

    [Fact]
    public async Task Unsubscribing_forgets_only_your_own_browser()
    {
        var ann = Member("Ann");
        var ben = Member("Ben");
        await Push.SubscribeAsync(ann, "https://push.example.test/ann", "k", "a", Ct);

        await Push.UnsubscribeAsync(ben, "https://push.example.test/ann", Ct);
        Assert.Single(_store.Subscriptions);

        await Push.UnsubscribeAsync(ann, "https://push.example.test/ann", Ct);
        Assert.Empty(_store.Subscriptions);
    }

    [Fact]
    public async Task Email_and_browser_are_chosen_separately_and_the_reminders_show_the_club_times()
    {
        var ann = Member("Ann");

        await Preferences.SetBrowserAsync(ann, nameof(MessageKind.VotingClosesSoon2), true, Ct);
        var view = (await Preferences.SetAsync(ann, nameof(MessageKind.VotingClosesSoon2), false, Ct)).Value!;

        var second = view.Single(v => v.Kind == nameof(MessageKind.VotingClosesSoon2));
        Assert.False(second.On);
        Assert.True(second.Browser);
        Assert.Equal("Voting closes soon · 2nd reminder", second.Label);
        Assert.Equal(["12 hours before the close", "5 hours before the close", "1 hour before the close"],
            view.Where(v => v.Kind.StartsWith("VotingClosesSoon", StringComparison.Ordinal)).Select(v => v.When));
    }

    [Fact]
    public async Task The_second_reminder_goes_to_the_browsers_of_those_who_ticked_it_and_by_email_to_the_rest()
    {
        var ann = Member("Ann");
        var ben = Member("Ben");
        await Preferences.SetBrowserAsync(ann, nameof(MessageKind.VotingClosesSoon2), true, Ct);
        await Preferences.SetAsync(ann, nameof(MessageKind.VotingClosesSoon2), false, Ct);
        await Push.SubscribeAsync(ann, "https://push.example.test/phone", "k1", "a1", Ct);
        await Push.SubscribeAsync(ann, "https://push.example.test/laptop", "k2", "a2", Ct);
        var night = await Night();
        var e = new PhaseClosingSoon(night.Id, "Voting", _clock.GetUtcNow().AddHours(5), Reminder: 2, MinutesBefore: 300);

        var handler = new TellMembersPhaseClosingSoon(Send, new DemocracyMessages());
        await handler.HandleAsync(e, Ct);
        await handler.HandleAsync(e, Ct);
        await new DeliverMessages(_store, new RecordingNotificationChannel(), _clock, _store, _push).DeliverAsync(10, Ct);

        Assert.All(_store.Messages, m => Assert.Equal(MessageKind.VotingClosesSoon2, m.Kind));
        var email = Assert.Single(_store.Messages, m => m.Channel == MessageChannel.Email);
        Assert.Equal(ben, email.PersonId);
        Assert.Equal(["https://push.example.test/laptop", "https://push.example.test/phone"], _push.Sent.Select(p => p.Endpoint).Order());
        Assert.All(_push.Sent, p => Assert.StartsWith("Voting closes", p.Title, StringComparison.Ordinal));
        Assert.All(_push.Sent, p => Assert.Equal("/club", p.Link));
    }

    [Fact]
    public async Task A_browser_the_push_service_has_forgotten_is_removed()
    {
        var ann = Member("Ann");
        await Preferences.SetBrowserAsync(ann, nameof(MessageKind.VotingOpen), true, Ct);
        await Push.SubscribeAsync(ann, "https://push.example.test/gone", "k", "a", Ct);
        var night = await Night();
        await new TellMembersPhaseOpened(Send, new DemocracyMessages()).HandleAsync(new PhaseOpened(night.Id, "Voting", null), Ct);
        _push.Gone = true;

        await new DeliverMessages(_store, new RecordingNotificationChannel(), _clock, _store, _push).DeliverAsync(10, Ct);

        Assert.Empty(_store.Subscriptions);
        Assert.Equal(MessageStatus.Failed, Assert.Single(_store.Messages, m => m.Channel == MessageChannel.Browser).Status);
    }

    internal sealed class FakePush : IBrowserPushSender
    {
        public List<PushMessage> Sent { get; } = [];
        public bool Gone { get; set; }
        public string? PublicKey => "BTestKey";

        public Task<PushOutcome> SendAsync(PushMessage message, CancellationToken ct)
        {
            if (Gone)
            {
                return Task.FromResult(PushOutcome.Gone);
            }

            Sent.Add(message);
            return Task.FromResult(PushOutcome.Sent);
        }
    }

    internal sealed class Links : IMessageLinks
    {
        public string HostCall() => "/host";
        public Task<string> ClubLinkAsync(GameNightId night, CancellationToken ct) => Task.FromResult("/club");
        public Task<string> TablesLinkAsync(GameNightId night, CancellationToken ct) => Task.FromResult("/tables");
        public Task<string> PlaceOnNightLinkAsync(GameNightId night, CancellationToken ct) => Task.FromResult("/place");
        public string Channels() => "/me/notifications";
    }

    internal sealed class Store : INotificationsRepository, IPushSubscriptions
    {
        private readonly List<ChannelPreference> _prefs = [];
        public List<Message> Messages { get; } = [];
        public List<PushSubscription> Subscriptions { get; } = [];
        public GameKnights.SharedKernel.Events.IOutbox Outbox { get; } = new ListOutbox();

        public Task<ChannelPreference?> GetPreferenceAsync(PersonId person, CancellationToken ct) => Task.FromResult(_prefs.FirstOrDefault(p => p.PersonId == person));
        public Task<IReadOnlyList<ChannelPreference>> GetPreferencesAsync(IReadOnlyCollection<PersonId> people, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<ChannelPreference>>(_prefs.Where(p => people.Contains(p.PersonId)).ToList());
        public void Add(ChannelPreference preference) => _prefs.Add(preference);
        public Task<bool> WasSentAsync(Guid eventId, PersonId person, CancellationToken ct) =>
            Task.FromResult(Messages.Any(m => m.EventId == eventId && m.PersonId == person && m.Channel == MessageChannel.Email));
        public void Add(Message message) => Messages.Add(message);
        public Task<IReadOnlyList<Message>> GetPendingAsync(int max, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<Message>>(Messages.Where(m => m.Status == MessageStatus.Pending).Take(max).ToList());

        public Task<IReadOnlyList<PushSubscription>> GetForAsync(PersonId person, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<PushSubscription>>(Subscriptions.Where(s => s.PersonId == person).ToList());
        public Task<PushSubscription?> GetAsync(Guid id, CancellationToken ct) => Task.FromResult(Subscriptions.FirstOrDefault(s => s.Id == id));
        public Task<PushSubscription?> GetByEndpointAsync(string endpoint, CancellationToken ct) => Task.FromResult(Subscriptions.FirstOrDefault(s => s.Endpoint == endpoint));
        public Task<bool> WasPushedAsync(Guid eventId, PersonId person, Guid subscription, CancellationToken ct) =>
            Task.FromResult(Messages.Any(m => m.EventId == eventId && m.PersonId == person && m.Channel == MessageChannel.Browser && m.Address == subscription.ToString()));
        public void Add(PushSubscription subscription) => Subscriptions.Add(subscription);
        public void Remove(PushSubscription subscription) => Subscriptions.Remove(subscription);
        public Task SaveAsync(CancellationToken ct) => Task.CompletedTask;
    }
}
