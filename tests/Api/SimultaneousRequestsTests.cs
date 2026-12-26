using GameKnights.Api.Screens;
using GameKnights.GameNights.Contracts;
using GameKnights.GameNights.Data;
using GameKnights.Library.Contracts;
using GameKnights.People.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;
using GameKnights.Workers.Dispatch;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.Tests.Api;

/// <summary>
/// #113: requests that arrive together. Each change to a night's places or to a host's games is decided on what the one before
/// it saved, so the limit, the waiting list, the places given and the games' numbers hold however many people act at once.
/// Every request has its own scope, as in the host.
/// </summary>
public sealed class SimultaneousRequestsTests(ApiApp app) : IClassFixture<ApiApp>
{
    private const int Rounds = 4;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static int _days = 800;

    private async Task<T> UseAsync<T>(Func<IServiceProvider, Task<T>> use)
    {
        using var scope = app.Services.CreateScope();
        return await use(scope.ServiceProvider);
    }

    private Task<int> DeliverAsync() => app.Services.GetRequiredService<OutboxDispatcher>().DispatchPendingAsync(Ct);

    /// <summary>Runs each in its own scope and thread, all let go at the same moment.</summary>
    private async Task<T[]> TogetherAsync<T>(IEnumerable<Func<IServiceProvider, Task<T>>> requests)
    {
        var all = requests.ToList();
        using var start = new Barrier(all.Count);
        return await Task.WhenAll(all.Select(request => Task.Factory.StartNew(() => UseAsync(sp =>
        {
            start.SignalAndWait(Ct);
            return request(sp);
        }), Ct, TaskCreationOptions.LongRunning, TaskScheduler.Default).Unwrap()));
    }

    private Task<PersonId> NameAsync() => UseAsync(async sp =>
        (await sp.GetRequiredService<IAddNameOnlyMember>().AddAsync($"Sim{Guid.NewGuid():N}"[..14], null, Channel.OpenLink, Ct)).Value!.Id);

    private async Task<PersonId[]> NamesAsync(int count)
    {
        var names = new List<PersonId>();
        for (var i = 0; i < count; i++)
        {
            names.Add(await NameAsync());
        }

        return [.. names];
    }

    /// <summary>A night of its own with its host call open.</summary>
    private async Task<GameNightId> NightAsync(int? capacity, params PersonId[] coming)
    {
        var night = await UseAsync(async sp => (await sp.GetRequiredService<IScheduleNights>().CreateOneOffAsync(
            new OneOffNightRequest(DateOnly.FromDateTime(DateTime.UtcNow).AddDays(Interlocked.Increment(ref _days)), new TimeOnly(19, 0), null, "Together", null, capacity), app.Alex, Ct)).Value!.Id);
        await DeliverAsync();
        foreach (var person in coming)
        {
            Assert.True((await UseAsync(sp => sp.GetRequiredService<IRegister>().RegisterAsync(night, person, app.Alex, Channel.Proxy, Ct))).IsSuccess);
        }

        return night;
    }

    private Task<PersonId[]> ComingAsync(GameNightId night) => UseAsync(async sp =>
        (await sp.GetRequiredService<IGameNightQueries>().GetRegistrationsAsync(night, Ct)).Select(r => r.PersonId).ToArray());

    private Task<(PersonId Person, int Sequence)[]> WaitingAsync(GameNightId night) => UseAsync(async sp =>
        (await sp.GetRequiredService<GameNightsDbContext>().GameNights.AsNoTracking().SingleAsync(n => n.Id == night, Ct))
            .WaitingList.OrderBy(w => w.Sequence).Select(w => (w.PersonId, w.Sequence)).ToArray());

    private static Func<IServiceProvider, Task<string?>> SignUp(GameNightId night, PersonId person) => async sp =>
        (await sp.GetRequiredService<IRegister>().RegisterAsync(night, person, null, Channel.OpenLink, Ct)).Refusal?.Code;

    private static Func<IServiceProvider, Task<string?>> Wait(GameNightId night, PersonId person) => async sp =>
        (await sp.GetRequiredService<IRegister>().WaitForPlaceAsync(night, person, null, Channel.OpenLink, Ct)).Refusal?.Code;

    private static Func<IServiceProvider, Task<string?>> Withdraw(GameNightId night, PersonId person) => async sp =>
        (await sp.GetRequiredService<WithdrawFromNightScreen>().WithdrawAsync(night, person, null, Channel.OpenLink, Ct)).Refusal?.Code;

