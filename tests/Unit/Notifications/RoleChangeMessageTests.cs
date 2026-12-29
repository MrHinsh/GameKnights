using GameKnights.Membership.Contracts;
using GameKnights.Notifications.Application;
using GameKnights.Notifications.Contracts;
using GameKnights.Notifications.Domain;
using GameKnights.People.Domain;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;
using GameKnights.Tests.Fakes;

namespace GameKnights.Tests.Unit.Notifications;

/// <summary>
/// FR-042 (T156): the person another organiser makes an organiser, or steps down, gets an email saying so,
/// once, unless they turned it off; nobody is emailed about a change they made themselves.
/// </summary>
public class RoleChangeMessageTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 18, 0, 0, TimeSpan.Zero);
    private readonly InMemoryPeople _people = new();
    private readonly FakeMembership _membership = new()
    {
        Settings = new ClubSettingsDto(
            "Dice Club", "The Hall", new TimeOnly(23, 0), "Europe/London", 4, 6, 15,
            new BordaWeights(3, 2, 1, 0.5m), 3, 3, true),
    };
    private readonly Queue _messages = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private PersonId Account(string name)
    {
        var p = Person.CreateAccount(name, $"{name.ToLowerInvariant()}@example.test", new SignInIdentity("test", name), Now).Value!;
        _people.Add(p);
        return p.Id;
    }

    private TellPersonRoleChanged Handler() => new(_messages, _people, _membership, new Links(), TimeProvider.System);

    [Fact]
    public async Task A_member_made_an_organiser_is_told_by_name()
    {
        var ann = Account("Ann");
        var sam = Account("Sam");

        await Handler().HandleAsync(new RoleChanged(sam, RoleDto.Organiser, ann, RoleDto.Member), Ct);

        var m = Assert.Single(_messages.Queued);
        Assert.Equal(sam, m.PersonId);
        Assert.Equal(MessageKind.RoleChanged, m.Kind);
        Assert.Equal("sam@example.test", m.Address);
        Assert.Equal("You're now an organiser of Dice Club", m.Subject);
        Assert.Contains("Ann has made you an organiser", m.Body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_email_goes_to_the_notifications_email_and_with_none_no_email_is_sent()
    {
        var ann = Account("Ann");
        var sam = Account("Sam");
        var kim = Account("Kim");
        _people.All.Single(p => p.Id == sam).SetNotificationsEmail("sam.games@example.net");
        _people.All.Single(p => p.Id == kim).SetNotificationsEmail(null);

        await Handler().HandleAsync(new RoleChanged(sam, RoleDto.Organiser, ann, RoleDto.Member), Ct);
        await Handler().HandleAsync(new RoleChanged(kim, RoleDto.Organiser, ann, RoleDto.Member), Ct);

        var m = Assert.Single(_messages.Queued);
        Assert.Equal("sam.games@example.net", m.Address);
    }

    [Fact]
    public async Task An_organiser_stepped_down_by_someone_else_is_told()
    {
        var ann = Account("Ann");
        var sam = Account("Sam");

        await Handler().HandleAsync(new RoleChanged(sam, RoleDto.Member, ann, RoleDto.Organiser), Ct);

        Assert.Equal("You're no longer an organiser of Dice Club", Assert.Single(_messages.Queued).Subject);
    }

    [Fact]
    public async Task Stepping_yourself_down_sends_nothing()
    {
        var sam = Account("Sam");

        await Handler().HandleAsync(new RoleChanged(sam, RoleDto.Member, sam, RoleDto.Organiser), Ct);

        Assert.Empty(_messages.Queued);
    }

    [Fact]
    public async Task The_same_event_twice_sends_one_email()
    {
        var ann = Account("Ann");
        var sam = Account("Sam");
        var e = new RoleChanged(sam, RoleDto.Organiser, ann, RoleDto.Member);

        await Handler().HandleAsync(e, Ct);
        await Handler().HandleAsync(e, Ct);

        Assert.Single(_messages.Queued);
    }

    [Fact]
    public async Task Someone_who_turned_these_emails_off_gets_none()
    {
        var ann = Account("Ann");
        var sam = Account("Sam");
        await new ChannelPreferences(_messages).SetAsync(sam, nameof(MessageKind.RoleChanged), false, Ct);

        await Handler().HandleAsync(new RoleChanged(sam, RoleDto.Organiser, ann, RoleDto.Member), Ct);

        Assert.Empty(_messages.Queued);
    }

    private sealed class Links : IMessageLinks
    {
        public string HostCall() => "https://club.test/host-call";
        public Task<string> ClubLinkAsync(GameNightId night, CancellationToken ct) => Task.FromResult("https://club.test/n/x");
        public Task<string> TablesLinkAsync(GameNightId night, CancellationToken ct) => Task.FromResult("https://club.test/n/x");
        public Task<string> PlaceOnNightLinkAsync(GameNightId night, CancellationToken ct) => Task.FromResult("https://club.test/n/x");
        public string Channels() => "https://club.test/me/channels";
    }

    private sealed class Queue : INotificationsRepository
    {
        private readonly List<ChannelPreference> _prefs = [];
        public List<Message> Queued { get; } = [];
        public ListOutbox Events { get; } = new();
        public IOutbox Outbox => Events;

        public Task<ChannelPreference?> GetPreferenceAsync(PersonId person, CancellationToken ct) => Task.FromResult(_prefs.FirstOrDefault(p => p.PersonId == person));
        public Task<IReadOnlyList<ChannelPreference>> GetPreferencesAsync(IReadOnlyCollection<PersonId> people, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<ChannelPreference>>(_prefs.Where(p => people.Contains(p.PersonId)).ToList());
        public void Add(ChannelPreference preference) => _prefs.Add(preference);
        public Task<bool> WasSentAsync(Guid eventId, PersonId person, CancellationToken ct) => Task.FromResult(Queued.Any(m => m.EventId == eventId && m.PersonId == person));
        public void Add(Message message) => Queued.Add(message);
        public Task<IReadOnlyList<Message>> GetPendingAsync(int max, CancellationToken ct) => Task.FromResult<IReadOnlyList<Message>>(Queued);
        public Task SaveAsync(CancellationToken ct) => Task.CompletedTask;
    }
}
