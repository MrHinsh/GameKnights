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
        new SignUpNominatedHost(new GameNightQueries(_nights, _membership, _clock), _nights, register ?? new RegisterUseCase(_nights, _people, _membership, _clock), _people, _log)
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

    /// <summary>The name was merged into an account before its sign-up came: the account is signed up, never the old name.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_host_merged_into_an_account_since_is_signed_up_once_as_that_account(bool alreadyComing)
    {
        var name = (await _people.GetAsync(_host, TestContext.Current.CancellationToken))!;
        var account = GameKnights.People.Domain.Person.CreateAccount("Rachel Account", "rachel@example.net", new GameKnights.People.Domain.SignInIdentity("test", "rachel"), _clock.GetUtcNow()).Value!;
        _people.Add(account);
        Assert.Null(GameKnights.People.Domain.Person.Merge(name, account));
        if (alreadyComing)
        {
            _night.Register(account.Id, Channel.SignedIn, _clock.GetUtcNow(), byOrganiser: false);
        }

        await Nominated();

        Assert.Equal((account.Id, Channel.SignedIn), (Assert.Single(_night.Active).PersonId, _night.Active.Single().Channel));
    }

    /// <summary>The merge has not reached this night yet, so its sign-up is still under the old name: nobody is signed up twice.</summary>
    [Fact]
    public async Task A_merged_host_still_on_the_list_under_the_old_name_is_left_as_they_are()
    {
        var name = (await _people.GetAsync(_host, TestContext.Current.CancellationToken))!;
        _night.Register(_host, Channel.OpenLink, _clock.GetUtcNow(), byOrganiser: false);
        var account = GameKnights.People.Domain.Person.CreateAccount("Rachel Account", "rachel@example.net", new GameKnights.People.Domain.SignInIdentity("test", "rachel"), _clock.GetUtcNow()).Value!;
        _people.Add(account);
        Assert.Null(GameKnights.People.Domain.Person.Merge(name, account));

        await Nominated();

        Assert.Equal(_host, Assert.Single(_night.Active).PersonId);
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

    /// <summary>A full night with a stranger and the host on its waiting list.</summary>
    private GameNight FullWithPeopleWaiting()
    {
        var full = GameNight.Schedule(new DateOnly(2026, 12, 14), new TimeOnly(19, 0), new TimeOnly(23, 0), "Hall", null, 1);
        _nights.Add(full);
        Assert.True(full.Register(PersonId.New(), Channel.SignedIn, _clock.GetUtcNow(), byOrganiser: false).IsSuccess);
        Assert.True(full.WaitForPlace(PersonId.New(), Channel.SignedIn, _clock.GetUtcNow()).IsSuccess);
        Assert.True(full.WaitForPlace(_host, Channel.OpenLink, _clock.GetUtcNow()).IsSuccess);
        return full;
    }

    private Task NominatedFor(GameNight night, bool byOrganiser) =>
        new SignUpNominatedHost(new GameNightQueries(_nights, _membership, _clock), _nights, new RegisterUseCase(_nights, _people, _membership, _clock), _people, _log)
            .HandleAsync(new HostNominated(night.Id, _host, byOrganiser), TestContext.Current.CancellationToken);

    /// <summary>
    /// #113, FR-008: hosts count towards the limit. The offer is refused before it is saved; when the last place goes in
    /// between, the host gets none, keeps their place on the waiting list, and Selection is told to take the game back.
    /// </summary>
    [Fact]
    public async Task A_host_who_nominates_on_a_full_night_with_people_waiting_gets_no_place_and_their_game_is_taken_back()
    {
        var full = FullWithPeopleWaiting();

        await NominatedFor(full, byOrganiser: false);

        Assert.False(full.IsRegistered(_host));
        Assert.Equal(2, full.WaitingList.Count);
        var told = Assert.Single(_nights.Events.Events.OfType<HostRegistrationRefused>());
        Assert.Equal((full.Id, _host), (told.GameNightId, told.Host));
        Assert.Contains("night-full", Assert.Single(_log.Warnings), StringComparison.Ordinal);
    }

    /// <summary>A place kept for the people waiting, the host among them, is refused already-waiting: Selection is told then too.</summary>
    [Fact]
    public async Task A_host_already_waiting_gets_no_kept_place_and_their_game_is_taken_back()
    {
        var kept = FullWithPeopleWaiting();
        Assert.Null(kept.Withdraw(kept.Active.Single().PersonId, _clock.GetUtcNow())); // voting closed: nobody moved up

        await NominatedFor(kept, byOrganiser: false);

        Assert.Equal("already-waiting", Assert.Single(_nights.Events.Events.OfType<HostRegistrationRefused>()).Reason);
        Assert.False(kept.IsRegistered(_host));
    }

    /// <summary>FR-008: an organiser can still sign a host up past the limit; someone waiting they sign up leaves the list.</summary>
    [Fact]
    public async Task A_host_an_organiser_nominates_for_gets_a_place_on_a_full_night_and_leaves_the_list()
    {
        var full = FullWithPeopleWaiting();

        await NominatedFor(full, byOrganiser: true);

        Assert.True(full.IsRegistered(_host));
        Assert.DoesNotContain(full.WaitingList, r => r.PersonId == _host);
        Assert.Single(full.WaitingList);
        Assert.Empty(_nights.Events.Events.OfType<HostRegistrationRefused>());
        Assert.Empty(_log.Warnings);
    }

    private sealed class RefusingRegister : ISignUpHost
    {
        public Task<Result<RegistrationDto>> SignUpHostAsync(GameNightId nightId, PersonId host, Channel channel, bool byOrganiser, CancellationToken ct) =>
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