    private static Func<IServiceProvider, Task<string?>> Offer(GameNightId night, PersonId host, GameId game, int? number = null, bool preferred = false) => async sp =>
        (await sp.GetRequiredService<INominate>().NominateAsync(new NominateRequest(night, game, preferred, null, null, number), host, null, Channel.OpenLink, Ct)).Refusal?.Code;

    private Task<GameId[]> GamesAsync() => UseAsync(async sp =>
        (await sp.GetRequiredService<ISelectionQueries>().GetOfferedGamesAsync(app.Night, Ct)).Select(o => o.GameId).ToArray());

    [Fact]
    public async Task People_signing_up_together_never_pass_the_limit()
    {
        for (var round = 0; round < Rounds; round++)
        {
            var people = await NamesAsync(8);
            var night = await NightAsync(3);

            var answers = await TogetherAsync(people.Select(p => SignUp(night, p)));

            Assert.Equal(3, (await ComingAsync(night)).Length);
            Assert.Equal(3, answers.Count(a => a is null));
            Assert.All(answers.Where(a => a is not null), a => Assert.Equal("night-full", a));
        }
    }

    [Fact]
    public async Task One_person_signing_up_twice_together_is_coming_once()
    {
        for (var round = 0; round < Rounds; round++)
        {
            var person = await NameAsync();
            var night = await NightAsync(null);

            var answers = await TogetherAsync(Enumerable.Repeat(SignUp(night, person), 4));

            Assert.Equal([person], await ComingAsync(night));
            Assert.Equal(["already-registered", "already-registered", "already-registered", null], answers.OrderByDescending(a => a, StringComparer.Ordinal).ToArray());
        }
    }

    [Fact]
    public async Task People_joining_the_waiting_list_together_are_each_on_it_once_in_places_of_their_own()
    {
        for (var round = 0; round < Rounds; round++)
        {
            var people = await NamesAsync(4);
            var night = await NightAsync(1, await NameAsync());

            // Each asks twice, as two tabs or a double tap would.
            var answers = await TogetherAsync(people.Concat(people).Select(p => Wait(night, p)));

            var waiting = await WaitingAsync(night);
            Assert.Equal(people.OrderBy(p => p.Value), waiting.Select(w => w.Person).OrderBy(p => p.Value));
            Assert.Equal([1, 2, 3, 4], waiting.Select(w => w.Sequence).ToArray());
            Assert.Equal(4, answers.Count(a => a == "already-waiting"));
        }
    }

    [Fact]
    public async Task Places_freed_together_are_all_given_in_order()
    {
        for (var round = 0; round < Rounds; round++)
        {
            var coming = await NamesAsync(4);
            var waiting = await NamesAsync(5);
            var night = await NightAsync(4, coming);
            foreach (var person in waiting)
            {
                Assert.Null(await UseAsync(Wait(night, person)));
            }

            await TogetherAsync(coming.Select(p => Withdraw(night, p)));

            Assert.Equal(waiting[..4].OrderBy(p => p.Value), (await ComingAsync(night)).OrderBy(p => p.Value));
            Assert.Equal([waiting[4]], (await WaitingAsync(night)).Select(w => w.Person).ToArray());
        }
    }

    /// <summary>Whatever asks for the series' next nights at the same moment (the minute worker, another series being made), each has one.</summary>
    [Fact]
    public async Task Series_made_together_each_open_one_night()
    {
        for (var round = 0; round < Rounds; round++)
        {
            var from = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(Interlocked.Increment(ref _days));
            var ids = await TogetherAsync(Enumerable.Range(0, 4).Select(i => (Func<IServiceProvider, Task<Guid>>)(async sp =>
                (await sp.GetRequiredService<IScheduleNights>().CreateSeriesAsync(
                    new SeriesRequest($"Together {round}.{i}", from.DayOfWeek, 1, new TimeOnly(19, 0), new TimeOnly(23, 0), null, null, from, null, null), app.Alex, Ct)).Value!.Id)));

            foreach (var id in ids)
            {
                Assert.Equal(1, await UseAsync(sp => sp.GetRequiredService<GameNightsDbContext>().GameNights.CountAsync(n => n.SeriesId == id, Ct)));
                await UseAsync(sp => sp.GetRequiredService<IScheduleNights>().EndSeriesAsync(id, app.Alex, Ct));
            }
        }
    }

