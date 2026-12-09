using GameKnights.Membership.Application.Joining;
using GameKnights.Membership.Contracts;
using GameKnights.Membership.Domain;
using GameKnights.People.Domain;
using GameKnights.SharedKernel;
using GameKnights.Tests.Fakes;
using Microsoft.Extensions.Time.Testing;

namespace GameKnights.Tests.Unit.Membership;

/// <summary>
/// FR-001: the club has one link. It stays the same until an organiser resets it; resetting makes the
/// old link stop working, and is audited.
/// </summary>
public class ClubLinkTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 18, 0, 0, TimeSpan.Zero);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private readonly InMemoryMemberships club = new();
    private readonly ClubLink link;

    public ClubLinkTests() => link = new ClubLink(new PlainClubLinks(), club, new NoJoin(), new FakeTimeProvider(Now));

    private PersonId Member(Role role)
    {
        var p = Person.CreateNameOnly(role.ToString(), Now).Value!;
        club.Add(ClubMembership.Join(p.Id, role, Now));
        return p.Id;
    }

    [Fact]
    public async Task The_link_stays_the_same_until_it_is_reset()
    {
        var organiser = Member(Role.Organiser);

        var first = (await link.GetAsync(organiser, Ct)).Value!;

        Assert.Equal(first, (await link.GetAsync(organiser, Ct)).Value);
        Assert.Equal(first, await link.GetTokenAsync(Ct));
        Assert.True(await link.IsCurrentAsync(first, Ct));
    }

    [Fact]
    public async Task Resetting_makes_the_old_link_stop_working_and_is_audited()
    {
        var organiser = Member(Role.Organiser);
        var old = (await link.GetAsync(organiser, Ct)).Value!;

        var fresh = await link.ResetAsync(organiser, Ct);

        Assert.True(fresh.IsSuccess);
        Assert.NotEqual(old, fresh.Value);
        Assert.False(await link.IsCurrentAsync(old, Ct));
        Assert.True(await link.IsCurrentAsync(fresh.Value!, Ct));
        Assert.Equal("invite-invalid", (await link.JoinAsync(old, Member(Role.Member), Ct)).Refusal?.Code);
        var e = Assert.IsType<ClubLinkReset>(Assert.Single(club.Events.Events));
        Assert.Equal((organiser, "1", "2"), (e.Actor!.Value, e.Before, e.After));
    }

    [Fact]
    public async Task A_tampered_link_is_refused() =>
        Assert.False(await link.IsCurrentAsync("not-a-link", Ct));

    [Fact]
    public async Task Only_organisers_see_or_reset_the_link()
    {
        var member = Member(Role.Member);

        Assert.Equal("organisers-only", (await link.GetAsync(member, Ct)).Refusal?.Code);
        Assert.Equal("organisers-only", (await link.ResetAsync(member, Ct)).Refusal?.Code);
        Assert.Empty(club.Events.Events);
    }

    private sealed class NoJoin : IJoinTheClub
    {
        public Task<Result<RoleDto>> JoinAsync(PersonId person, CancellationToken ct) => Task.FromResult(Result<RoleDto>.Ok(RoleDto.Member));
    }
}
