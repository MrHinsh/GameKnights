using GameKnights.GameNights.Application;
using GameKnights.GameNights.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.Notifications.Application;
using GameKnights.Notifications.Contracts;
using GameKnights.Notifications.Domain;
using GameKnights.People.Domain;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;
using GameKnights.Tests.Fakes;
using Microsoft.Extensions.Time.Testing;

namespace GameKnights.Tests.Unit.Notifications;

/// <summary>
/// Someone waiting who gets a place hears at once (#113, User Story 4): the "you have a place" email goes where email is
/// set up, once, and a name-only member with no email gets nothing.
/// </summary>
public class PlaceOnNightTests
{
    private readonly InMemoryGameNights _nights = new();
    private readonly InMemoryPeople _people = new();
    private readonly FakeMembership _membership = new();
    private readonly Queue _messages = new();
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero));
    private readonly PersonId _organiser = PersonId.New();
    private readonly ScheduleNights _schedule;
    private readonly SendMessages _send;

    public PlaceOnNightTests()
    {
        _membership.Roles[_organiser] = RoleDto.Organiser;
        _membership.Settings = new ClubSettingsDto(
            "Club", "The Hall", new TimeOnly(23, 0), "Europe/London", 4, 6, 15,
            new BordaWeights(3, 2, 1, 0.5m), 3, 3, true);
        _schedule = new ScheduleNights(_nights, _membership, new OpenNextNights(_nights, _membership, _clock), _clock);
        _send = new SendMessages(_messages, new Links(), _people, new GameNightQueries(_nights, _membership, _clock), _membership, _clock);
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<GameNightDto> NightAsync() =>
        (await _schedule.CreateOneOffAsync(new OneOffNightRequest(new DateOnly(2026, 12, 22), new TimeOnly(19, 0), null, null, null, null), _organiser, Ct)).Value!;

    [Fact]
    public async Task Someone_waiting_with_an_email_hears_once_that_they_have_a_place()
    {
        var ann = Person.CreateAccount("Ann", "ann@example.test", new SignInIdentity("test", "ann"), _clock.GetUtcNow()).Value!;
        _people.Add(ann);
        var night = await NightAsync();
        var e = new WaitingListChanged(night.Id, ann.Id, WaitingListChange.Left, WaitingListReason.GotPlace, null, Channel.System);
        var handler = new TellPlaceOnNight(_send);

        await handler.HandleAsync(e, Ct);
        await handler.HandleAsync(e, Ct);

        var m = Assert.Single(_messages.Queued);
        Assert.Equal((MessageKind.PlaceOnNight, ann.Id, "/place"), (m.Kind, m.PersonId, m.Link));
        Assert.Contains("You have a place", m.Subject, StringComparison.Ordinal);
        Assert.Contains("a place came free", m.Body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Someone_waiting_with_no_email_gets_nothing()
    {
        var sam = Person.CreateNameOnly("Sam", _clock.GetUtcNow()).Value!;
        _people.Add(sam);
        var night = await NightAsync();

        await new TellPlaceOnNight(_send).HandleAsync(new WaitingListChanged(night.Id, sam.Id, WaitingListChange.Left, WaitingListReason.GotPlace, null, Channel.System), Ct);

        Assert.Empty(_messages.Queued);
    }

    /// <summary>
    /// Its own row on Notifications (approved board, design request 9): each channel turned off there stops that one only.
    /// </summary>
    [Theory]
    [InlineData(true, true)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(false, false)]
    public async Task Turning_You_have_a_place_off_by_email_or_in_the_browser_stops_that_channel(bool email, bool browser)
    {
        var ann = Person.CreateAccount("Ann", "ann@example.test", new SignInIdentity("test", "ann"), _clock.GetUtcNow()).Value!;
        _people.Add(ann);
        var store = new BrowserPushTests.Store();
        var queries = new GameNightQueries(_nights, _membership, _clock);
        var preferences = new ChannelPreferences(store, queries, new DemocracyMessages());
        await new BrowserPush(store, new BrowserPushTests.FakePush(), _clock).SubscribeAsync(ann.Id, "https://push.example.test/ann", "k", "a", Ct);
        // Both on first, then as the member leaves them.
        await preferences.SetBrowserAsync(ann.Id, nameof(MessageKind.PlaceOnNight), true, Ct);
        await preferences.SetAsync(ann.Id, nameof(MessageKind.PlaceOnNight), email, Ct);
        var rows = (await preferences.SetBrowserAsync(ann.Id, nameof(MessageKind.PlaceOnNight), browser, Ct)).Value!;

        var row = Assert.Single(rows, r => r.Kind == nameof(MessageKind.PlaceOnNight));
        Assert.Equal(("You have a place", email, browser), (row.Label, row.On, row.Browser));

        var night = await NightAsync();
        await new TellPlaceOnNight(new SendMessages(store, new Links(), _people, queries, _membership, _clock, store)).HandleAsync(new WaitingListChanged(night.Id, ann.Id, WaitingListChange.Left, WaitingListReason.GotPlace, null, Channel.System), Ct);

        Assert.Equal(email, store.Messages.Any(m => m.Channel == MessageChannel.Email));
        Assert.Equal(browser, store.Messages.Any(m => m.Channel == MessageChannel.Browser));
    }

    /// <summary>Nobody is told when someone joins the list, leaves it or is taken off it: not them, and not anyone else, by email or in the browser.</summary>
    [Theory]
    [InlineData(WaitingListChange.Joined, null)]
    [InlineData(WaitingListChange.Left, WaitingListReason.Stopped)]
    [InlineData(WaitingListChange.Left, WaitingListReason.TakenOff)]
    public async Task Nobody_is_told_when_someone_joins_or_leaves_the_list(WaitingListChange change, WaitingListReason? reason)
    {
        var store = new BrowserPushTests.Store();
        var queries = new GameNightQueries(_nights, _membership, _clock);
        var preferences = new ChannelPreferences(store, queries, new DemocracyMessages());
        var people = new List<PersonId>();
        foreach (var name in new[] { "Ann", "Ben" })
        {
            var person = Person.CreateAccount(name, $"{name}@example.test", new SignInIdentity("test", name), _clock.GetUtcNow()).Value!;
            _people.Add(person);
            await new BrowserPush(store, new BrowserPushTests.FakePush(), _clock).SubscribeAsync(person.Id, $"https://push.example.test/{name}", "k", "a", Ct);
            await preferences.SetBrowserAsync(person.Id, nameof(MessageKind.PlaceOnNight), true, Ct);
            people.Add(person.Id);
        }

        var night = await NightAsync();
        var handler = new TellPlaceOnNight(new SendMessages(store, new Links(), _people, queries, _membership, _clock, store));
        await handler.HandleAsync(new WaitingListChanged(night.Id, people[0], change, reason, null, Channel.OpenLink), Ct);
        Assert.Empty(store.Messages);

        // The same person with both on is told once they get a place, so it was the change that said nothing.
        await handler.HandleAsync(new WaitingListChanged(night.Id, people[0], WaitingListChange.Left, WaitingListReason.GotPlace, null, Channel.System), Ct);
        Assert.Equal([MessageChannel.Browser, MessageChannel.Email], store.Messages.Select(m => m.Channel).OrderBy(c => c.ToString()));
        Assert.All(store.Messages, m => Assert.Equal(people[0], m.PersonId));
    }

    private sealed class Links : IMessageLinks
    {
        public string HostCall() => "/host";
        public Task<string> ClubLinkAsync(GameNightId night, CancellationToken ct) => Task.FromResult("/club");
        public Task<string> TablesLinkAsync(GameNightId night, CancellationToken ct) => Task.FromResult("/tables");
        public Task<string> PlaceOnNightLinkAsync(GameNightId night, CancellationToken ct) => Task.FromResult("/place");
        public string Channels() => "/me/channels";
    }

    private sealed class Queue : INotificationsRepository
    {
        public List<Message> Queued { get; } = [];
        public ListOutbox Events { get; } = new();
        public IOutbox Outbox => Events;

        public Task<ChannelPreference?> GetPreferenceAsync(PersonId person, CancellationToken ct) => Task.FromResult<ChannelPreference?>(null);
        public Task<IReadOnlyList<ChannelPreference>> GetPreferencesAsync(IReadOnlyCollection<PersonId> people, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<ChannelPreference>>([]);
        public void Add(ChannelPreference preference) { }
        public Task<bool> WasSentAsync(Guid eventId, PersonId person, CancellationToken ct) => Task.FromResult(Queued.Any(m => m.EventId == eventId && m.PersonId == person));
        public void Add(Message message) => Queued.Add(message);
        public Task<IReadOnlyList<Message>> GetPendingAsync(int max, CancellationToken ct) => Task.FromResult<IReadOnlyList<Message>>(Queued.Take(max).ToList());
        public Task SaveAsync(CancellationToken ct) => Task.CompletedTask;
    }
}
