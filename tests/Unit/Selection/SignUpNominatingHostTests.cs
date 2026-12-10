using GameKnights.GameNights.Application;
using GameKnights.GameNights.Domain;
using GameKnights.Membership.Contracts;
using GameKnights.Selection.Application;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;
using GameKnights.Tests.Fakes;
using Microsoft.Extensions.Time.Testing;

namespace GameKnights.Tests.Unit.Selection;

/// <summary>Nominating a game signs the host up for the night (FR-012; NM-9), through GamesOffered.</summary>
public class SignUpNominatingHostTests
{
    private readonly InMemoryGameNights _nights = new();
    private readonly InMemoryPeople _people = new();
    private readonly FakeMembership _membership = new();
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero));
    private readonly GameNight _night = GameNight.Schedule(new DateOnly(2026, 12, 7), new TimeOnly(19, 0), new TimeOnly(23, 0), "Hall", null, null);
    private readonly PersonId _host;

    public SignUpNominatingHostTests()
    {
        _nights.Add(_night);
        var host = GameKnights.People.Domain.Person.CreateNameOnly("Rachel", _clock.GetUtcNow()).Value!;
        _people.Add(host);
        _host = host.Id;
        _membership.Roles[_host] = RoleDto.Member;
    }

    private Task Offer()
    {
        var queries = new GameNightQueries(_nights, _membership, _clock);
        var register = new RegisterUseCase(_nights, _people, _membership, _clock);
        return new SignUpNominatingHost(queries, register, _people)
            .HandleAsync(new GamesOffered(_night.Id, GameId.New(), _host), TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task A_host_who_nominates_is_on_the_nights_list()
    {
        await Offer();

        Assert.True(_night.IsRegistered(_host));
        Assert.Single(_nights.Events.Events.OfType<GameKnights.GameNights.Contracts.RegistrationChanged>());
    }

    [Fact]
    public async Task A_host_already_signed_up_is_left_as_they_are()
    {
        _night.Register(_host, Channel.OpenLink, _clock.GetUtcNow(), byOrganiser: false);

        await Offer();

        Assert.Single(_night.Active, r => r.PersonId == _host);
        Assert.Empty(_nights.Events.Events.OfType<GameKnights.GameNights.Contracts.RegistrationChanged>());
    }
}
