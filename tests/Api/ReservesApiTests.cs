using System.Net;
using System.Text.Json;
using GameKnights.GameNights.Contracts;
using GameKnights.People.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.Tests.Api;

/// <summary>
/// The Reserves List (#113, User Story 4; contracts/api.md): on a full night a member joins the reserves; the first
/// reserve gets the next place at once; a host can't withdraw themself (409 hosting) but an organiser can withdraw them.
/// </summary>
public sealed class ReservesApiTests(ApiApp app) : IClassFixture<ApiApp>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private string NightPage(GameNightId night) => $"/api/n/{Uri.EscapeDataString(app.ClubLink)}/nights/{night.Value}";

    private async Task<T> UseAsync<T>(Func<IServiceProvider, Task<T>> use)
    {
        using var scope = app.Services.CreateScope();
        return await use(scope.ServiceProvider);
    }

    /// <summary>Signs up a new name-only member (by an organiser) and sets the night's limit to the number coming: it is full.</summary>
    private async Task<PersonId> FillAsync(GameNightId night)
    {
        var filler = await UseAsync(async sp =>
        {
            var person = (await sp.GetRequiredService<IAddNameOnlyMember>().AddAsync($"Filler {Guid.NewGuid():N}"[..14], null, Channel.OpenLink, Ct)).Value!;
            Assert.True((await sp.GetRequiredService<IRegister>().RegisterAsync(night, person.Id, app.Alex, Channel.Proxy, Ct)).IsSuccess);
            return person.Id;
        });
        var coming = await UseAsync(async sp => (await sp.GetRequiredService<IGameNightQueries>().GetAsync(night, Ct))!.Registered);
        await app.Organiser.Put($"/api/game-nights/{night.Value}/settings", new { capacity = coming }).Ok();
        return filler;
    }

    private static Guid[] Ids(JsonElement list) => list.EnumerateArray().Select(p => p.GetProperty("id").GetGuid()).ToArray();

    [Fact]
    [Covers("POST", "/api/nights/{nightId:guid}/reserves")]
    public async Task On_a_full_night_a_member_joins_the_reserves_and_gets_the_place_that_frees_up_at_once()
    {
        var night = app.NextNight;
        var filler = await FillAsync(night);

        await app.Member.Put($"/api/me/nights/{night.Value}/registration", new { }).Refused(HttpStatusCode.Conflict, "night-full");
        await app.Member.Post($"/api/nights/{night.Value}/reserves", new { }).NoContent();
        await app.Member.Post($"/api/nights/{night.Value}/reserves", new { }).Refused(HttpStatusCode.Conflict, "already-reserve");

        var page = await app.Member.Get(NightPage(night)).Ok();
        Assert.Equal([app.Dana.Value], Ids(page.GetProperty("reserves")));
        Assert.True(page.GetProperty("isReserve").GetBoolean());
        Assert.False(page.GetProperty("canJoinReserves").GetBoolean());
        var sheet = await app.Member.Get($"/api/nights/{night.Value}/sheet").Ok();
        Assert.Equal([app.Dana.Value], Ids(sheet.GetProperty("reserves")));

        // While voting is open (FR-008), a place that frees up goes to Dana at once and the list is empty.
        foreach (var action in new[] { "open", "reopen" })
        {
            using var r = await app.Organiser.Post($"/api/game-nights/{night.Value}/phases/Voting/{action}", new { });
        }

        Assert.True(await UseAsync(sp => sp.GetRequiredService<INightVotingState>().IsVotingOpenAsync(night, Ct)));
        await app.Organiser.Delete($"{NightPage(night)}/registrations/{filler.Value}").Ok();
        var after = await UseAsync(async sp => (
            Coming: (await sp.GetRequiredService<IGameNightQueries>().GetRegistrationsAsync(night, Ct)).Select(r => r.PersonId).ToList(),
            Reserves: await sp.GetRequiredService<IGameNightQueries>().GetReservesAsync(night, Ct)));
        Assert.Contains(app.Dana, after.Coming);
        Assert.Empty(after.Reserves);
    }

    [Fact]
    [Covers("POST", "/api/nights/{nightId:guid}/reserves")]
    public async Task A_night_with_room_takes_no_reserves_and_nobody_known_is_asked_for_a_name()
    {
        // Someone known only by this browser's club-link cookie, not coming yet.
        var newcomer = await UseAsync(async sp => (await sp.GetRequiredService<IAddNameOnlyMember>().AddAsync($"New {Guid.NewGuid():N}"[..12], null, Channel.OpenLink, Ct)).Value!.Id);
        var browser = app.NewClient();
        using (await browser.Get($"/attend/remember?link={Uri.EscapeDataString(app.ClubLink)}&person={newcomer.Value}")) { }
        await app.Organiser.Put($"/api/game-nights/{app.Night.Value}/settings", new { capacity = 0 }).Ok();
        await browser.Post($"/api/nights/{app.Night.Value}/reserves", new { }).Refused(HttpStatusCode.Conflict, "not-full");
        await app.Anonymous.Post($"/api/nights/{app.Night.Value}/reserves", new { }).Refused(HttpStatusCode.Unauthorized, "sign-in-or-name-required");
    }

    [Fact]
    [Covers("POST", "/api/nights/{nightId:guid}/reserves")]
    public async Task A_reserve_who_withdraws_leaves_the_list()
    {
        var night = app.NextNight;
        await FillAsync(night);
        await app.As(app.Blair).Post($"/api/nights/{night.Value}/reserves", new { }).NoContent();

        await app.As(app.Blair).Delete($"/api/me/nights/{night.Value}/registration").Ok();
        Assert.Empty(await UseAsync(sp => sp.GetRequiredService<IGameNightQueries>().GetReservesAsync(night, Ct)));
    }

    [Fact]
    public async Task A_host_cant_withdraw_themself_but_an_organiser_can_withdraw_them()
    {
        var night = app.Night;
        await UseAsync(async sp =>
        {
            var game = (await sp.GetRequiredService<ISelectionQueries>().GetOfferedGamesAsync(night, Ct))[0].GameId;
            var nominated = await sp.GetRequiredService<INominate>()
                .NominateForAsync(new NominateRequest(night, game, false, null, null), app.Casey, app.Alex, Channel.SignedIn, Ct);
            Assert.True(nominated.IsSuccess, nominated.Refusal?.Message);
            await sp.GetRequiredService<IRegister>().RegisterAsync(night, app.Casey, app.Alex, Channel.Proxy, Ct);
            return true;
        });

        await app.Host.Delete($"/api/me/nights/{night.Value}/registration").Refused(HttpStatusCode.Conflict, "hosting");
        await app.Organiser.Delete($"{NightPage(night)}/registrations/{app.Casey.Value}").Ok();
        Assert.DoesNotContain(app.Casey, await UseAsync(async sp => (await sp.GetRequiredService<IGameNightQueries>().GetRegistrationsAsync(night, Ct)).Select(r => r.PersonId).ToList()));
    }

    /// <summary>FR-009: an organiser hosting is refused too, by every way of taking themself off; another organiser can do it.</summary>
    [Fact]
    public async Task An_organiser_cant_withdraw_themself_while_hosting_but_another_organiser_can()
    {
        var night = app.Night;
        await UseAsync(async sp =>
        {
            Assert.Contains((await sp.GetRequiredService<ISelectionQueries>().GetOfferedGamesAsync(night, Ct)).SelectMany(o => o.Hosts), h => h.Host == app.Alex);
            await sp.GetRequiredService<IRegister>().RegisterAsync(night, app.Alex, app.Blair, Channel.Proxy, Ct);
            return true;
        });

        await app.Organiser.Delete($"/api/me/nights/{night.Value}/registration").Refused(HttpStatusCode.Conflict, "hosting");
        await app.Organiser.Delete($"{NightPage(night)}/registrations/{app.Alex.Value}").Refused(HttpStatusCode.Conflict, "hosting");
        await app.Organiser.Put($"/api/game-nights/{night.Value}/registrations/{app.Alex.Value}", new { registered = false }).Refused(HttpStatusCode.Conflict, "hosting");

        await app.PlainOrganiser.Put($"/api/game-nights/{night.Value}/registrations/{app.Alex.Value}", new { registered = false }).Ok();
        Assert.DoesNotContain(app.Alex, await UseAsync(async sp => (await sp.GetRequiredService<IGameNightQueries>().GetRegistrationsAsync(night, Ct)).Select(r => r.PersonId).ToList()));
    }

    /// <summary>
    /// The Web host calls the API for a name-only member with a sealed header, never the browser's cookie: the Night page
    /// then knows a reserve. An unsealed id, or one sealed with a club link that is no longer current, names nobody.
    /// </summary>
    [Fact]
    public async Task The_Night_page_knows_a_name_only_reserve_by_the_web_hosts_sealed_name_and_trusts_no_other()
    {
        var night = await UseAsync(async sp => (await sp.GetRequiredService<IScheduleNights>().CreateOneOffAsync(
            new OneOffNightRequest(DateOnly.FromDateTime(DateTime.UtcNow).AddDays(152), new TimeOnly(19, 0), null, "Sealed reserve", null, null), app.Alex, Ct)).Value!.Id);
        await FillAsync(night);
        var reserve = await UseAsync(async sp => (await sp.GetRequiredService<IAddNameOnlyMember>().AddAsync($"Sea{Guid.NewGuid():N}"[..12], null, Channel.OpenLink, Ct)).Value!.Id);
        Assert.True((await UseAsync(sp => sp.GetRequiredService<IRegister>().JoinReservesAsync(night, reserve, app.Alex, Channel.Proxy, Ct))).IsSuccess);

        var protection = app.Services.GetRequiredService<Microsoft.AspNetCore.DataProtection.IDataProtectionProvider>();
        async Task<bool> IsReserveAsync(string header)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(NightPage(night), UriKind.Relative));
            request.Headers.Add(ForwardedCaller.Header, header);
            using var response = await app.Anonymous.SendAsync(request, Ct);
            using var page = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
            return page.RootElement.GetProperty("isReserve").GetBoolean();
        }

        Assert.True(await IsReserveAsync(GameKnights.Web.Api.ForwardBrowser.Seal(protection, ForwardedCaller.AttendeeKey(reserve.Value, app.ClubLink))));
        Assert.False(await IsReserveAsync(ForwardedCaller.AttendeeKey(reserve.Value, app.ClubLink)));
        Assert.False(await IsReserveAsync(reserve.Value.ToString()));
        Assert.False(await IsReserveAsync(GameKnights.Web.Api.ForwardBrowser.Seal(protection, ForwardedCaller.AttendeeKey(reserve.Value, "an-old-link"))));
        Assert.False((await app.Anonymous.Get(NightPage(night)).Ok()).GetProperty("isReserve").GetBoolean());
    }

    [Fact]
    [Covers("POST", "/api/nights/{nightId:guid}/reserves")]
    public async Task Once_voting_has_closed_a_place_that_frees_up_moves_nobody_up()
    {
        var night = app.Night;
        var filler = await FillAsync(night);
        var reserve = await UseAsync(async sp => (await sp.GetRequiredService<IAddNameOnlyMember>().AddAsync($"Res {Guid.NewGuid():N}"[..12], null, Channel.OpenLink, Ct)).Value!.Id);
        Assert.True((await UseAsync(sp => sp.GetRequiredService<IRegister>().JoinReservesAsync(night, reserve, app.Alex, Channel.Proxy, Ct))).IsSuccess);
        using (var closed = await app.Organiser.Post($"/api/game-nights/{night.Value}/phases/Voting/close", new { }))
        {
            Assert.True(closed.IsSuccessStatusCode, await closed.Content.ReadAsStringAsync(Ct));
        }

        await app.Organiser.Delete($"{NightPage(night)}/registrations/{filler.Value}").Ok();

        var after = await UseAsync(async sp => (
            Coming: (await sp.GetRequiredService<IGameNightQueries>().GetRegistrationsAsync(night, Ct)).Select(r => r.PersonId).ToList(),
            Reserves: await sp.GetRequiredService<IGameNightQueries>().GetReservesAsync(night, Ct)));
        Assert.DoesNotContain(reserve, after.Coming);
        Assert.Equal([reserve], after.Reserves.Select(r => r.PersonId).ToArray());

        // The freed place is kept for the reserves (FR-008): a new name or anyone not a reserve is refused it, by register
        // or by join; the list stays offered on the page; an organiser can still sign anyone up.
        await app.Anonymous.Post($"{NightPage(night)}/registrations", new { name = $"Late {Guid.NewGuid():N}"[..13] }).Refused(HttpStatusCode.Conflict, "night-full");
        var outsider = await UseAsync(async sp => (await sp.GetRequiredService<IAddNameOnlyMember>().AddAsync($"Out {Guid.NewGuid():N}"[..12], null, Channel.OpenLink, Ct)).Value!.Id);
        await app.Anonymous.Post($"{NightPage(night)}/registrations", new { personId = outsider.Value }).Refused(HttpStatusCode.Conflict, "night-full");
        var page = await app.Anonymous.Get(NightPage(night)).Ok();
        Assert.Equal([reserve.Value], Ids(page.GetProperty("reserves")));
        Assert.True(page.GetProperty("canJoinReserves").GetBoolean());
        Assert.True((await UseAsync(sp => sp.GetRequiredService<IRegister>().RegisterAsync(night, outsider, app.Alex, Channel.Proxy, Ct))).IsSuccess);
        await app.Organiser.Delete($"{NightPage(night)}/registrations/{outsider.Value}").Ok();

        // Raising the limit moves nobody up either.
        await app.Organiser.Put($"/api/game-nights/{night.Value}/settings", new { capacity = 0 }).Ok();
        Assert.Single(await UseAsync(sp => sp.GetRequiredService<IGameNightQueries>().GetReservesAsync(night, Ct)));

        // Once the list is empty, anyone may take a free place.
        Assert.True((await UseAsync(sp => sp.GetRequiredService<IRegister>().WithdrawAsync(night, reserve, app.Alex, Channel.Proxy, Ct))).IsSuccess);
        await app.Anonymous.Post($"{NightPage(night)}/registrations", new { personId = outsider.Value }).Ok();
    }

    [Fact]
    public async Task When_voting_reopens_the_first_reserve_gets_the_place_kept_for_them()
    {
        // A night of its own: closing its voting touches no other test's night.
        var night = await UseAsync(async sp =>
        {
            var opened = await sp.GetRequiredService<IScheduleNights>().CreateOneOffAsync(
                new OneOffNightRequest(DateOnly.FromDateTime(DateTime.UtcNow).AddDays(150), new TimeOnly(19, 0), null, "Reopen reserves", null, null), app.Alex, Ct);
            Assert.True(opened.IsSuccess, opened.Refusal?.Message);
            return opened.Value!.Id;
        });
        var filler = await FillAsync(night);
        var reserve = await UseAsync(async sp => (await sp.GetRequiredService<IAddNameOnlyMember>().AddAsync($"Reo{Guid.NewGuid():N}"[..12], null, Channel.OpenLink, Ct)).Value!.Id);
        Assert.True((await UseAsync(sp => sp.GetRequiredService<IRegister>().JoinReservesAsync(night, reserve, app.Alex, Channel.Proxy, Ct))).IsSuccess);
        await app.Organiser.Post($"/api/game-nights/{night.Value}/phases/Voting/close", new { until = (DateTimeOffset?)null }).Ok();
        await app.Organiser.Delete($"{NightPage(night)}/registrations/{filler.Value}").Ok();
        Assert.Single(await UseAsync(sp => sp.GetRequiredService<IGameNightQueries>().GetReservesAsync(night, Ct)));

        await app.Organiser.Post($"/api/game-nights/{night.Value}/phases/Voting/reopen", new { until = DateTimeOffset.UtcNow.AddDays(2) }).Ok();

        var after = await UseAsync(async sp => (
            Coming: (await sp.GetRequiredService<IGameNightQueries>().GetRegistrationsAsync(night, Ct)).Select(r => r.PersonId).ToList(),
            Reserves: await sp.GetRequiredService<IGameNightQueries>().GetReservesAsync(night, Ct)));
        Assert.Contains(reserve, after.Coming);
        Assert.Empty(after.Reserves);
    }

    /// <summary>The audit trail says who joined, left or was taken off the Reserves List, and marks an organiser acting for someone.</summary>
    [Fact]
    [Covers("GET", "/api/audit")]
    public async Task The_audit_trail_records_each_change_to_the_Reserves_List()
    {
        var night = app.NextNight;
        await FillAsync(night);
        var name = $"Aud{Guid.NewGuid():N}"[..12];
        var person = await UseAsync(async sp => (await sp.GetRequiredService<IAddNameOnlyMember>().AddAsync(name, null, Channel.OpenLink, Ct)).Value!.Id);
        var browser = await app.AttendeeAsAsync(person);
        async Task<List<JsonElement>> TrailAsync()
        {
            await app.Services.GetRequiredService<GameKnights.Workers.Dispatch.OutboxDispatcher>().DispatchPendingAsync(Ct);
            return [.. (await app.Organiser.Get($"/api/audit?person={person.Value}&kind=ReservesChanged").Ok()).GetProperty("entries").EnumerateArray()];
        }

        // Themself, by the club link: they join, then leave.
        await browser.Post($"/api/nights/{night.Value}/reserves", new { }).NoContent();
        await browser.Delete($"{NightPage(night)}/registrations/{person.Value}").Ok();
        // They join again, and an organiser takes them off.
        await browser.Post($"/api/nights/{night.Value}/reserves", new { }).NoContent();
        await app.Organiser.Delete($"{NightPage(night)}/registrations/{person.Value}").Ok();

        var trail = await TrailAsync();
        Assert.Equal(
            [("taken off the Reserves List by an organiser", "Proxy", "Alex Organiser"),
             ("joined the Reserves List", "OpenLink", null),
             ("left the Reserves List", "OpenLink", null),
             ("joined the Reserves List", "OpenLink", null)],
            trail.Select(e => (e.GetProperty("after").GetString()!, e.GetProperty("channel").GetString()!, e.GetProperty("channel").GetString() == "Proxy" ? e.GetProperty("actor").GetString() : null)).ToList());
        Assert.All(trail, e => Assert.EndsWith($" / {name}", e.GetProperty("subject").GetString(), StringComparison.Ordinal));

        // The assistant's get_audit_log gives the same.
        var tool = await GameKnights.Membership.Mcp.AuditTools.GetAuditLog(ToolApi.For(app.Organiser), personId: person.Value, kind: "ReservesChanged", ct: Ct);
        Assert.Equal(trail.Select(e => e.GetProperty("after").GetString()), tool.Entries.Select(e => e.After));
    }
}