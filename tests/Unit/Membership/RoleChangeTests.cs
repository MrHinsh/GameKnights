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
/// FR-042: an active organiser makes a member with an account an organiser, or steps an organiser
/// (themself included) down. The club never has no organiser and, once it has two, keeps at least two.
/// </summary>
public class RoleChangeTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 18, 0, 0, TimeSpan.Zero);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private readonly InMemoryPeople people = new();
    private readonly InMemoryMemberships club = new();
    private readonly ChangeRole change;

    public RoleChangeTests() => change = new ChangeRole(club, people, new FakeTimeProvider(Now));

    private PersonId Account(string name, Role role)
    {
        var p = Person.CreateAccount(name, $"{name.ToLowerInvariant()}@example.com", new SignInIdentity("test", name), Now).Value!;
        people.Add(p);
        club.Add(ClubMembership.Join(p.Id, role, Now));
        return p.Id;
    }

    private PersonId NameOnly(string name)
    {
        var p = Person.CreateNameOnly(name, Now).Value!;
        people.Add(p);
        club.Add(ClubMembership.Join(p.Id, Role.Member, Now));
        return p.Id;
    }

    [Fact]
    public async Task An_organiser_makes_a_member_with_an_account_an_organiser_and_it_is_audited()
    {
        var alex = Account("Alex", Role.Organiser);
        var sam = Account("Sam", Role.Member);

        var done = await change.ChangeAsync(sam, RoleDto.Organiser, alex, Ct);

        Assert.True(done.IsSuccess);
        Assert.Equal(Role.Organiser, club.All.Single(m => m.PersonId == sam).Role);
        var e = Assert.IsType<RoleChanged>(Assert.Single(club.Events.Events));
        Assert.Equal((alex, sam.ToString(), "Member", "Organiser", Now), (e.Actor!.Value, e.Subject, e.Before, e.After, e.OccurredAt));
    }

    [Fact]
    public async Task While_only_one_organiser_exists_promotion_is_allowed_and_the_last_one_cannot_step_down()
    {
        var alex = Account("Alex", Role.Organiser);
        var sam = Account("Sam", Role.Member);

        var stepDown = await change.ChangeAsync(alex, RoleDto.Member, alex, Ct);
        Assert.Equal("organisers-last", stepDown.Refusal?.Code);

        Assert.True((await change.ChangeAsync(sam, RoleDto.Organiser, alex, Ct)).IsSuccess);
    }

    [Fact]
    public async Task With_two_organisers_neither_can_step_down()
    {
        var alex = Account("Alex", Role.Organiser);
        var blair = Account("Blair", Role.Organiser);

        Assert.Equal("organisers-minimum", (await change.ChangeAsync(blair, RoleDto.Member, alex, Ct)).Refusal?.Code);
        Assert.Equal("organisers-minimum", (await change.ChangeAsync(alex, RoleDto.Member, alex, Ct)).Refusal?.Code);
        Assert.Empty(club.Events.Events);
    }

    [Fact]
    public async Task With_three_organisers_one_steps_down_themself()
    {
        var alex = Account("Alex", Role.Organiser);
        Account("Blair", Role.Organiser);
        Account("Cass", Role.Organiser);

        var done = await change.ChangeAsync(alex, RoleDto.Member, alex, Ct);

        Assert.True(done.IsSuccess);
        Assert.Equal(Role.Member, club.All.Single(m => m.PersonId == alex).Role);
        var e = Assert.IsType<RoleChanged>(Assert.Single(club.Events.Events));
        Assert.Equal(("Organiser", "Member"), (e.Before, e.After));
    }

    [Fact]
    public async Task A_name_only_member_cannot_be_made_an_organiser()
    {
        var alex = Account("Alex", Role.Organiser);
        var mo = NameOnly("Mo");

        var refused = await change.ChangeAsync(mo, RoleDto.Organiser, alex, Ct);

        Assert.Equal("organiser-needs-account", refused.Refusal?.Code);
        Assert.Equal(Role.Member, club.All.Single(m => m.PersonId == mo).Role);
    }

    [Fact]
    public async Task Only_an_active_organiser_changes_roles()
    {
        Account("Alex", Role.Organiser);
        var sam = Account("Sam", Role.Member);
        var kit = Account("Kit", Role.Member);

        Assert.Equal("organisers-only", (await change.ChangeAsync(kit, RoleDto.Organiser, sam, Ct)).Refusal?.Code);
        Assert.Equal("organisers-only", (await change.ChangeAsync(sam, RoleDto.Organiser, sam, Ct)).Refusal?.Code);
        Assert.Empty(club.Events.Events);
    }
}

/// <summary>Memberships and the club's settings held in memory for the role and club link rules.</summary>
internal sealed class InMemoryMemberships : IMembershipRepository
{
    public List<ClubMembership> All { get; } = [];
    public ListOutbox Events { get; } = new();
    public IOutbox Outbox => Events;

    public ClubSettings Settings { get; } = new();
    public Task<ClubSettings> GetSettingsAsync(CancellationToken ct) => Task.FromResult(Settings);
    public Task<ClubMembership?> GetMembershipAsync(PersonId person, CancellationToken ct) => Task.FromResult(All.FirstOrDefault(m => m.PersonId == person));
    public Task<IReadOnlyList<ClubMembership>> GetMembershipsAsync(IReadOnlyCollection<PersonId> people, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<ClubMembership>>(All.Where(m => people.Contains(m.PersonId)).ToList());
    public Task<IReadOnlyList<ClubMembership>> GetActiveOrganisersAsync(CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<ClubMembership>>(All.Where(m => m is { Role: Role.Organiser }).ToList());
    public Task<int> CountSystemAdminsAsync(CancellationToken ct) => Task.FromResult(All.Count(m => m.IsSystemAdmin));
    public Task<IReadOnlyList<ClubMembership>> GetNewcomerMarkedAsync(CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<ClubMembership>>(All.Where(m => m.NewcomerMark is not null).ToList());
    public void Add(ClubMembership membership) => All.Add(membership);
    public void Remove(ClubMembership membership) => All.Remove(membership);
    public void AddAudit(AuditEntry entry) { }
    public Task<bool> AuditExistsAsync(Guid eventId, CancellationToken ct) => Task.FromResult(false);
    public Task<IReadOnlyList<AuditEntry>> GetAuditAsync(int take, CancellationToken ct) => Task.FromResult<IReadOnlyList<AuditEntry>>([]);
    public Task<(IReadOnlyList<AuditEntry> Entries, int Total)> FindAuditAsync(AuditFilter filter, CancellationToken ct) =>
        Task.FromResult<(IReadOnlyList<AuditEntry>, int)>(([], 0));
    public Task<IReadOnlyCollection<string>> FindAuditIdsAsync(AuditFilter filter, CancellationToken ct) => Task.FromResult<IReadOnlyCollection<string>>([]);
    public Task<IReadOnlyList<string>> GetAuditActionsAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<string>>([]);
    public Task SaveAsync(CancellationToken ct) => Task.CompletedTask;
}
