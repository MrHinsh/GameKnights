using GameKnights.Membership.Application;
using GameKnights.Membership.Contracts;
using GameKnights.Membership.Domain;
using GameKnights.People.Domain;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;
using GameKnights.Tests.Fakes;
using Microsoft.Extensions.Time.Testing;

namespace GameKnights.Tests.Unit.Membership;

/// <summary>
/// FR-054a, T227 (board 30): a system admin adds a member with an account as a system admin, or removes one;
/// the club always keeps one; name-only members and people outside the club can't be one; each change is audited.
/// </summary>
public class ManageSystemAdminsTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 18, 0, 0, TimeSpan.Zero);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private readonly InMemoryPeople people = new();
    private readonly Store store = new();

    private ManageSystemAdmins Admins => new(store, people, new FakeTimeProvider(Now));

    private PersonId Member(string name, bool account = true, bool admin = false)
    {
        var p = account
            ? Person.CreateAccount(name, $"{name.ToLowerInvariant()}@example.com", new SignInIdentity("test", name), Now).Value!
            : Person.CreateNameOnly(name, Now).Value!;
        people.Add(p);
        var m = ClubMembership.Join(p.Id, Role.Member, Now);
        if (admin)
        {
            m.MakeSystemAdmin();
        }

        store.Members[p.Id] = m;
        return p.Id;
    }

    [Fact]
    public async Task A_system_admin_adds_a_member_with_an_account_and_removes_them_again_each_change_audited()
    {
        var alex = Member("Alex", admin: true);
        var dana = Member("Dana");

        Assert.Equal([alex, dana], (await Admins.AddAsync(dana, alex, Ct)).Value!.OrderBy(p => p == dana));
        Assert.Equal([alex], (await Admins.RemoveAsync(dana, alex, Ct)).Value);
        Assert.Equal([true, false], store.Events.OfType<SystemAdminChanged>().Select(e => e.IsSystemAdmin));
        Assert.All(store.Events.OfType<SystemAdminChanged>(), e => Assert.Equal(alex, e.Actor));
    }

    [Fact]
    public async Task The_last_system_admin_stays()
    {
        var alex = Member("Alex", admin: true);

        Assert.Equal("system-admins-last", (await Admins.RemoveAsync(alex, alex, Ct)).Refusal!.Code);
        Assert.True(store.Members[alex].IsSystemAdmin);
    }

    [Fact]
    public async Task Name_only_members_and_people_outside_the_club_cannot_be_system_admins()
    {
        var alex = Member("Alex", admin: true);
        var harper = Member("Harper", account: false);

        Assert.Equal("system-admin-needs-account", (await Admins.AddAsync(harper, alex, Ct)).Refusal!.Code);
        Assert.Equal("not-a-member", (await Admins.AddAsync(PersonId.New(), alex, Ct)).Refusal!.Code);
    }

    [Fact]
    public async Task Only_a_system_admin_may_see_or_change_them()
    {
        Member("Alex", admin: true);
        var blair = Member("Blair");

        Assert.Equal("not-system-admin", (await Admins.ListAsync(blair, Ct)).Refusal!.Code);
        Assert.Equal("not-system-admin", (await Admins.AddAsync(blair, blair, Ct)).Refusal!.Code);
    }

    private sealed class Store : ISystemAdminStore, IOutbox
    {
        public Dictionary<PersonId, ClubMembership> Members { get; } = [];
        public List<IDomainEvent> Events { get; } = [];

        public Task<IReadOnlyList<ClubMembership>> GetSystemAdminsAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<ClubMembership>>([.. Members.Values.Where(m => m.IsSystemAdmin)]);

        public Task<ClubMembership?> GetMembershipAsync(PersonId person, CancellationToken ct) =>
            Task.FromResult(Members.GetValueOrDefault(person));

        public IOutbox Outbox => this;

        public void Add(IDomainEvent domainEvent) => Events.Add(domainEvent);

        public Task SaveAsync(CancellationToken ct) => Task.CompletedTask;
    }
}
