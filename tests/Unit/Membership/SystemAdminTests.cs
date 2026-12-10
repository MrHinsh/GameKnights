using GameKnights.Membership.Application;
using GameKnights.Membership.Contracts;
using GameKnights.Membership.Domain;
using GameKnights.People.Domain;
using GameKnights.SharedKernel;
using GameKnights.Tests.Fakes;
using Microsoft.Extensions.Time.Testing;

namespace GameKnights.Tests.Unit.Membership;

/// <summary>
/// FR-050, T212 (NM-1): whoever runs first run is the club's system admin; nobody else is, organisers
/// included. A system admin chooses the theme (FR-051) even when not an organiser; other settings stay
/// with organisers. NM-23: the teach allowance is empty until the organiser sets it.
/// </summary>
public class SystemAdminTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 18, 0, 0, TimeSpan.Zero);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private readonly InMemoryPeople people = new();
    private readonly InMemoryMemberships club = new();

    private PersonId Account(string name)
    {
        var p = Person.CreateAccount(name, $"{name.ToLowerInvariant()}@example.com", new SignInIdentity("test", name), Now).Value!;
        people.Add(p);
        return p.Id;
    }

    [Fact]
    public async Task First_run_makes_its_person_the_system_admin_and_nobody_else()
    {
        var alex = Account("Alex");
        var blair = Account("Blair");
        var clock = new FakeTimeProvider(Now);

        Assert.True((await new SetUpTheClub(club, clock).SetUpAsync(alex, new ClubSettingsChange(), Ct)).IsSuccess);
        await new JoinTheClub(club, clock).JoinAsync(blair, Ct);
        Assert.True((await new ChangeRole(club, people, clock).ChangeAsync(blair, RoleDto.Organiser, alex, Ct)).IsSuccess);

        var queries = new MembershipQueries(club);
        Assert.True(await queries.IsSystemAdminAsync(alex, Ct));
        Assert.False(await queries.IsSystemAdminAsync(blair, Ct));
        Assert.Equal(RoleDto.Organiser, await queries.GetRoleAsync(alex, Ct));
    }

    [Fact]
    public async Task A_system_admin_who_is_not_an_organiser_may_change_the_theme_only()
    {
        var sam = Account("Sam");
        var admin = ClubMembership.Join(sam, Role.Member, Now);
        admin.MakeSystemAdmin();
        club.Add(admin);
        var change = new ChangeClubSettings(club, new FakeTimeProvider(Now));

        Assert.True((await change.ChangeAsync(new ClubSettingsChange(Theme: ClubThemeDto.Ssbg), sam, Ct)).IsSuccess);
        var refused = await change.ChangeAsync(new ClubSettingsChange(Name: "Other", Theme: ClubThemeDto.Neutral), sam, Ct);
        Assert.Equal("organisers-only", refused.Refusal!.Code);
    }

    [Fact]
    public async Task A_member_who_is_not_a_system_admin_may_not_change_the_theme()
    {
        var sam = Account("Sam");
        club.Add(ClubMembership.Join(sam, Role.Member, Now));

        var refused = await new ChangeClubSettings(club, new FakeTimeProvider(Now)).ChangeAsync(new ClubSettingsChange(Theme: ClubThemeDto.Ssbg), sam, Ct);

        Assert.Equal("organisers-only", refused.Refusal!.Code);
    }

    [Fact]
    public async Task The_teach_allowance_is_empty_at_first_run_until_the_organiser_sets_it()
    {
        var alex = Account("Alex");
        var set = await new SetUpTheClub(club, new FakeTimeProvider(Now)).SetUpAsync(alex, new ClubSettingsChange(), Ct);

        Assert.Null(set.Value!.TeachAllowanceMinutes);
        var changed = await new ChangeClubSettings(club, new FakeTimeProvider(Now)).ChangeAsync(new ClubSettingsChange(TeachAllowanceMinutes: 20), alex, Ct);
        Assert.Equal(20, changed.Value!.TeachAllowanceMinutes);
    }
}
