using GameKnights.GameNights.Contracts;
using GameKnights.Library.Application;
using GameKnights.Library.Data;
using GameKnights.Library.Domain;
using GameKnights.People.Contracts;
using GameKnights.Seating.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.Tests.Integration;

/// <summary>#45: what is asked for many nights in one query is what each night answers by itself.</summary>
public sealed class ManyNightsInOneQueryTests(ClubApp app) : IClassFixture<ClubApp>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Each_night_gets_its_own_answer_however_many_nights_are_asked_for()
    {
        using var scope = app.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var nights = sp.GetRequiredService<IGameNightQueries>();
        var selection = sp.GetRequiredService<ISelectionQueries>();
        var seating = sp.GetRequiredService<ISeatingQueries>();
        var schedule = sp.GetRequiredService<IScheduleNights>();
        var organiser = app.Accounts["Alex Organiser"];
        var day = DateOnly.FromDateTime(DateTime.UtcNow);

        async Task<GameNightId> NewNight(int inDays, int? capacity = null)
        {
            var made = await schedule.CreateOneOffAsync(new OneOffNightRequest(day.AddDays(inDays), new TimeOnly(19, 0), null, "Test", null, capacity), organiser, Ct);
            Assert.True(made.IsSuccess, made.Refusal?.Message);
            return made.Value!.Id;
        }

        async Task<PersonId> Person(string name) =>
            (await sp.GetRequiredService<IAddNameOnlyMember>().AddAsync(name, null, Channel.OpenLink, Ct)).Value!.Id;

        var register = sp.GetRequiredService<IRegister>();
        async Task Come(GameNightId night, PersonId person)
        {
            var r = await register.RegisterAsync(night, person, null, Channel.OpenLink, Ct);
            Assert.True(r.IsSuccess, r.Refusal?.Message);
        }

        var empty = await NewNight(60);
        var full = await NewNight(61, 1);
        var cancelled = await NewNight(62);
        var (first, second, left) = (await Person("Many One"), await Person("Many Two"), await Person("Many Three"));
        await Come(full, first);
        var waits = await register.WaitForPlaceAsync(full, second, null, Channel.OpenLink, Ct);
        Assert.True(waits.IsSuccess, waits.Refusal?.Message);
        await Come(cancelled, second);
        Assert.True((await schedule.CancelAsync(cancelled, organiser, Ct)).IsSuccess);
        await Come(app.Night, left);
        await app.DeliverAsync();
        // Not delivered: the withdrawal is still on its way to Selection.
        Assert.True((await register.WithdrawAsync(app.Night, left, null, Channel.OpenLink, Ct)).IsSuccess);

        var past = await sp.GetRequiredService<IRecordPastNights>().RecordAsync(
            new PastNight(new DateOnly(2016, 3, 7), new TimeOnly(19, 0), new TimeOnly(22, 0), "Hall", 1, [organiser, first]), organiser, Ct);
        Assert.True((await sp.GetRequiredService<IRecordPastTables>().RecordAsync(
            past.Value!.Id, [new PastTable(app.Offered[0], organiser, 2, 4, [organiser, first])], organiser, Ct)).IsSuccess);

        var unknown = GameNightId.New();
        GameNightId[] five = [app.Night, empty, full, cancelled, past.Value.Id, unknown];
        // Far more than the 32,766 values SQLite takes in one command.
        GameNightId[] ids = [.. five, .. Enumerable.Range(0, 40_000).Select(_ => GameNightId.New())];

        var registrations = await nights.GetRegistrationsAsync(ids, Ct);
        var waiting = await nights.GetWaitingListAsync(ids, Ct);
        var withdrawals = await nights.GetWithdrawalsOnTheirWayAsync(ids, Ct);
        var phases = await selection.GetPhasesAsync(ids, Ct);
        var offered = await selection.GetOfferedGamesAsync(ids, Ct);
        var ballots = await selection.GetBallotsAsync(ids, Ct);
        var hosts = await selection.GetHostsAsync(ids, Ct);
        var tables = await seating.GetPublishedAsync(ids, Ct);
        var withTables = await seating.GetNightsWithPublishedTablesAsync(ids, Ct);

        Assert.All(new[] { registrations.Count, waiting.Count, withdrawals.Count, phases.Count, offered.Count, ballots.Count }, n => Assert.Equal(ids.Length, n));
        foreach (var id in five)
        {
            Assert.Equivalent(await nights.GetRegistrationsAsync(id, Ct), registrations[id], strict: true);
            Assert.Equal(registrations[id].Count, await nights.CountRegistrationsAsync(id, Ct));
            Assert.Equivalent(await nights.GetWaitingListAsync(id, Ct), waiting[id], strict: true);
            Assert.Equivalent(await nights.GetWithdrawalsOnTheirWayAsync(id, Ct), withdrawals[id], strict: true);
            Assert.Equivalent(await selection.GetPhasesAsync(id, Ct), phases[id], strict: true);
            Assert.Equivalent(await selection.GetOfferedGamesAsync(id, Ct), offered[id], strict: true);
            Assert.Equivalent(await selection.GetBallotsAsync(id, Ct), ballots[id], strict: true);

            // What is asked for alone is what the whole night's offered games and ballots say.
            Assert.Equal(offered[id].SelectMany(o => o.Hosts).Select(h => h.Host).ToHashSet(), hosts[id].ToHashSet());
            Assert.Equal(await selection.GetHostsAsync(id, Ct), hosts[id]);
            Assert.Equal(offered[id].Select(o => new RankedCount(o.GameId.Value, ballots[id].Count(b => b.Ranks.Contains(o.GameId)))), await selection.GetRankedCountsAsync(id, Ct));
            Assert.Equal(ballots[id].Where(b => b.HasChosen).Select(b => b.PersonId), await selection.GetPeopleWhoHaveChosenAsync(id, Ct));
            foreach (var person in (PersonId[])[first, second, left, organiser, .. hosts[id], .. ballots[id].Select(b => b.PersonId)])
            {
                Assert.Equal(registrations[id].Any(r => r.PersonId == person), await nights.IsRegisteredAsync(id, person, Ct));
                // A ballot read by itself leaves out games no longer offered; none has been withdrawn here.
                Assert.Equivalent(ballots[id].FirstOrDefault(b => b.PersonId == person), await selection.GetBallotAsync(id, person, Ct), strict: true);
            }

            Assert.Equivalent(await seating.GetPublishedAsync(id, Ct), tables.GetValueOrDefault(id), strict: true);
            Assert.Equal(tables.GetValueOrDefault(id)?.Count, await seating.CountPublishedTablesAsync(id, Ct));
        }

        Assert.Equal([first], registrations[full].Select(r => r.PersonId));
        Assert.Equal([second], waiting[full].Select(r => r.PersonId));
        Assert.Equal([second], registrations[cancelled].Select(r => r.PersonId));
        Assert.Equal([left], withdrawals[app.Night].Keys);
        Assert.DoesNotContain(left, registrations[app.Night].Select(r => r.PersonId));
        Assert.NotEmpty(offered[app.Night]);
        Assert.NotEmpty(ballots[app.Night]);
        Assert.Empty(registrations[empty]);
        Assert.Empty(offered[empty]);
        Assert.Equal([past.Value.Id], tables.Keys);
        Assert.Equal([past.Value.Id], withTables);

        Assert.Empty(await nights.GetRegistrationsAsync(Array.Empty<GameNightId>(), Ct));
        Assert.Empty(await selection.GetBallotsAsync(Array.Empty<GameNightId>(), Ct));
        Assert.Empty(await seating.GetPublishedAsync(Array.Empty<GameNightId>(), Ct));
    }

    [Fact]
    public async Task Past_nights_come_a_page_at_a_time_and_one_night_knows_its_neighbours()
    {
        using var scope = app.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var nights = sp.GetRequiredService<IGameNightQueries>();
        var organiser = app.Accounts["Alex Organiser"];
        var from = new DateOnly(2012, 1, 2);
        for (var i = 0; i < 60; i++)
        {
            var made = await sp.GetRequiredService<IRecordPastNights>().RecordAsync(
                new PastNight(from.AddDays(7 * i), new TimeOnly(19, 0), new TimeOnly(22, 0), "Hall", 1, [organiser]), organiser, Ct);
            Assert.True(made.IsSuccess, made.Refusal?.Message);
        }

        var all = await nights.GetPastAsync(Ct);
        var (page2, years) = await nights.FindPastAsync(null, false, 2, 25, true, Ct);
        Assert.Equal(all.Skip(25).Take(25).Select(n => n.Date), page2.Items.Select(n => n.Date));
        Assert.Equal((all.Count, 2, 25), (page2.Total, page2.Page, page2.PageSize));
        Assert.Equal(all.Select(n => n.Date.Year).Distinct(), years);

        var (last, noYears) = await nights.FindPastAsync(2012, false, 99, 50, false, Ct);
        Assert.Null(noYears);
        Assert.Equal(all.Where(n => n.Date.Year == 2012).Skip(50).Select(n => n.Date), last.Items.Select(n => n.Date));
        Assert.Equal(2, last.Page);

        var (everyNight, _) = await nights.FindPastAsync(null, false, null, null, false, Ct);
        Assert.Equal(all.Select(n => n.Id.Value).Order(), everyNight.Items.Select(n => n.Id.Value).Order());
        Assert.DoesNotContain((await nights.FindPastAsync(null, true, null, null, false, Ct)).Nights.Items, n => n.Status != GameNightStatusDto.Cancelled);
        Assert.Empty((await nights.FindPastAsync(0, false, null, null, false, Ct)).Nights.Items);

        var held = all.Where(n => n.Status != GameNightStatusDto.Cancelled).Select(n => n.Date).ToList();
        Assert.Equal(held.Max(), (await nights.GetLastNightAsync(Ct))!.Date);
        var one = (await nights.GetPastNightAsync(from.AddDays(7), Ct))!.Value;
        Assert.Equal((from.AddDays(7), from, from.AddDays(14)), (one.Night.Date, one.Previous!.Value, one.Next!.Value));
        Assert.Null(await nights.GetPastNightAsync(from.AddDays(1), Ct));
        Assert.Null(await nights.GetPastNightAsync(DateOnly.FromDateTime(DateTime.UtcNow).AddDays(30), Ct));
    }

    [Fact]
    public async Task The_minute_worker_loads_only_the_collections_that_are_due()
    {
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<GamesDbContext>();
        var store = new MemberCollectionRepository(db);
        var now = DateTimeOffset.UtcNow.AddYears(-10);
        var later = PersonId.New();
        PersonId[] due = [PersonId.New(), PersonId.New(), PersonId.New()];
        store.Add(MemberCollection.Start(later, "later", now.AddMinutes(1)));
        for (var i = 0; i < due.Length; i++)
        {
            // Another offset from UTC, so text order is not time order.
            store.Add(MemberCollection.Start(due[i], $"due{i}", now.AddMinutes(-10 + i).ToOffset(TimeSpan.FromHours(5 * i))));
        }

        await store.SaveAsync(Ct);
        db.ChangeTracker.Clear();

        Assert.Equal(due.Take(2), (await store.GetDueAsync(now, 2, Ct)).Select(c => c.PersonId));
        Assert.Equal(2, db.ChangeTracker.Entries<MemberCollection>().Count());
    }
}