    /// <summary>Nobody nominates on a cancelled night, an organiser for someone else included.</summary>
    [Fact]
    public async Task A_cancelled_night_takes_no_nomination()
    {
        var game = (await GamesAsync())[0];
        var host = await NameAsync();
        var night = await NightAsync(null, host);
        Assert.True((await UseAsync(sp => sp.GetRequiredService<IScheduleNights>().CancelAsync(night, app.Alex, Ct))).IsSuccess);

        Assert.Equal("night-not-open", await UseAsync(Offer(night, host, game)));
        Assert.Equal("night-not-open", (await UseAsync(sp => sp.GetRequiredService<INominate>().NominateForAsync(
            new NominateRequest(night, game, false, null, null), host, app.Alex, Channel.SignedIn, Ct))).Refusal?.Code);
        Assert.Empty(await LiveAsync(night, host));
        // The answer the screens and assistants read says so too, to an organiser as to anyone.
        Assert.False((await app.Organiser.Get($"/api/game-nights/{night.Value}/host-call").Ok()).GetProperty("canNominate").GetBoolean());
    }

    /// <summary>Two people giving the same new name at once: one has it, the other is told it is taken.</summary>
    [Fact]
    public async Task The_same_new_name_given_together_is_taken_once()
    {
        for (var round = 0; round < Rounds; round++)
        {
            var name = $"Same{Guid.NewGuid():N}"[..14];
            var answers = await TogetherAsync(Enumerable.Range(0, 4).Select(_ => (Func<IServiceProvider, Task<string?>>)(async sp =>
                (await sp.GetRequiredService<IAddNameOnlyMember>().AddAsync(name, null, Channel.OpenLink, Ct)).Refusal?.Code)));

            Assert.Single(answers, a => a is null);
            Assert.All(answers.Where(a => a is not null), a => Assert.Equal("name-taken", a));
        }
    }

    [Fact]
    public async Task Games_a_host_offers_together_each_have_a_number_of_their_own()
    {
        var games = await GamesAsync();
        for (var round = 0; round < Rounds; round++)
        {
            var host = await NameAsync();
            var night = await NightAsync(null, host);

            // More than a host may bring, together: the limit holds and each game has its own number.
            var answers = await TogetherAsync(games.Take(5).Select(g => Offer(night, host, g)));

            var offered = await LiveAsync(night, host);
            Assert.Equal([1, 2, 3], offered.Select(o => o.Number).Order().ToArray());
            Assert.Equal(3, answers.Count(a => a is null));
            Assert.All(answers.Where(a => a is not null), a => Assert.Equal("nomination-limit", a));
        }
    }

    [Fact]
    public async Task Two_games_chosen_for_one_number_together_leave_one_game_there()
    {
        var games = await GamesAsync();
        for (var round = 0; round < Rounds; round++)
        {
            var host = await NameAsync();
            var night = await NightAsync(null, host);

            await TogetherAsync(games.Take(4).Select(g => Offer(night, host, g, number: 2, preferred: true)));

            var offered = Assert.Single(await LiveAsync(night, host));
            Assert.Equal((2, true), (offered.Number, offered.Preferred));
        }
    }

    /// <summary>Two whole saves of one ballot together: one of them is stored, whole, and neither fails, the first ballot included.</summary>
    [Fact]
    public async Task Two_saves_of_one_ballot_together_leave_one_of_them_whole()
    {
        var games = await GamesAsync();
        for (var round = 0; round < Rounds; round++)
        {
            var (host, voter) = (await NameAsync(), await NameAsync());
            var night = await NightAsync(null, host, voter);
            foreach (var game in games.Take(3))
            {
                Assert.Null(await UseAsync(Offer(night, host, game)));
            }

            Func<IServiceProvider, Task<BallotDto?>> Save(GameId pick, GameId ok, GameId no) => async sp =>
                (await sp.GetRequiredService<IRankOfferedGames>().CastAsync(night, voter, [pick], [ok], [no], app.Alex, Channel.Proxy, Ct)).Value;

            foreach (var _ in new[] { "the first ballot", "a changed one" })
            {
                var answers = await TogetherAsync([Save(games[0], games[1], games[2]), Save(games[1], games[2], games[0]), Save(games[2], games[0], games[1])]);

                Assert.All(answers, Assert.NotNull);
                var stored = (await UseAsync(sp => sp.GetRequiredService<ISelectionQueries>().GetBallotAsync(night, voter, Ct)))!;
                var i = Array.IndexOf(games, Assert.Single(stored.Ranks));
                Assert.Equal((games[(i + 1) % 3], games[(i + 2) % 3]), (Assert.Single(stored.Ok), Assert.Single(stored.No)));
            }
        }
    }

    /// <summary>A first BGG username's collection is recorded once, however many ask for it to be read as it is saved.</summary>
    [Fact]
    public async Task Asking_for_a_first_read_together_queues_one_collection()
    {
        for (var round = 0; round < Rounds; round++)
        {
            var person = await AccountAsync("simtogether");

            var answers = await TogetherAsync([RequestRead(person), RequestRead(person), RecordUsername(person, "simtogether"), RequestRead(person)]);

            Assert.All(answers, Assert.Null);
            Assert.Equal("simtogether", await UsernameReadAsync(person));
            await DeliverAsync();
            Assert.Equal("simtogether", await UsernameReadAsync(person));
        }
    }

