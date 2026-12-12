using GameKnights.People.Application;
using GameKnights.People.Contracts;
using GameKnights.People.Domain;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;
using GameKnights.Tests.Fakes;
using Microsoft.Extensions.Time.Testing;

namespace GameKnights.Tests.Unit.People;

/// <summary>The club import sets a member's BGG username as My account does: the same event, so a sync is queued; one already set is kept.</summary>
public class ImportBggUsernamesTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 12, 10, 0, 0, TimeSpan.Zero);

    private static (InMemoryPeople People, ImportBggUsernames Import, Person Member) Setup()
    {
        var people = new InMemoryPeople();
        var member = Person.CreateNameOnly("Wren Oddlebury", Now).Value!;
        people.Add(member);
        return (people, new ImportBggUsernames(people, new FakeTimeProvider(Now)), member);
    }

    [Fact]
    public async Task A_member_without_one_gets_the_username_and_the_change_event_from_the_import()
    {
        var (people, import, member) = Setup();
        var organiser = PersonId.New();

        var set = await import.ImportAsync(member.Id, "wren_plays", organiser, false, TestContext.Current.CancellationToken);

        Assert.True(set.IsSuccess);
        Assert.True(set.Value);
        Assert.Equal("wren_plays", member.BggUsername);
        var e = Assert.IsType<BggUsernameChanged>(Assert.Single(people.Events.Events));
        Assert.Equal((member.Id, (string?)null, "wren_plays", (PersonId?)organiser, Channel.Import), (e.PersonId, e.From, e.To, e.Actor, e.Channel));
        Assert.True(await import.HasBggUsernameAsync(member.Id, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task A_member_who_has_one_keeps_it_and_nothing_is_raised()
    {
        var (people, import, member) = Setup();
        member.SetBggUsername("own_choice");

        var set = await import.ImportAsync(member.Id, "from_the_file", PersonId.New(), false, TestContext.Current.CancellationToken);

        Assert.True(set.IsSuccess);
        Assert.False(set.Value);
        Assert.Equal("own_choice", member.BggUsername);
        Assert.Empty(people.Events.Events);
    }

    [Fact]
    public async Task A_username_BGG_would_not_accept_is_refused_and_nothing_changes()
    {
        var (people, import, member) = Setup();

        var set = await import.ImportAsync(member.Id, "no/slashes", PersonId.New(), false, TestContext.Current.CancellationToken);

        Assert.False(set.IsSuccess);
        Assert.Null(member.BggUsername);
        Assert.Empty(people.Events.Events);
    }

    [Fact]
    public async Task A_dry_run_says_what_would_happen_and_changes_nothing()
    {
        var (people, import, member) = Setup();

        Assert.True((await import.ImportAsync(member.Id, "wren_plays", PersonId.New(), true, TestContext.Current.CancellationToken)).Value);
        Assert.False((await import.ImportAsync(member.Id, "no/slashes", PersonId.New(), true, TestContext.Current.CancellationToken)).IsSuccess);
        Assert.Null(member.BggUsername);
        Assert.Empty(people.Events.Events);
    }

    [Fact]
    public async Task Someone_not_in_the_club_is_refused()
    {
        var (_, import, _) = Setup();

        Assert.False((await import.ImportAsync(PersonId.New(), "anyone", PersonId.New(), false, TestContext.Current.CancellationToken)).IsSuccess);
    }
}
