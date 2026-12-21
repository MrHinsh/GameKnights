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
/// FR-008 (#113, User Story 4, scenario 4a): the first reserve moves up automatically only while voting is open. Once
/// voting has closed, a withdrawal moves nobody up and the reserves stay on the list in order.
/// </summary>
public class ReserveMoveUpTests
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
        night.JoinReserves(first, Channel.OpenLink, _clock.GetUtcNow());
        night.JoinReserves(second, Channel.OpenLink, _clock.GetUtcNow());
        _nights.Add(night);
        return (night, coming, first, second);
    }

    [Fact]
    public async Task While_voting_is_open_a_withdrawal_moves_the_first_reserve_up()
    {
        var (night, coming, first, second) = FullNight();
        var register = new RegisterUseCase(_nights, _people, _membership, _clock, new Voting(open: true));

        Assert.True((await register.WithdrawAsync(night.Id, coming, null, Channel.OpenLink, Ct)).IsSuccess);

        Assert.True(night.IsRegistered(first));
        Assert.Equal([second], night.Reserves.Select(r => r.PersonId).ToArray());
    }

    [Fact]
    public async Task Once_voting_has_closed_a_withdrawal_moves_nobody_up_and_the_reserves_stay_in_order()
    {
        var (night, coming, first, second) = FullNight();
        var register = new RegisterUseCase(_nights, _people, _membership, _clock, new Voting(open: false));

        Assert.True((await register.WithdrawAsync(night.Id, coming, null, Channel.OpenLink, Ct)).IsSuccess);

        Assert.False(night.IsRegistered(first));
        Assert.Empty(night.Active);
        Assert.Equal([first, second], night.Reserves.Select(r => r.PersonId).ToArray());
        Assert.Empty(_nights.Events.Events.OfType<ReserveGotPlace>());
    }

    [Fact]
    public async Task A_reserve_leaving_the_list_raises_no_registration_change_and_a_coming_person_withdrawing_does()
    {
        var (night, coming, first, second) = FullNight();
        var register = new RegisterUseCase(_nights, _people, _membership, _clock, new Voting(open: false));

        Assert.True((await register.WithdrawAsync(night.Id, second, null, Channel.OpenLink, Ct)).IsSuccess);
        Assert.Equal([first], night.Reserves.Select(r => r.PersonId).ToArray());
        Assert.Empty(_nights.Events.Events.OfType<RegistrationChanged>());

        Assert.True((await register.WithdrawAsync(night.Id, coming, null, Channel.OpenLink, Ct)).IsSuccess);
        var changed = Assert.Single(_nights.Events.Events.OfType<RegistrationChanged>());
        Assert.Equal(coming, changed.PersonId);
        Assert.False(changed.Registered);
    }

    private sealed class Voting(bool open) : INightVotingState
    {
        public Task<bool> IsVotingOpenAsync(GameNightId nightId, CancellationToken ct) => Task.FromResult(open);
    }
}