    /// <summary>A claim is undone while the account asks for its collection to be read: both people have their own again.</summary>
    [Fact]
    public async Task Undoing_a_claim_as_a_read_is_asked_for_gives_both_their_collections_back()
    {
        for (var round = 0; round < Rounds; round++)
        {
            var (name, account) = (await NameAsync(), await AccountAsync("simaccount"));
            await TogetherAsync([RecordUsername(name, "simname"), RecordUsername(account, "simaccount")]);
            await UseAsync(async sp =>
            {
                await sp.GetServices<IDomainEventHandler<PeopleMerged>>().OfType<GameKnights.Library.Application.MoveMergedCollections>().Single()
                    .HandleAsync(new PeopleMerged(name, account, app.Alex, Channel.SignedIn), Ct);
                return true;
            });
            Assert.Null(await UsernameReadAsync(name));

            var answers = await TogetherAsync([RequestRead(account), async sp =>
            {
                await sp.GetServices<IDomainEventHandler<NameClaimUndone>>().OfType<GameKnights.Library.Application.UndoMergedCollections>().Single()
                    .HandleAsync(new NameClaimUndone(account, name, app.Alex), Ct);
                return null;
            }, RequestRead(account), RequestRead(account)]);

            Assert.All(answers, Assert.Null);
            Assert.Equal(("simname", "simaccount"), (await UsernameReadAsync(name), await UsernameReadAsync(account)));
        }
    }

    /// <summary>A new account that has just saved its first BGG username.</summary>
    private async Task<PersonId> AccountAsync(string username)
    {
        var name = $"Sim{Guid.NewGuid():N}"[..14];
        var person = new PersonId((await app.NewAccountAsync($"{name}@example.net", name)).Id);
        await DeliverAsync();
        var saved = await UseAsync(sp => sp.GetRequiredService<IMyAccount>().SaveAsync(person, name, username, Ct));
        Assert.True(saved.IsSuccess, saved.Refusal?.Code);
        return person;
    }

    private static Func<IServiceProvider, Task<string?>> RequestRead(PersonId person) => async sp =>
        (await sp.GetRequiredService<ISyncMemberCollections>().RequestAsync(person, Ct)).Refusal?.Code;

    private static Func<IServiceProvider, Task<string?>> RecordUsername(PersonId person, string username) => async sp =>
    {
        await sp.GetRequiredService<ISyncMemberCollections>().UsernameChangedAsync(person, username, Ct);
        return null;
    };

    private Task<string?> UsernameReadAsync(PersonId person) => UseAsync(async sp =>
        (await sp.GetRequiredService<ISyncMemberCollections>().GetStatusAsync(person, Ct))?.BggUsername);

    /// <summary>A name is merged into an account, and then given back, while others sign up and join the list: the limit holds and nobody is lost.</summary>
    [Fact]
    public async Task A_merge_and_its_undo_during_sign_ups_lose_nobody_and_keep_the_limit()
    {
        for (var round = 0; round < Rounds; round++)
        {
            var (name, account) = (await NameAsync(), await NameAsync());
            var night = await NightAsync(3, name, account);
            var others = await NamesAsync(6);

            Func<IServiceProvider, Task<string?>> Merge() => async sp =>
            {
                await sp.GetServices<IDomainEventHandler<PeopleMerged>>().OfType<GameKnights.GameNights.Application.RepointMergedRegistrations>().Single()
                    .HandleAsync(new PeopleMerged(name, account, app.Alex, Channel.SignedIn), Ct);
                return null;
            };
            Func<IServiceProvider, Task<string?>> Undo() => async sp =>
            {
                await sp.GetServices<IDomainEventHandler<NameClaimUndone>>().OfType<GameKnights.GameNights.Application.UndoMergedRegistrations>().Single()
                    .HandleAsync(new NameClaimUndone(account, name, app.Alex), Ct);
                return null;
            };

            var first = await TogetherAsync([Merge(), .. others[..3].Select(p => SignUp(night, p)), .. others[..3].Select(p => Wait(night, p))]);
            var coming = await ComingAsync(night);
            Assert.Contains(account, coming);
            Assert.DoesNotContain(name, coming);
            Assert.InRange(coming.Length, 1, 3);
            // Everyone who was told yes is on the night or on its list, once.
            var there = coming.Concat((await WaitingAsync(night)).Select(w => w.Person)).ToArray();
            Assert.Equal(there.Length, there.Distinct().Count());
            Assert.All(others[..3].Where((_, i) => first[1 + i] is null || first[4 + i] is null), p => Assert.Contains(p, there));

            var second = await TogetherAsync([Undo(), .. others[3..].Select(p => SignUp(night, p)), .. others[3..].Select(p => Wait(night, p))]);
            var after = await ComingAsync(night);
            Assert.Contains(name, after);
            Assert.Contains(account, after);
            // Both are back, so it may stand over its limit by the one place they shared, and never by more.
            Assert.InRange(after.Length, 2, 4);
            var thereAfter = after.Concat((await WaitingAsync(night)).Select(w => w.Person)).ToArray();
            Assert.Equal(thereAfter.Length, thereAfter.Distinct().Count());
            Assert.All(there.Concat(others[3..].Where((_, i) => second[1 + i] is null || second[4 + i] is null)), p => Assert.Contains(p, thereAfter));
        }
    }

