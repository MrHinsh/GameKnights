using GameKnights.Notifications.Application;
using GameKnights.Notifications.Contracts;
using GameKnights.Notifications.Domain;
using GameKnights.People.Application;
using GameKnights.People.Contracts;
using GameKnights.People.Domain;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;
using GameKnights.Tests.Fakes;

namespace GameKnights.Tests.Unit.People;

/// <summary>
/// FR-027a: an organiser changes a member's settings for them, signed-in members included (display name and
/// which emails they get); each change is audited with the organiser as actor, by proxy.
/// </summary>
public class MemberSettingsTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 18, 0, 0, TimeSpan.Zero);
    private static readonly PersonId Organiser = PersonId.New();

    private static Person Account(string name) =>
        Person.CreateAccount(name, $"{name.ToLowerInvariant()}@example.com", new SignInIdentity("test", name), Now).Value!;

    [Fact]
    public async Task An_organiser_renames_a_signed_in_member_and_it_is_audited_as_theirs()
    {
        var people = new InMemoryPeople();
        var sam = Account("Sam");
        people.Add(sam);

        var renamed = await new RenameMember(people, TimeProvider.System).RenameAsync(sam.Id, "Sam B", Organiser, TestContext.Current.CancellationToken);

        Assert.True(renamed.IsSuccess);
        Assert.Equal("Sam B", sam.DisplayName);
        var e = Assert.IsType<MemberRenamed>(Assert.Single(people.Events.Events));
        Assert.Equal(Organiser, e.Actor);
        Assert.Equal(Channel.Proxy, e.Channel);
        Assert.Equal("MemberSettingsChanged", e.Action);
        Assert.Equal("name: Sam", e.Before);
        Assert.Equal("name: Sam B", e.After);
    }

    [Fact]
    public async Task A_name_someone_else_uses_is_refused_and_nothing_is_audited()
    {
        var people = new InMemoryPeople();
        var sam = Account("Sam");
        people.Add(sam);
        people.Add(Person.CreateNameOnly("Alex", Now).Value!);

        var renamed = await new RenameMember(people, TimeProvider.System).RenameAsync(sam.Id, "alex", Organiser, TestContext.Current.CancellationToken);

        Assert.False(renamed.IsSuccess);
        Assert.Equal("name-taken", renamed.Refusal!.Code);
        Assert.Equal("Sam", sam.DisplayName);
        Assert.Empty(people.Events.Events);
    }

    [Fact]
    public async Task The_same_name_again_changes_nothing_and_is_not_audited()
    {
        var people = new InMemoryPeople();
        var sam = Account("Sam");
        people.Add(sam);

        var renamed = await new RenameMember(people, TimeProvider.System).RenameAsync(sam.Id, " Sam ", Organiser, TestContext.Current.CancellationToken);

        Assert.True(renamed.IsSuccess);
        Assert.Empty(people.Events.Events);
    }

    [Fact]
    public async Task An_organiser_turns_off_a_members_email_and_it_is_audited_as_theirs()
    {
        var repo = new Notifications();
        var preferences = new ChannelPreferences(repo, selection: new GameKnights.Tests.Unit.Notifications.DemocracyMessages());
        var member = PersonId.New();

        var set = await new SetMemberEmails(preferences, repo, TimeProvider.System)
            .SetForAsync(member, nameof(MessageKind.VotingOpen), false, Organiser, TestContext.Current.CancellationToken);

        Assert.True(set.IsSuccess);
        Assert.False(set.Value!.Single(s => s.Kind == nameof(MessageKind.VotingOpen)).On);
        var e = Assert.IsType<MemberEmailChanged>(Assert.Single(repo.Events.Events));
        Assert.Equal(member, e.PersonId);
        Assert.Equal(Organiser, e.Actor);
        Assert.Equal(Channel.Proxy, e.Channel);
        Assert.Equal("VotingOpen: off", e.After);
    }

    [Fact]
    public async Task Setting_an_email_to_what_it_already_is_is_not_audited()
    {
        var repo = new Notifications();
        var set = await new SetMemberEmails(new ChannelPreferences(repo), repo, TimeProvider.System)
            .SetForAsync(PersonId.New(), nameof(MessageKind.VotingOpen), true, Organiser, TestContext.Current.CancellationToken);

        Assert.True(set.IsSuccess);
        Assert.Empty(repo.Events.Events);
    }

    [Fact]
    public async Task An_unknown_email_kind_is_refused_and_not_audited()
    {
        var repo = new Notifications();
        var set = await new SetMemberEmails(new ChannelPreferences(repo), repo, TimeProvider.System)
            .SetForAsync(PersonId.New(), "NoSuchKind", false, Organiser, TestContext.Current.CancellationToken);

        Assert.False(set.IsSuccess);
        Assert.Empty(repo.Events.Events);
    }

    private sealed class Notifications : INotificationsRepository
    {
        private readonly List<ChannelPreference> _prefs = [];
        public ListOutbox Events { get; } = new();
        public IOutbox Outbox => Events;

        public Task<ChannelPreference?> GetPreferenceAsync(PersonId person, CancellationToken ct) => Task.FromResult(_prefs.FirstOrDefault(p => p.PersonId == person));
        public Task<IReadOnlyList<ChannelPreference>> GetPreferencesAsync(IReadOnlyCollection<PersonId> people, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<ChannelPreference>>(_prefs.Where(p => people.Contains(p.PersonId)).ToList());
        public void Add(ChannelPreference preference) => _prefs.Add(preference);
        public Task<bool> WasSentAsync(Guid eventId, PersonId person, CancellationToken ct) => Task.FromResult(false);
        public void Add(Message message) { }
        public Task<IReadOnlyList<Message>> GetPendingAsync(int max, CancellationToken ct) => Task.FromResult<IReadOnlyList<Message>>([]);
        public Task SaveAsync(CancellationToken ct) => Task.CompletedTask;
    }
}
