using System.Text.Json;
using GameKnights.Api.Client.Screens;
using GameKnights.GameNights.Contracts;
using GameKnights.GameNights.Data;
using GameKnights.GameNights.Domain;
using GameKnights.Membership.Contracts;
using GameKnights.Notifications.Contracts;
using GameKnights.People.Contracts;
using GameKnights.Seating.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.Tests.Api.Club;

/// <summary>
/// Home in one answer (#45): each fact is what the page it comes from says, a part the caller's role does not allow is left
/// out, and what is only true in one phase is given only then. Its own club for each test, as they move the night on.
/// </summary>
public sealed class HomeApiTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    [Covers("GET", "/api/home")]
    public async Task Each_caller_gets_the_parts_their_role_allows_and_no_others()
    {
        await using var app = await ClubAsync();

        var visitor = await app.Anonymous.Get("/api/home").Ok();
        Assert.Equal(["welcome"], Parts(visitor));
        Assert.Equal(
            (await app.Anonymous.Get("/api/club/welcome?includeCurrentNight=true").Ok()).GetRawText(), visitor.GetProperty("welcome").GetRawText());

        var (newcomer, _) = await app.NewAccountAsync("not.joined@example.test", "Not Joined");
        Assert.Empty(Parts(await newcomer.Get("/api/home").Ok()));

        Assert.Equal(["forMember"], Parts(await app.Member.Get("/api/home").Ok()));
        Assert.Equal(["forMember", "forOrganiser"], Parts(await app.PlainOrganiser.Get("/api/home").Ok()));
        Assert.Equal(["forMember", "forOrganiser", "forSystemAdmin"], Parts(await app.SystemAdmin.Get("/api/home").Ok()));

        // A system admin who is no organiser gets no organiser's part.
        await app.SystemAdmin.Put($"/api/admin/system-admins/{app.Dana.Value}").Ok();
        Assert.Equal(["forMember", "forSystemAdmin"], Parts(await app.Member.Get("/api/home").Ok()));
        Assert.Equal(2, (await app.Member.Get("/api/home").Ok<HomeView>()).ForSystemAdmin!.SystemAdminCount);
    }

    [Fact]
    [Covers("GET", "/api/home")]
    public async Task Home_says_what_each_facts_own_page_says_as_the_night_moves_on()
    {
        await using var app = await ClubAsync();
        await UseAsync(app, async sp =>
        {
            var game = (await sp.GetRequiredService<ISelectionQueries>().GetOfferedGamesAsync(app.Night, Ct))[0].GameId;
            var past = Ok(await sp.GetRequiredService<IRecordPastNights>().RecordAsync(
                new PastNight(new DateOnly(2024, 3, 4), new TimeOnly(19, 0), new TimeOnly(23, 0), "Hall", 2, [app.Alex, app.Casey, app.Dana]), app.Alex, Ct));
            Ok(await sp.GetRequiredService<IRecordPastTables>().RecordAsync(past.Id, [new PastTable(game, app.Casey, 2, 4, [app.Casey, app.Dana])], app.Alex, Ct));
            Ok(await sp.GetRequiredService<IMyAccount>().SaveAsync(app.Dana, "Dana Player", "dana_plays", Ct));
            Ok(await sp.GetRequiredService<IRankOfferedGames>().CastAsync(app.Night, app.Blair, [], [], [], app.Blair, Channel.SignedIn, Ct, anyGame: true));
            // Not coming, so no picks of theirs show.
            Ok(await sp.GetRequiredService<IRegister>().WithdrawAsync(app.Night, app.Ellis, app.Ellis, Channel.SignedIn, Ct));
        });

        await SameAsTheirOwnPagesAsync(app);
        var voting = (await app.Host.Get("/api/home").Ok()).GetProperty("forMember").GetProperty("currentNight");
        Assert.True(voting.TryGetProperty("pickCount", out _) && voting.TryGetProperty("maxRanks", out _) && voting.TryGetProperty("anyGame", out _));
        Assert.False(voting.TryGetProperty("nominationCount", out _) || voting.TryGetProperty("table", out _));

        await UseAsync(app, async sp =>
        {
            var phases = sp.GetRequiredService<IControlPhases>();
            Ok(await phases.CloseAsync(app.Night, "Voting", app.Alex, Ct));
            Ok(await phases.ReopenAsync(app.Night, "HostCall", null, app.Alex, Ct));
        });
        await SameAsTheirOwnPagesAsync(app);
        var hostCall = (await app.Host.Get("/api/home").Ok()).GetProperty("forMember").GetProperty("currentNight");
        Assert.Equal(2, hostCall.GetProperty("nominationCount").GetInt32());
        Assert.False(hostCall.TryGetProperty("pickCount", out _) || hostCall.TryGetProperty("maxRanks", out _) || hostCall.TryGetProperty("anyGame", out _));

        await UseAsync(app, async sp =>
        {
            Ok(await sp.GetRequiredService<IControlPhases>().CloseAsync(app.Night, "HostCall", app.Alex, Ct));
            var arrange = sp.GetRequiredService<IArrangeSeating>();
            Ok(await arrange.BuildAsync(app.Night, "Borda", null, app.Alex, Ct));
            Ok(await arrange.PublishAsync(app.Night, app.Alex, Ct));
        });
        await SameAsTheirOwnPagesAsync(app);
        Assert.NotNull((await app.Host.Get("/api/home").Ok<HomeView>()).ForMember!.CurrentNight!.Table);

        await UseAsync(app, async sp =>
        {
            foreach (var coming in await sp.GetRequiredService<IGameNightQueries>().GetUpcomingAsync(Ct))
            {
                Ok(await sp.GetRequiredService<IScheduleNights>().CancelAsync(coming.Id, app.Alex, Ct));
            }
        });
        var none = await app.SystemAdmin.Get("/api/home").Ok();
        Assert.False(none.GetProperty("forMember").TryGetProperty("currentNight", out _));
        Assert.False(none.GetProperty("forOrganiser").TryGetProperty("picked", out _));
        Assert.False((await app.Anonymous.Get("/api/home").Ok()).GetProperty("welcome").TryGetProperty("currentNightDate", out _));
    }

    /// <summary>"Last:" is the last night held: a cancelled one since, which Past nights lists first, is not it.</summary>
    [Fact]
    [Covers("GET", "/api/home")]
    public async Task The_last_night_is_the_last_one_held_and_not_a_cancelled_one_after_it()
    {
        await using var app = await ClubAsync();
        var (held, off) = (new DateOnly(2024, 3, 4), new DateOnly(2024, 3, 11));
        await UseAsync(app, async sp =>
        {
            foreach (var date in new[] { held, off })
            {
                Ok(await sp.GetRequiredService<IRecordPastNights>().RecordAsync(
                    new PastNight(date, new TimeOnly(19, 0), new TimeOnly(23, 0), "Hall", 2, [app.Alex, app.Casey]), app.Alex, Ct));
            }

            var db = sp.GetRequiredService<GameNightsDbContext>();
            Assert.Equal(1, await db.GameNights.Where(n => n.Date == off)
                .ExecuteUpdateAsync(n => n.SetProperty(x => x.Status, GameNightStatus.Cancelled), Ct));
        });

        Assert.Equal(off, (await app.Member.Get("/api/past-nights").Ok<PastNightsView>()).Nights[0].Date);
        Assert.Equal(held, (await app.Member.Get("/api/home").Ok<HomeView>()).ForMember!.LastNight!.Date);
    }

    /// <summary>Every fact Home gives these people, against the operation of the page it is about.</summary>
    private static async Task SameAsTheirOwnPagesAsync(ApiApp app)
    {
        foreach (var who in new[] { app.Alex, app.Blair, app.Casey, app.Dana, app.Ellis })
        {
            var client = app.As(who);
            var home = await client.Get("/api/home").Ok<HomeView>();
            var member = home.ForMember!;
            var nights = await client.Get("/api/me/nights").Ok<AttendeeNightsView>();
            Assert.Equal((nights.SignedInAs, nights.Nights.Count(n => n.VotingOpen || n.HostCallOpen)), (member.PersonId, member.NightsWithOpenPhase));
            Assert.Equal((await client.Get("/api/me/account").Ok<MyAccountView>()).BggUsername, member.BggUsername);
            var last = (await client.Get("/api/past-nights").Ok<PastNightsView>()).Nights[0];
            Assert.Equal(new LastNightView(last.Date, last.Tables.Count), member.LastNight);

            var (listed, night) = (nights.Nights[0], member.CurrentNight!);
            Assert.Equal((listed.GameNightId, listed.Date, listed.Registered, listed.Capacity, listed.TablesPublished), (night.GameNightId, night.Date, night.Registered, night.Capacity, night.TablesPublished));
            Assert.Equal(listed.Phases, night.Phases);

            var full = await client.Get($"/api/me/nights/{listed.GameNightId}").Ok<OpenLinkView>();
            var mine = full.Participants!.FirstOrDefault(p => p.Id == who.Value);
            Assert.Equal(
                listed.VotingOpen ? (mine?.Picks.Count ?? 0, full.MaxRanks, mine?.AnyGame ?? false) : (null, null, null),
                ((int?)night.PickCount, (int?)night.MaxRanks, (bool?)night.AnyGame));
            Assert.Equal(listed.HostCallOpen ? (await client.Get("/api/host-call").Ok<HostCallView>()).Mine.Count : null, night.NominationCount);
            var table = (await client.Get($"/api/me/nights/{listed.GameNightId}/table").Ok<MyTableView>()).Table;
            Assert.Equal(table is null ? null : new HomeTableView(table.TableNo, table.GameName), night.Table);

            if (home.ForOrganiser is { } organiser)
            {
                var members = await client.Get("/api/members").Ok<MembersView>();
                List<MemberView> everyone = [.. members.Accounts, .. members.NameOnly];
                Assert.Equal(
                    ((int?)(await client.Get("/api/dashboard").Ok<DashboardView>()).Picked, everyone.Count, everyone.Count(m => m.IsNew)),
                    (organiser.Picked, organiser.MemberCount, organiser.NewcomerCount));
            }

            if (home.ForSystemAdmin is { } admin)
            {
                Assert.Equal((await client.Get("/api/club/email").Ok<EmailSetupView>()).On, admin.EmailOn);
                Assert.Equal((await client.Get("/api/admin/system-admins").Ok<SystemAdminsView>()).Admins.Count, admin.SystemAdminCount);
                Assert.Equal(await client.Get("/api/admin/backups/schedule").Ok<BackupScheduleView>(), admin.BackupSchedule);
            }
        }
    }

    private static string[] Parts(JsonElement home) => [.. home.EnumerateObject().Select(p => p.Name)];

    private static async Task<ApiApp> ClubAsync()
    {
        var app = new ApiApp();
        await app.InitializeAsync();
        return app;
    }

    private static async Task UseAsync(ApiApp app, Func<IServiceProvider, Task> act)
    {
        using var scope = app.Services.CreateScope();
        await act(scope.ServiceProvider);
        await app.Services.GetRequiredService<GameKnights.Workers.Dispatch.OutboxDispatcher>().DispatchPendingAsync(Ct);
    }

    private static T Ok<T>(Result<T> r) => r.IsSuccess ? r.Value! : throw new InvalidOperationException(r.Refusal!.Message);
}
