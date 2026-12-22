using GameKnights.GameNights.Application;
using GameKnights.GameNights.Contracts;
using GameKnights.GameNights.Domain;
using GameKnights.Membership.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;
using GameKnights.Tests.Fakes;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;

namespace GameKnights.Tests.Unit.GameNights;

/// <summary>
/// Nominating a game signs the host up for the night (FR-012; NM-9): GameNights handles Selection's HostNominated
/// (#120 FR-002), and a refused sign-up is logged, never dropped (FR-003, SC-002).
/// </summary>
public class SignUpNominatedHostTests
{
    private readonly InMemoryGameNights _nights = new();
    private readonly InMemoryPeople _people = new();
    private readonly FakeMembership _membership = new();
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero));
    private readonly GameNight _night = GameNight.Schedule(new DateOnly(2026, 12, 7), new TimeOnly(19, 0), new TimeOnly(23, 0), "Hall", null, null);
    private readonly RecordingLog _log = new();
    private readonly PersonId _host;

    public SignUpNominatedHostTests()
    {
        _nights.Add(_night);
        var host = GameKnights.People.Domain.Person.CreateNameOnly("Rachel", _clock.GetUtcNow()).Value!;
        _people.Add(host);
        _host = host.Id;
        _membership.Roles[_host] = RoleDto.Member;
    }

    private Task Nominated(ISignUpHost? register = null) =>
        new SignUpNominatedHost(new GameNightQueries(_nights, _membership, _clock), register ?? new RegisterUseCase(_nights, _people, _membership, _clock), _people, _log)
            .HandleAsync(new HostNominated(_night.Id, _host), TestContext.Current.CancellationToken);

    [Fact]
    public async Task A_host_who_nominates_is_on_the_nights_list_by_the_open_link_when_name_only()
    {
        await Nominated();

        Assert.True(_night.IsRegistered(_host));
        Assert.Equal(Channel.OpenLink, Assert.Single(_night.Active, r => r.PersonId == _host).Channel);
        Assert.Single(_nights.Events.Events.OfType<RegistrationChanged>());
        Assert.Empty(_log.Warnings);
    }

    [Fact]
    public async Task A_host_already_signed_up_is_left_as_they_are()
    {
        _night.Register(_host, Channel.OpenLink, _clock.GetUtcNow(), byOrganiser: false);

        await Nominated();

        Assert.Single(_night.Active, r => r.PersonId == _host);
        Assert.Empty(_nights.Events.Events.OfType<RegistrationChanged>());
    }

    [Fact]
    public async Task A_refused_sign_up_is_logged_with_the_night_the_host_and_the_code()
    {
        await Nominated(new RefusingRegister());

        var warning = Assert.Single(_log.Warnings);
        Assert.Contains(_night.Id.ToString(), warning, StringComparison.Ordinal);
        Assert.Contains(_host.ToString(), warning, StringComparison.Ordinal);
        Assert.Contains("night-cancelled", warning, StringComparison.Ordinal);
        Assert.False(_night.IsRegistered(_host));
    }

    /// <summary>#113: a host who nominates on a full night, with reserves waiting, still gets a place and leaves the list.</summary>
    [Fact]
    public async Task A_host_who_nominates_on_a_full_night_with_reserves_is_signed_up_and_leaves_the_list()
    {
        var full = GameNight.Schedule(new DateOnly(2026, 12, 14), new TimeOnly(19, 0), new TimeOnly(23, 0), "Hall", null, 1);
        _nights.Add(full);
        Assert.True(full.Register(PersonId.New(), Channel.SignedIn, _clock.GetUtcNow(), byOrganiser: false).IsSuccess);
        Assert.True(full.JoinReserves(PersonId.New(), Channel.SignedIn, _clock.GetUtcNow()).IsSuccess);
        Assert.True(full.JoinReserves(_host, Channel.OpenLink, _clock.GetUtcNow()).IsSuccess);

        await new SignUpNominatedHost(new GameNightQueries(_nights, _membership, _clock), new RegisterUseCase(_nights, _people, _membership, _clock), _people, _log)
            .HandleAsync(new HostNominated(full.Id, _host), TestContext.Current.CancellationToken);

        Assert.True(full.IsRegistered(_host));
        Assert.DoesNotContain(full.Reserves, r => r.PersonId == _host);
        Assert.Single(full.Reserves);
        Assert.Empty(_log.Warnings);
    }

    private sealed class RefusingRegister : ISignUpHost
    {
        public Task<Result<RegistrationDto>> SignUpHostAsync(GameNightId nightId, PersonId host, Channel channel, CancellationToken ct) =>
            Task.FromResult<Result<RegistrationDto>>(Refuse.Conflict("night-cancelled", "That night is cancelled."));
    }

    private sealed class RecordingLog : ILogger<SignUpNominatedHost>
    {
        public List<string> Warnings { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (logLevel == LogLevel.Warning)
            {
                Warnings.Add(formatter(state, exception));
            }
        }
    }
}
