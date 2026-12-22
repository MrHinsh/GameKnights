using GameKnights.GameNights.Application;
using GameKnights.GameNights.Contracts;
using GameKnights.GameNights.Domain;
using GameKnights.People.Domain;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;
using GameKnights.Tests.Fakes;
using Microsoft.Extensions.Time.Testing;

namespace GameKnights.Tests.Unit.GameNights;

/// <summary>
/// FR-008 (#113, User Story 4, scenario 4a): the first person waiting moves up automatically only while voting is open. Once
/// voting has closed, a withdrawal moves nobody up and the people waiting stay on the list in order.
/// </summary>
public class GivePlacesTests
{
    private readonly InMemoryGameNights _nights = new();
    private readonly InMemoryPeople _people = new();
    private readonly FakeMembership _membership = new();
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 21, 12, 0, 0, TimeSpan.Zero));

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private PersonId NameOnly(string name)
    {
        var p = Person.CreateNameOnly(name, _clock.GetUtcNow()).Value!;
        _people.Add(p);
        return p.Id;
    }

    private (GameNight Night, PersonId Coming, PersonId First, PersonId Second) FullNight()
    {
        var coming = NameOnly("Ann");
        var first = NameOnly("Ben");
        var second = NameOnly("Cat");
        var night = GameNight.Schedule(new DateOnly(2026, 12, 31), new TimeOnly(18, 30), new TimeOnly(22, 30), "Hall", null, 1);
        night.Register(coming, Channel.OpenLink, _clock.GetUtcNow(), false);
        night.WaitForPlace(first, Channel.OpenLink, _clock.GetUtcNow());
        night.WaitForPlace(second, Channel.OpenLink, _clock.GetUtcNow());
        _nights.Add(night);
        return (night, coming, first, second);
    }

    [Fact]
    public async Task While_voting_is_open_a_withdrawal_moves_the_first_person_waiting_up()
    {
        var (night, coming, first, second) = FullNight();
        var register = new RegisterUseCase(_nights, _people, _membership, _clock, new Voting(open: true));

        Assert.True((await register.WithdrawAsync(night.Id, coming, null, Channel.OpenLink, Ct)).IsSuccess);

        Assert.True(night.IsRegistered(first));
        Assert.Equal([second], night.WaitingList.Select(r => r.PersonId).ToArray());
    }

    [Fact]
    public async Task Once_voting_has_closed_a_withdrawal_moves_nobody_up_and_the_people_waiting_stay_in_order()
    {
        var (night, coming, first, second) = FullNight();
        var register = new RegisterUseCase(_nights, _people, _membership, _clock, new Voting(open: false));

        Assert.True((await register.WithdrawAsync(night.Id, coming, null, Channel.OpenLink, Ct)).IsSuccess);

        Assert.False(night.IsRegistered(first));
        Assert.Empty(night.Active);
        Assert.Equal([first, second], night.WaitingList.Select(r => r.PersonId).ToArray());
        Assert.DoesNotContain(_nights.Events.Events.OfType<WaitingListChanged>(), e => e.Reason == WaitingListReason.GivenPlace);
    }

    [Fact]
    public async Task Someone_waiting_leaving_the_list_raises_no_registration_change_and_a_coming_person_withdrawing_does()
    {
        var (night, coming, first, second) = FullNight();
        var register = new RegisterUseCase(_nights, _people, _membership, _clock, new Voting(open: false));

        Assert.True((await register.WithdrawAsync(night.Id, second, null, Channel.OpenLink, Ct)).IsSuccess);
        Assert.Equal([first], night.WaitingList.Select(r => r.PersonId).ToArray());
        Assert.Empty(_nights.Events.Events.OfType<RegistrationChanged>());

        Assert.True((await register.WithdrawAsync(night.Id, coming, null, Channel.OpenLink, Ct)).IsSuccess);
        var changed = Assert.Single(_nights.Events.Events.OfType<RegistrationChanged>());
        Assert.Equal(coming, changed.PersonId);
        Assert.False(changed.Registered);
    }

    /// <summary>Who joined, left or was taken off the waiting list, who did it and how: one record for each change, saved with it.</summary>
    [Theory]
    [InlineData("themself, by the club link", Channel.OpenLink, "joined the waiting list", "left the waiting list")]
    [InlineData("themself, signed in", Channel.SignedIn, "joined the waiting list", "left the waiting list")]
    [InlineData("an organiser", Channel.Proxy, "added to the waiting list by an organiser", "taken off the waiting list by an organiser")]
    public async Task Joining_and_leaving_the_waiting_list_are_each_audited_once(string by, Channel recorded, string joined, string left)
    {
        var (night, _, _, _) = FullNight();
        var organiser = PersonId.New();
        _membership.Roles[organiser] = GameKnights.Membership.Contracts.RoleDto.Organiser;
        var account = Person.CreateAccount("Dot", "dot@example.test", new SignInIdentity("test", "Dot"), _clock.GetUtcNow()).Value!;
        _people.Add(account);
        var (person, actor, channel) = by switch
        {
            "an organiser" => (NameOnly("Eve"), (PersonId?)organiser, Channel.SignedIn),
            "themself, signed in" => (account.Id, account.Id, Channel.SignedIn),
            _ => (NameOnly("Eve"), null, Channel.OpenLink),
        };
        var register = new RegisterUseCase(_nights, _people, _membership, _clock, new Voting(open: true));

        Assert.True((await register.WaitForPlaceAsync(night.Id, person, actor, channel, Ct)).IsSuccess);
        var first = Assert.Single(_nights.Events.Events.OfType<WaitingListChanged>());
        Assert.Equal((night.Id, person, WaitingListChange.Joined, WaitingListReason.Asked, actor, recorded, joined), (first.GameNightId, first.PersonId, first.Change, first.Reason, first.Actor, first.Channel, first.After));
        Assert.Equal("WaitingListChanged", first.Action);

        // Refused, so nothing is recorded.
        Assert.False((await register.WaitForPlaceAsync(night.Id, person, actor, channel, Ct)).IsSuccess);
        Assert.Single(_nights.Events.Events.OfType<WaitingListChanged>());

        Assert.True((await register.WithdrawAsync(night.Id, person, actor, channel, Ct)).IsSuccess);
        var last = _nights.Events.Events.OfType<WaitingListChanged>().Skip(1).Single();
        Assert.Equal((night.Id, person, WaitingListChange.Left, WaitingListReason.Withdrew, actor, recorded, left), (last.GameNightId, last.PersonId, last.Change, last.Reason, last.Actor, last.Channel, last.After));
        Assert.Empty(_nights.Events.Events.OfType<RegistrationChanged>());
    }

    /// <summary>Someone waiting who gets a place leaves one record, their sign-up: moved up by the app, or signed up by an organiser.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Someone_waiting_who_gets_a_place_is_audited_once_as_registered(bool byOrganiser)
    {
        var (night, coming, first, _) = FullNight();
        var organiser = PersonId.New();
        _membership.Roles[organiser] = GameKnights.Membership.Contracts.RoleDto.Organiser;
        var register = new RegisterUseCase(_nights, _people, _membership, _clock, new Voting(open: true));

        Assert.True(byOrganiser
            ? (await register.RegisterAsync(night.Id, first, organiser, Channel.SignedIn, Ct)).IsSuccess
            : (await register.WithdrawAsync(night.Id, coming, null, Channel.OpenLink, Ct)).IsSuccess);

        var theirs = Assert.Single(_nights.Events.Events.OfType<IAuditableEvent>(), e => e.Audited && e.Subject.EndsWith(first.ToString(), StringComparison.Ordinal));
        Assert.Equal(("Registered", byOrganiser ? organiser : null, byOrganiser ? Channel.Proxy : Channel.System), (theirs.Action, theirs.Actor, theirs.Channel));
    }

    private sealed class Voting(bool open) : INightVotingState
    {
        public Task<bool> IsVotingOpenAsync(GameNightId nightId, CancellationToken ct) => Task.FromResult(open);
    }
}
