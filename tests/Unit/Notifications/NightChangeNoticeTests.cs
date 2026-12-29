using GameKnights.GameNights.Application;
using GameKnights.GameNights.Contracts;
using GameKnights.GameNights.Domain;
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
/// T072, FR-010: when a night is cancelled or moved, everyone registered with an email hears about it,
/// once, unless they turned that message off; the organiser gets a WhatsApp text to post; unskipping a
/// date brings back the night the skip cancelled.
/// </summary>
public class NightChangeNoticeTests
{
    private readonly InMemoryGameNights _nights = new();
    private readonly InMemoryPeople _people = new();
    private readonly FakeMembership _membership = new();
    private readonly ListNotifications _messages = new();
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero));
    private readonly PersonId _organiser = PersonId.New();
    private readonly ScheduleNights _schedule;
    private readonly SendMessages _send;

    public NightChangeNoticeTests()
    {
        _membership.Roles[_organiser] = RoleDto.Organiser;
        _membership.Settings = new ClubSettingsDto(
            "Club", "The Hall", new TimeOnly(23, 0), "Europe/London", 4, 6, 15,
            new BordaWeights(3, 2, 1, 0.5m), 3, 3, true);
        _schedule = new ScheduleNights(_nights, _membership, new OpenNextNights(_nights, _membership, _clock), _clock);
        _send = new SendMessages(_messages, new Links(), _people, new GameNightQueries(_nights, _membership, _clock), _membership, _clock);
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private PersonId Account(string name)
    {
        var p = Person.CreateAccount(name, $"{name.ToLowerInvariant()}@example.test", new SignInIdentity("test", name), _clock.GetUtcNow()).Value!;
        _people.Add(p);
        return p.Id;
    }

    private async Task<GameNightDto> NightWith(params PersonId[] registered)
    {
        var night = (await _schedule.CreateOneOffAsync(new OneOffNightRequest(new DateOnly(2026, 12, 22), new TimeOnly(19, 0), null, null, null, null), _organiser, Ct)).Value!;
        foreach (var p in registered)
        {
            _nights.All.Single().Register(p, Channel.OpenLink, _clock.GetUtcNow(), byOrganiser: false);
        }

        return night;
    }

    [Fact]
    public async Task Cancelling_emails_everyone_registered_once_and_gives_a_whatsapp_text()
    {
        var ann = Account("Ann");
        var ben = Account("Ben");
        var night = await NightWith(ann, ben);

        var cancelled = (await _schedule.CancelAsync(night.Id, _organiser, Ct)).Value!;
        var e = _nights.Events.Events.OfType<GameNightCancelled>().Single();
        var handler = new TellRegisteredNightCancelled(_send, new GameNightQueries(_nights, _membership, _clock));
        await handler.HandleAsync(e, Ct);
        await handler.HandleAsync(e, Ct);

        Assert.Equal(2, _messages.Queued.Count);
        Assert.All(_messages.Queued, m => Assert.Equal(MessageKind.NightCancelled, m.Kind));
        Assert.Contains("cancelled", _messages.Queued[0].Subject, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("is cancelled", cancelled.WhatsAppNotice);
    }

    [Fact]
    public async Task Moving_tells_registered_people_the_old_and_new_dates_unless_they_turned_it_off()
    {
        var ann = Account("Ann");
        var ben = Account("Ben");
        var off = ChannelPreference.Default(ben);
        off.Set(MessageKind.NightMoved, on: false);
        _messages.Add(off);
        var night = await NightWith(ann, ben);

        var moved = (await _schedule.MoveAsync(night.Id, new DateOnly(2026, 12, 23), _organiser, Ct)).Value!;
        await new TellRegisteredNightMoved(_send, new GameNightQueries(_nights, _membership, _clock))
            .HandleAsync(_nights.Events.Events.OfType<GameNightMoved>().Single(), Ct);

        var m = Assert.Single(_messages.Queued);
        Assert.Equal(ann, m.PersonId);
        Assert.Contains("Tuesday 22 December has moved to Wednesday 23 December", m.Body);
        Assert.Contains("has moved to Wed 23 Dec", moved.WhatsAppNotice);
    }

    [Fact]
    public async Task Unskipping_a_date_restores_the_night_the_skip_cancelled_with_its_registrations()
    {
        var series = (await _schedule.CreateSeriesAsync(
            new SeriesRequest("Monday meetup", DayOfWeek.Monday, 1, new TimeOnly(19, 0), new TimeOnly(23, 0), null, null, new DateOnly(2026, 12, 7), null, null),
            _organiser, Ct)).Value!;
        var ann = Account("Ann");
        var first = _nights.All.Single();
        first.Register(ann, Channel.OpenLink, _clock.GetUtcNow(), byOrganiser: false);

        await _schedule.SkipAsync(series.Id, new DateOnly(2026, 12, 7), null, _organiser, Ct);
        Assert.Equal(GameNightStatus.Cancelled, first.Status);

        await _schedule.UnskipAsync(series.Id, new DateOnly(2026, 12, 7), _organiser, Ct);

        Assert.Equal(GameNightStatus.Open, first.Status);
        Assert.Contains(first.Active, r => r.PersonId == ann);
        Assert.Single(_nights.Events.Events.OfType<GameNightRestored>());
    }

    /// <summary>#113, FR-008: a skipped date put back while games are being offered or picked gives its free places then; at any other time they are kept.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Unskipping_a_date_gives_its_free_places_to_the_people_waiting_in_order_while_a_phase_is_open(bool open)
    {
        var schedule = new ScheduleNights(_nights, _membership, new OpenNextNights(_nights, _membership, _clock), _clock, null, new Phases(open));
        var series = (await schedule.CreateSeriesAsync(
            new SeriesRequest("Monday meetup", DayOfWeek.Monday, 1, new TimeOnly(19, 0), new TimeOnly(23, 0), null, null, new DateOnly(2026, 12, 7), null, null),
            _organiser, Ct)).Value!;
        var (ann, ben, cat, dot) = (Account("Ann"), Account("Ben"), Account("Cat"), Account("Dot"));
        var night = _nights.All.Single();
        night.Edit(null, null, null, null, 1);
        night.Register(ann, Channel.SignedIn, _clock.GetUtcNow(), byOrganiser: false);
        foreach (var waiting in new[] { ben, cat, dot })
        {
            Assert.True(night.WaitForPlace(waiting, Channel.SignedIn, _clock.GetUtcNow()).IsSuccess);
        }

        // Room for two, kept while nothing was open; then the date is skipped, and nobody moves up on a cancelled night.
        night.Edit(null, null, null, null, 3);
        await schedule.SkipAsync(series.Id, new DateOnly(2026, 12, 7), null, _organiser, Ct);
        Assert.Equal([ben, cat, dot], night.WaitingList.Select(w => w.PersonId));

        await schedule.UnskipAsync(series.Id, new DateOnly(2026, 12, 7), _organiser, Ct);

        Assert.Equal(open ? [dot] : new[] { ben, cat, dot }, night.WaitingList.Select(w => w.PersonId));
        Assert.Equal(open ? [ann, ben, cat] : new[] { ann }, night.Active.Select(r => r.PersonId));
        Assert.Equal(open ? [ben, cat] : [], _nights.Events.Events.OfType<WaitingListChanged>().Where(e => e.Reason == WaitingListReason.GotPlace).Select(e => e.PersonId));
    }

    private sealed class Phases(bool open) : INightPhaseState
    {
        public Task<bool> IsAnyPhaseOpenAsync(GameNightId nightId, CancellationToken ct) => Task.FromResult(open);
    }

    [Fact]
    public async Task Unskipping_does_not_bring_back_a_night_cancelled_by_hand()
    {
        var series = (await _schedule.CreateSeriesAsync(
            new SeriesRequest("Monday meetup", DayOfWeek.Monday, 1, new TimeOnly(19, 0), new TimeOnly(23, 0), null, null, new DateOnly(2026, 12, 7), null, null),
            _organiser, Ct)).Value!;
        var first = _nights.All.Single();
        await _schedule.CancelAsync(first.Id, _organiser, Ct);

        await _schedule.UnskipAsync(series.Id, new DateOnly(2026, 12, 7), _organiser, Ct);

        Assert.Equal(GameNightStatus.Cancelled, first.Status);
        Assert.Empty(_nights.Events.Events.OfType<GameNightRestored>());
    }

    private sealed class Links : IMessageLinks
    {
        public string HostCall() => "/host";
        public Task<string> ClubLinkAsync(GameNightId night, CancellationToken ct) => Task.FromResult("/club");
        public Task<string> TablesLinkAsync(GameNightId night, CancellationToken ct) => Task.FromResult("/tables");
        public Task<string> PlaceOnNightLinkAsync(GameNightId night, CancellationToken ct) => Task.FromResult("/place");
        public string Channels() => "/me/channels";
    }

    private sealed class ListNotifications : INotificationsRepository
    {
        private readonly List<ChannelPreference> _prefs = [];
        public List<Message> Queued { get; } = [];
        public ListOutbox Events { get; } = new();
        public GameKnights.SharedKernel.Events.IOutbox Outbox => Events;

        public Task<ChannelPreference?> GetPreferenceAsync(PersonId person, CancellationToken ct) => Task.FromResult(_prefs.FirstOrDefault(p => p.PersonId == person));
        public Task<IReadOnlyList<ChannelPreference>> GetPreferencesAsync(IReadOnlyCollection<PersonId> people, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<ChannelPreference>>(_prefs.Where(p => people.Contains(p.PersonId)).ToList());
        public void Add(ChannelPreference preference) => _prefs.Add(preference);
        public Task<bool> WasSentAsync(Guid eventId, PersonId person, CancellationToken ct) => Task.FromResult(Queued.Any(m => m.EventId == eventId && m.PersonId == person));
        public void Add(Message message) => Queued.Add(message);
        public Task<IReadOnlyList<Message>> GetPendingAsync(int max, CancellationToken ct) => Task.FromResult<IReadOnlyList<Message>>(Queued.Take(max).ToList());
        public Task SaveAsync(CancellationToken ct) => Task.CompletedTask;
    }
}