    /// <summary>FR-009: a person withdrawing while hosting is refused, so nobody hosts without coming, whichever of the two is first.</summary>
    [Fact]
    public async Task Offering_a_game_while_withdrawing_never_leaves_a_host_who_is_not_coming()
    {
        var games = await GamesAsync();
        for (var round = 0; round < Rounds * 4; round++)
        {
            var host = await NameAsync();
            var night = await NightAsync(null, host);

            await TogetherAsync([Offer(night, host, games[0]), Withdraw(night, host)]);
            await DeliverAsync();

            var hosting = (await LiveAsync(night, host)).Length > 0;
            Assert.Equal(hosting, (await ComingAsync(night)).Contains(host));
        }
    }

    /// <summary>
    /// The moment that matters, made to happen: a game is offered, and its event delivered, right after the withdrawal has asked
    /// whether the person hosts and before it is saved.
    /// </summary>
    [Fact]
    public async Task A_game_offered_between_the_hosting_check_and_the_withdrawal_leaves_no_host_who_is_not_coming()
    {
        var host = await NameAsync();
        var night = await NightAsync(null, host);
        var game = (await GamesAsync())[0];
        Task<string?>? offer = null;

        await UseAsync(sp =>
        {
            var selection = AfterAsking.Wrap(sp.GetRequiredService<ISelectionQueries>(), async () =>
            {
                offer = Task.Run(() => UseAsync(Offer(night, host, game)), Ct);
                // Let in, it is saved at once; made to wait its turn, it is not, and the withdrawal goes on.
                if (await Task.WhenAny(offer, Task.Delay(TimeSpan.FromSeconds(2), Ct)) == offer)
                {
                    await DeliverAsync();
                }
            });
            return new WithdrawFromNightScreen(sp.GetRequiredService<IRegister>(), selection, sp.GetRequiredService<GameKnights.Membership.Contracts.IMembershipQueries>())
                .WithdrawAsync(night, host, null, Channel.OpenLink, Ct);
        });
        Assert.NotNull(offer);
        await offer;
        await DeliverAsync();

        Assert.Equal((await LiveAsync(night, host)).Length > 0, (await ComingAsync(night)).Contains(host));
    }

    /// <summary>Selection's queries, doing something once the offered games have been read.</summary>
    public class AfterAsking : System.Reflection.DispatchProxy
    {
        private ISelectionQueries _inner = null!;
        private Func<Task> _then = null!;

        public static ISelectionQueries Wrap(ISelectionQueries inner, Func<Task> then)
        {
            var proxy = Create<ISelectionQueries, AfterAsking>();
            ((AfterAsking)(object)proxy)._inner = inner;
            ((AfterAsking)(object)proxy)._then = then;
            return proxy;
        }

        protected override object? Invoke(System.Reflection.MethodInfo? targetMethod, object?[]? args)
        {
            var answer = targetMethod!.Invoke(_inner, args);
            return targetMethod.Name == nameof(ISelectionQueries.GetOfferedGamesAsync) ? Then((Task<IReadOnlyList<OfferedGameDto>>)answer!) : answer;
        }

        private async Task<IReadOnlyList<OfferedGameDto>> Then(Task<IReadOnlyList<OfferedGameDto>> answer)
        {
            var games = await answer;
            await _then();
            return games;
        }
    }

    private Task<OfferedHostDto[]> LiveAsync(GameNightId night, PersonId host) => UseAsync(async sp =>
        (await sp.GetRequiredService<ISelectionQueries>().GetOfferedGamesAsync(night, Ct)).SelectMany(o => o.Hosts).Where(h => h.Host == host).ToArray());
}
