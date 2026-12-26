using System.Reflection;
using GameKnights.Api.Screens;
using GameKnights.GameNights.Contracts;
using GameKnights.Library.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.People.Contracts;
using GameKnights.Selection.Application;
using GameKnights.Selection.Contracts;
using GameKnights.Selection.Data;
using GameKnights.Selection.Domain.Nominations;
using GameKnights.Selection.Domain.Phases;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Data;
using GameKnights.SharedKernel.Events;
using GameKnights.Workers.Dispatch;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.Tests.Api;

/// <summary>
/// #113: a change made in its turn (<see cref="OutboxDbContextBase.InTurnAsync"/>) is decided on what is stored when its turn
/// comes, whatever the same request read before, in its own module or another's, and is saved whole or not at all.
/// </summary>
public sealed class TurnTests(ApiApp app) : IClassFixture<ApiApp>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static int _days = 1400;

    private async Task<T> UseAsync<T>(Func<IServiceProvider, Task<T>> use)
    {
        using var scope = app.Services.CreateScope();
        return await use(scope.ServiceProvider);
    }

    private Task<int> DeliverAsync() => app.Services.GetRequiredService<OutboxDispatcher>().DispatchPendingAsync(Ct);

    private Task<PersonId> NameAsync() => UseAsync(async sp =>
        (await sp.GetRequiredService<IAddNameOnlyMember>().AddAsync($"Turn{Guid.NewGuid():N}"[..14], null, Channel.OpenLink, Ct)).Value!.Id);

    /// <summary>A night of its own with its host call open.</summary>
    private async Task<GameNightId> NightAsync(int? capacity = null, params PersonId[] coming)
    {
        var night = await UseAsync(async sp => (await sp.GetRequiredService<IScheduleNights>().CreateOneOffAsync(
            new OneOffNightRequest(DateOnly.FromDateTime(DateTime.UtcNow).AddDays(Interlocked.Increment(ref _days)), new TimeOnly(19, 0), null, "In turn", null, capacity), app.Alex, Ct)).Value!.Id);
        await DeliverAsync();
        foreach (var person in coming)
        {
            await SignUpAsync(night, person);
        }

        await DeliverAsync();
        return night;
    }

    private async Task SignUpAsync(GameNightId night, PersonId person) =>
        Assert.True((await UseAsync(sp => sp.GetRequiredService<IRegister>().RegisterAsync(night, person, app.Alex, Channel.Proxy, Ct))).IsSuccess);

    private Task<GameId[]> GamesAsync() => UseAsync(async sp =>
        (await sp.GetRequiredService<ISelectionQueries>().GetOfferedGamesAsync(app.Night, Ct)).Select(o => o.GameId).ToArray());

    private async Task<Guid> OfferAsync(GameNightId night, PersonId host, GameId game) =>
        (await UseAsync(sp => sp.GetRequiredService<INominate>().NominateForAsync(new NominateRequest(night, game, false, null, null), host, app.Alex, Channel.SignedIn, Ct))).Value!.NominationId;

    private Task<OfferedHostDto[]> LiveAsync(GameNightId night, PersonId host) => UseAsync(async sp =>
        (await sp.GetRequiredService<ISelectionQueries>().GetOfferedGamesAsync(night, Ct)).SelectMany(o => o.Hosts).Where(h => h.Host == host).ToArray());

    [Fact]
    public async Task Choices_are_refused_when_the_person_withdrew_after_the_request_first_read_who_is_coming()
    {
        var person = await NameAsync();
        var host = await NameAsync();
        var night = await NightAsync(null, person, host);
        var game = (await GamesAsync())[0];
        await OfferAsync(night, host, game);

        var answer = await UseAsync(async sp =>
        {
            Assert.Contains(await sp.GetRequiredService<IGameNightQueries>().GetRegistrationsAsync(night, Ct), r => r.PersonId == person);
            Assert.True((await UseAsync(other => other.GetRequiredService<IRegister>().WithdrawAsync(night, person, app.Alex, Channel.Proxy, Ct))).IsSuccess);
            return await sp.GetRequiredService<IRankOfferedGames>().CastAsync(night, person, [game], [], [], app.Alex, Channel.Proxy, Ct);
        });

        Assert.Equal("not-registered", answer.Refusal?.Code);
    }

    [Fact]
    public async Task A_game_is_refused_when_the_night_was_limited_after_the_request_first_asked_for_a_place()
    {
        var host = await NameAsync();
        var night = await NightAsync(null, await NameAsync());
        var game = (await GamesAsync())[0];

        var answer = await UseAsync(async sp =>
        {
            Assert.Null(await sp.GetRequiredService<INominate>().MayNominateAsync(night, host, null, Channel.OpenLink, null, Ct));
            Assert.True((await UseAsync(other => other.GetRequiredService<IScheduleNights>().ChangeAsync(night, new NightChange(null, null, 1, null), app.Alex, Ct))).IsSuccess);
            return await sp.GetRequiredService<INominate>().NominateAsync(new NominateRequest(night, game, false, null, null), host, null, Channel.OpenLink, Ct);
        });

        Assert.Equal("night-full", answer.Refusal?.Code);
        Assert.Empty(await LiveAsync(night, host));
    }

    /// <summary>The other way round: GameNights' turn asks Selection.</summary>
    [Fact]
    public async Task Someone_may_withdraw_when_their_game_went_after_the_request_first_read_the_games()
    {
        var host = await NameAsync();
        var night = await NightAsync(null, host);
        var offer = await OfferAsync(night, host, (await GamesAsync())[0]);

        var answer = await UseAsync(async sp =>
        {
            Assert.Single(await sp.GetRequiredService<ISelectionQueries>().GetOfferedGamesAsync(night, Ct));
            Assert.True((await UseAsync(other => other.GetRequiredService<INominate>().WithdrawAsync(night, offer, app.Alex, Channel.SignedIn, Ct))).IsSuccess);
            return await sp.GetRequiredService<WithdrawFromNightScreen>().WithdrawAsync(night, host, null, Channel.OpenLink, Ct);
        });

        Assert.Null(answer.Refusal);
    }

    [Fact]
    public async Task The_clubs_settings_read_in_a_turn_are_the_ones_stored_now()
    {
        var (before, during, after) = await UseAsync(async sp =>
        {
            var membership = sp.GetRequiredService<IMembershipQueries>();
            var before = (await membership.GetClubSettingsAsync(Ct)).MaxRanks;
            await UseAsync(async other =>
            {
                var db = other.GetRequiredService<GameKnights.Membership.Data.MembershipDbContext>();
                var settings = await db.Settings.SingleAsync(Ct);
                db.Entry(settings).Property(s => s.MaxRanks).CurrentValue = before + 1;
                return await db.SaveChangesAsync(Ct);
            });
            var during = await sp.GetRequiredService<SelectionDbContext>().InTurnAsync(async () => (await membership.GetClubSettingsAsync(Ct)).MaxRanks, Ct);
            return (before, during, (await membership.GetClubSettingsAsync(Ct)).MaxRanks);
        });

        Assert.Equal(before + 1, during);
        // Outside the turn the request goes on with what it had read.
        Assert.Equal(before, after);
    }

    /// <summary>What a request holds from another module, changed but not saved, is still its own after a turn that read the same row.</summary>
    [Fact]
    public async Task Reading_another_module_in_a_turn_forgets_nothing_that_module_holds()
    {
        var person = await NameAsync();
        var night = await NightAsync(null, person);

        await UseAsync(async sp =>
        {
            var nights = sp.GetRequiredService<GameKnights.GameNights.Application.IGameNightRepository>();
            var held = (await nights.GetAsync(night, Ct))!;
            held.Edit(null, null, "The back room", null, null);
            Assert.Equal(1, await sp.GetRequiredService<SelectionDbContext>().InTurnAsync(async () =>
                (await sp.GetRequiredService<IGameNightQueries>().GetRegistrationsAsync(night, Ct)).Count, Ct));
            await nights.SaveAsync(Ct);
            return true;
        });

        Assert.Equal("The back room", (await UseAsync(sp => sp.GetRequiredService<IGameNightQueries>().GetAsync(night, Ct)))!.Venue);
    }

    /// <summary>Ending a series decides which nights nobody has joined when it ends them, not when the request first read them.</summary>
    [Fact]
    public async Task Ending_a_series_keeps_a_night_someone_came_back_to_after_the_request_first_read_it()
    {
        var person = await NameAsync();
        var series = (await UseAsync(sp => sp.GetRequiredService<IScheduleNights>().CreateSeriesAsync(
            new SeriesRequest($"Turn {Guid.NewGuid():N}", DateTime.UtcNow.AddDays(9).DayOfWeek, 1, new TimeOnly(19, 0), new TimeOnly(23, 0), "Hall", null, DateOnly.FromDateTime(DateTime.UtcNow).AddDays(9), null, null), app.Alex, Ct))).Value!;
        await DeliverAsync();

        var night = await UseAsync(async sp =>
        {
            var nights = sp.GetRequiredService<GameKnights.GameNights.Application.IGameNightRepository>();
            var read = (await UseAsync(other => other.GetRequiredService<GameKnights.GameNights.Application.IGameNightRepository>().GetOfSeriesAsync(series.Id, Ct))).Single().Id;
            await SignUpAsync(read, person);
            Assert.True((await UseAsync(other => other.GetRequiredService<IRegister>().WithdrawAsync(read, person, app.Alex, Channel.Proxy, Ct))).IsSuccess);
            Assert.False(Assert.Single(await nights.GetOfSeriesAsync(series.Id, Ct)).IsRegistered(person));
            await SignUpAsync(read, person);
            Assert.True((await sp.GetRequiredService<IScheduleNights>().EndSeriesAsync(series.Id, app.Alex, Ct)).IsSuccess);
            return read;
        });

        Assert.Equal(GameNightStatusDto.Open, (await UseAsync(sp => sp.GetRequiredService<IGameNightQueries>().GetAsync(night, Ct)))!.Status);
    }

    /// <summary>Publishing closes and locks the phases as they are now: a phase an organiser has just closed is not closed, or said to be, again.</summary>
    [Fact]
    public async Task Publishing_the_tables_leaves_a_phase_closed_meanwhile_as_it_was_closed()
    {
        var night = await NightAsync();

        var closedAt = await UseAsync(async sp =>
        {
            Assert.Contains(await sp.GetRequiredService<ISelectionQueries>().GetPhasesAsync(night, Ct), p => p is { Kind: "HostCall", State: PhaseStateDto.Open });
            var closed = (await UseAsync(other => other.GetRequiredService<IControlPhases>().CloseAsync(night, "HostCall", app.Alex, Ct))).Value!.ClosesAt;
            await sp.GetRequiredService<ILockPhases>().CloseForPublishedTablesAsync(night, app.Alex, Ct);
            return closed;
        });

        var phases = await UseAsync(sp => sp.GetRequiredService<ISelectionQueries>().GetPhasesAsync(night, Ct));
        Assert.Equal(closedAt, phases.Single(p => p.Kind == "HostCall").ClosesAt);
        Assert.All(phases, p => Assert.True(p.Locked));
        var said = await UseAsync(sp => sp.GetRequiredService<SelectionDbContext>().Outbox.AsNoTracking()
            .Where(m => m.Type.StartsWith("GameKnights.Selection.Contracts.PhaseChanged,") && m.Payload.Contains(night.Value.ToString()) && m.Payload.Contains("HostCall")).CountAsync(Ct));
        Assert.Equal(1, said);
    }

    [Fact]
    public async Task The_phases_lock_with_nothing_lost_that_was_saved_meanwhile()
    {
        var night = await NightAsync();
        await UseAsync(async sp =>
        {
            Assert.All(await sp.GetRequiredService<ISelectionQueries>().GetPhasesAsync(night, Ct), p => Assert.False(p.Locked));
            // Published by another request, which locks them; then unlocked as an older row would be.
            await UseAsync(async other => { await other.GetRequiredService<ILockPhases>().LockAsync(night, Ct); return true; });
            await UseAsync(other => other.GetRequiredService<SelectionDbContext>().Set<Phase>().Where(p => p.GameNightId == night && p.Kind == "Voting").ExecuteUpdateAsync(s => s.SetProperty(p => p.Locked, false), Ct));
            await sp.GetRequiredService<ILockPhases>().LockAsync(night, Ct);
            return true;
        });

        Assert.All(await UseAsync(sp => sp.GetRequiredService<ISelectionQueries>().GetPhasesAsync(night, Ct)), p => Assert.True(p.Locked));
    }

    /// <summary>FR-008: a host with no place has every game taken back, or, when one can't be, none, and it is tried again.</summary>
    [Fact]
    public async Task The_games_of_a_host_with_no_place_are_taken_back_all_together_and_again_after_a_failure()
    {
        var host = await NameAsync();
        var night = await NightAsync();
        var games = await GamesAsync();
        await OfferAsync(night, host, games[0]);
        await OfferAsync(night, host, games[1]);
        // The place went first: their sign-up was refused, so they are not coming.
        await UseAsync(sp => sp.GetRequiredService<SelectionDbContext>().Outbox.Where(m => m.DispatchedAt == null && m.Type.StartsWith("GameKnights.Selection.Contracts.HostNominated,")).ExecuteDeleteAsync(Ct));
        var refused = new HostRegistrationRefused(night, host, "night-full");
        Task<bool> TakeBackAsync(bool failing) => UseAsync(async sp =>
        {
            var nominate = sp.GetRequiredService<INominate>();
            await ActivatorUtilities.CreateInstance<TakeBackUnplacedHostsGames>(sp, failing ? SecondWithdrawalFails.Wrap(nominate) : nominate).HandleAsync(refused, Ct);
            return true;
        });

        // The dispatcher tries an event again only when its handler throws.
        await Assert.ThrowsAnyAsync<Exception>(() => TakeBackAsync(failing: true));
        Assert.Equal(2, (await LiveAsync(night, host)).Length);

        await TakeBackAsync(failing: false);
        Assert.Empty(await LiveAsync(night, host));
    }

    /// <summary>A name merged into an account: the refusal can name the account and the games still be under the name, or the other way round.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task The_games_of_a_host_merged_into_an_account_since_are_taken_back_too(bool gamesAlreadyMoved)
    {
        var name = await NameAsync();
        var account = await NameAsync();
        var night = await NightAsync();
        var (host, told) = gamesAlreadyMoved ? (account, name) : (name, account);
        await OfferAsync(night, host, (await GamesAsync())[0]);
        await UseAsync(sp => sp.GetRequiredService<SelectionDbContext>().Outbox.Where(m => m.DispatchedAt == null && m.Type.StartsWith("GameKnights.Selection.Contracts.HostNominated,")).ExecuteDeleteAsync(Ct));
        await UseAsync(async sp =>
        {
            var people = MergedInto.Wrap(sp.GetRequiredService<IPeopleQueries>(), name, account);
            await ActivatorUtilities.CreateInstance<TakeBackUnplacedHostsGames>(sp, people).HandleAsync(new HostRegistrationRefused(night, told, "night-full"), Ct);
            return true;
        });

        Assert.Empty(await LiveAsync(night, host));
    }

    /// <summary>#113: someone who does have a place keeps their games, though the place is still under the name they had before.</summary>
    [Fact]
    public async Task The_games_of_a_host_whose_place_is_under_the_name_they_had_are_kept()
    {
        var name = await NameAsync();
        var account = await NameAsync();
        var night = await NightAsync(null, name);
        await OfferAsync(night, account, (await GamesAsync())[0]);
        await UseAsync(sp => sp.GetRequiredService<SelectionDbContext>().Outbox.Where(m => m.DispatchedAt == null && m.Type.StartsWith("GameKnights.Selection.Contracts.HostNominated,")).ExecuteDeleteAsync(Ct));
        await UseAsync(async sp =>
        {
            var people = MergedInto.Wrap(sp.GetRequiredService<IPeopleQueries>(), name, account);
            await ActivatorUtilities.CreateInstance<TakeBackUnplacedHostsGames>(sp, people).HandleAsync(new HostRegistrationRefused(night, account, "night-full"), Ct);
            return true;
        });

        Assert.Single(await LiveAsync(night, account));
    }

    /// <summary>People as they are once a name has been merged into an account.</summary>
    public class MergedInto : DispatchProxy
    {
        private IPeopleQueries _inner = null!;
        private PersonId _name;
        private PersonId _account;

        public static IPeopleQueries Wrap(IPeopleQueries inner, PersonId name, PersonId account)
        {
            var proxy = Create<IPeopleQueries, MergedInto>();
            ((MergedInto)(object)proxy)._inner = inner;
            ((MergedInto)(object)proxy)._name = name;
            ((MergedInto)(object)proxy)._account = account;
            return proxy;
        }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
            targetMethod!.Name == nameof(IPeopleQueries.GetAsync) && args![0] is PersonId id && id == _name
                ? NameAsAccountAsync()
                : targetMethod.Invoke(_inner, args);

        private async Task<PersonSummary?> NameAsAccountAsync() => (await _inner.GetAsync(_name, CancellationToken.None))! with { Id = _account };
    }

    /// <summary>Refuses the second game taken back.</summary>
    public class SecondWithdrawalFails : DispatchProxy
    {
        private INominate _inner = null!;
        private int _asked;

        public static INominate Wrap(INominate inner)
        {
            var proxy = Create<INominate, SecondWithdrawalFails>();
            ((SecondWithdrawalFails)(object)proxy)._inner = inner;
            return proxy;
        }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
            targetMethod!.Name == nameof(INominate.WithdrawAsync) && ++_asked == 2
                ? Task.FromResult<Result<bool>>(Refuse.Conflict("not-now", "Not now."))
                : targetMethod.Invoke(_inner, args);
    }

    /// <summary>A turn inside a turn is part of it: what the inner one saved goes when the outer one fails.</summary>
    [Fact]
    public async Task A_turn_within_a_turn_is_saved_or_lost_with_it()
    {
        var host = await NameAsync();
        var night = await NightAsync(null, host);
        var game = (await GamesAsync())[0];
        Task<Result<OfferedHostDto>> OfferIn(IServiceProvider sp) =>
            sp.GetRequiredService<INominate>().NominateAsync(new NominateRequest(night, game, false, null, null), host, null, Channel.OpenLink, Ct);

        await Assert.ThrowsAsync<InvalidOperationException>(() => UseAsync(sp => sp.GetRequiredService<SelectionDbContext>().InTurnAsync<bool>(async () =>
        {
            Assert.True((await OfferIn(sp)).IsSuccess);
            throw new InvalidOperationException("The rest of the change failed.");
        }, Ct)));
        Assert.Empty(await LiveAsync(night, host));

        Assert.True((await UseAsync(sp => sp.GetRequiredService<SelectionDbContext>().InTurnAsync(() => OfferIn(sp), Ct))).IsSuccess);
        Assert.Single(await LiveAsync(night, host));
    }

    /// <summary>A turn that changed something and then refused has changed nothing, even when the request saves something else after.</summary>
    [Fact]
    public async Task A_change_refused_after_it_began_is_not_saved_by_what_the_request_saves_next()
    {
        var host = await NameAsync();
        var night = await NightAsync(null, host);
        await OfferAsync(night, host, (await GamesAsync())[0]);
        var handled = new InboxRecord { EventId = Guid.NewGuid(), Handler = "before the turn", ProcessedAt = DateTimeOffset.UtcNow };
        var marker = new GamesOffered(night, GameId.New(), host);

        await UseAsync(async sp =>
        {
            var db = sp.GetRequiredService<SelectionDbContext>();
            db.Inbox.Add(handled);
            Assert.False(await db.InTurnAsync(async () =>
            {
                var offer = await db.Set<Nomination>().SingleAsync(n => n.GameNightId == night, Ct);
                db.Entry(offer).Property(n => n.Withdrawn).CurrentValue = true;
                db.Inbox.Add(new InboxRecord { EventId = handled.EventId, Handler = "in the turn", ProcessedAt = DateTimeOffset.UtcNow });
                ((IOutbox)db).Add(marker);
                return false; // refused: nothing was saved
            }, Ct));
            return await db.SaveChangesAsync(Ct);
        });

        Assert.Single(await LiveAsync(night, host));
        Assert.Equal(["before the turn"], await UseAsync(sp => sp.GetRequiredService<SelectionDbContext>().Inbox.Where(r => r.EventId == handled.EventId).Select(r => r.Handler).ToArrayAsync(Ct)));
        Assert.False(await UseAsync(sp => sp.GetRequiredService<SelectionDbContext>().Outbox.AnyAsync(m => m.EventId == marker.EventId, Ct)));
    }

    /// <summary>The file is busy part of the way through: the whole turn runs again, from its first read, and is saved once.</summary>
    [Fact]
    public async Task A_turn_that_finds_the_file_busy_runs_again_whole_and_is_saved_once()
    {
        var host = await NameAsync();
        var night = await NightAsync(null, host);
        var game = (await GamesAsync())[0];
        var handled = new InboxRecord { EventId = Guid.NewGuid(), Handler = "before the turn", ProcessedAt = DateTimeOffset.UtcNow };
        var offeredAtStart = new List<int>();

        var answer = await UseAsync(async sp =>
        {
            var db = sp.GetRequiredService<SelectionDbContext>();
            db.Inbox.Add(handled);
            return await db.InTurnAsync(async () =>
            {
                offeredAtStart.Add(await db.Set<Nomination>().CountAsync(n => n.GameNightId == night, Ct));
                var offered = await sp.GetRequiredService<INominate>().NominateAsync(new NominateRequest(night, game, false, null, null), host, null, Channel.OpenLink, Ct);
                return offeredAtStart.Count == 1 ? throw new SqliteException("database is locked", 5) : offered;
            }, Ct);
        });

        Assert.True(answer.IsSuccess);
        Assert.Equal([0, 0], offeredAtStart);
        Assert.Single(await LiveAsync(night, host));
        var (records, events) = await UseAsync(async sp =>
        {
            var db = sp.GetRequiredService<SelectionDbContext>();
            return (await db.Inbox.CountAsync(r => r.EventId == handled.EventId, Ct),
                await db.Outbox.CountAsync(m => m.Type.StartsWith("GameKnights.Selection.Contracts.HostNominated,") && m.Payload.Contains(night.Value.ToString()), Ct));
        });
        Assert.Equal((1, 1), (records, events));
    }
}
