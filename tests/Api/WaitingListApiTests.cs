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
/// The waiting list (#113, User Story 4): on a full night a member joins the people waiting; the first
/// one waiting gets the next place at once; a host can't withdraw themself (409 hosting) but an organiser can withdraw them.
/// </summary>
public sealed class WaitingListApiTests(ApiApp app) : IClassFixture<ApiApp>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private string NightPage(GameNightId night) => $"/api/n/{Uri.EscapeDataString(app.ClubLink)}/nights/{night.Value}";

    private string WithWaitingList(GameNightId night) => $"{NightPage(night)}?includeWaitingList=true";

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
        var coming = await UseAsync(async sp => (await sp.GetRequiredService<IGameNightQueries>().GetRegistrationsAsync(night, Ct)).Count);
        await app.Organiser.Put($"/api/game-nights/{night.Value}/settings", new { capacity = coming }).Ok();
        return filler;
    }

    private static Guid[] Ids(JsonElement list) => list.EnumerateArray().Select(p => p.GetProperty("id").GetGuid()).ToArray();

    [Fact]
    [Covers("PUT", "/api/nights/{nightId:guid}/wait")]
    public async Task On_a_full_night_a_member_joins_the_waiting_list_and_gets_the_place_that_frees_up_at_once()
    {
        var night = app.NextNight;
        var filler = await FillAsync(night);

        await app.Member.Put($"/api/me/nights/{night.Value}/registration", new { }).Refused(HttpStatusCode.Conflict, "night-full");
        await app.Member.Put($"/api/nights/{night.Value}/wait", new { }).NoContent();
        await app.Member.Put($"/api/nights/{night.Value}/wait", new { }).Refused(HttpStatusCode.Conflict, "already-waiting");

        var page = await app.Member.Get(WithWaitingList(night)).Ok();
        Assert.Equal([app.Dana.Value], Ids(page.GetProperty("waitingList")));
        Assert.True(page.GetProperty("callerIsWaiting").GetBoolean());
        Assert.False(page.GetProperty("callerMayWait").GetBoolean());
        var sheet = await app.Member.Get($"/api/nights/{night.Value}/democracy").Ok();
        Assert.Equal([app.Dana.Value], Ids(sheet.GetProperty("waitingList")));

        // While the host call or voting is open (FR-008), a place that frees up goes to Dana at once and the list is empty.
        foreach (var action in new[] { "open", "reopen" })
        {
            using var r = await app.Organiser.Post($"/api/game-nights/{night.Value}/phases/Voting/{action}", new { });
        }

        Assert.True(await UseAsync(sp => sp.GetRequiredService<INightPhaseState>().IsAnyPhaseOpenAsync(night, Ct)));
        await app.Organiser.Delete($"{NightPage(night)}/registrations/{filler.Value}").Ok();
        var after = await UseAsync(async sp => (
            Coming: (await sp.GetRequiredService<IGameNightQueries>().GetRegistrationsAsync(night, Ct)).Select(r => r.PersonId).ToList(),
            WaitingList: await sp.GetRequiredService<IGameNightQueries>().GetWaitingListAsync(night, Ct)));
        Assert.Contains(app.Dana, after.Coming);
        Assert.Empty(after.WaitingList);
    }

    [Fact]
    [Covers("PUT", "/api/nights/{nightId:guid}/wait")]
    public async Task A_night_with_room_takes_nobody_on_the_list_and_nobody_known_is_asked_for_a_name()
    {
        // Someone known only by this browser's club-link cookie, not coming yet.
        var newcomer = await UseAsync(async sp => (await sp.GetRequiredService<IAddNameOnlyMember>().AddAsync($"New {Guid.NewGuid():N}"[..12], null, Channel.OpenLink, Ct)).Value!.Id);
        var browser = app.NewClient();
        using (await browser.Get($"/attend/remember?link={Uri.EscapeDataString(app.ClubLink)}&person={newcomer.Value}")) { }
        await app.Organiser.Put($"/api/game-nights/{app.Night.Value}/settings", new { capacity = 0 }).Ok();
        await browser.Put($"/api/nights/{app.Night.Value}/wait", new { }).Refused(HttpStatusCode.Conflict, "night-has-room");
        await app.Anonymous.Put($"/api/nights/{app.Night.Value}/wait", new { }).Refused(HttpStatusCode.Unauthorized, "sign-in-or-name-required");
    }

    [Fact]
    [Covers("PUT", "/api/nights/{nightId:guid}/wait")]
    public async Task Someone_waiting_who_withdraws_leaves_the_list()
    {
        var night = app.NextNight;
        await FillAsync(night);
        await app.As(app.Blair).Put($"/api/nights/{night.Value}/wait", new { }).NoContent();

        await app.As(app.Blair).Delete($"/api/me/nights/{night.Value}/registration").Ok();
        Assert.Empty(await UseAsync(sp => sp.GetRequiredService<IGameNightQueries>().GetWaitingListAsync(night, Ct)));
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
        // In the words of the "Can't come?" sheet, for whoever asks.
        var told = await UseAsync(sp => sp.GetRequiredService<GameKnights.Api.Screens.WithdrawFromNightScreen>().WithdrawAsync(night, app.Casey, app.Casey, Channel.SignedIn, Ct));
        Assert.Equal("You're hosting on this night. Withdraw your games first, or ask an organiser.", told.Refusal!.Message);
        await app.Organiser.Delete($"{NightPage(night)}/registrations/{app.Casey.Value}").Ok();
        Assert.DoesNotContain(app.Casey, await UseAsync(async sp => (await sp.GetRequiredService<IGameNightQueries>().GetRegistrationsAsync(night, Ct)).Select(r => r.PersonId).ToList()));
    }

    [Fact]
    public async Task Someone_whose_games_are_all_withdrawn_is_not_hosting_and_can_withdraw()
    {
        var night = await UseAsync(async sp => (await sp.GetRequiredService<IScheduleNights>().CreateOneOffAsync(
            new OneOffNightRequest(DateOnly.FromDateTime(DateTime.UtcNow).AddDays(163), new TimeOnly(19, 0), null, "Games withdrawn", null, null), app.Alex, Ct)).Value!.Id);
        var offer = await UseAsync(async sp =>
        {
            var game = (await sp.GetRequiredService<ISelectionQueries>().GetOfferedGamesAsync(app.Night, Ct))[0].GameId;
            await sp.GetRequiredService<IRegister>().RegisterAsync(night, app.Casey, app.Alex, Channel.Proxy, Ct);
            return (await sp.GetRequiredService<INominate>().NominateForAsync(new NominateRequest(night, game, false, null, null), app.Casey, app.Alex, Channel.SignedIn, Ct)).Value!;
        });
        await app.Host.Delete($"/api/me/nights/{night.Value}/registration").Refused(HttpStatusCode.Conflict, "hosting");

        var withdrawn = await UseAsync(sp => sp.GetRequiredService<INominate>().WithdrawAsync(night, offer.NominationId, app.Alex, Channel.SignedIn, Ct));
        Assert.True(withdrawn.IsSuccess, withdrawn.Refusal?.Message);
        Assert.Empty(await UseAsync(sp => sp.GetRequiredService<ISelectionQueries>().GetHostsAsync(night, Ct)));

        await app.Host.Delete($"/api/me/nights/{night.Value}/registration").Ok();
        Assert.Empty(await UseAsync(sp => sp.GetRequiredService<IGameNightQueries>().GetRegistrationsAsync(night, Ct)));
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
    /// then knows someone waiting. An unsealed id, or one sealed with a club link that is no longer current, names nobody.
    /// </summary>
    [Fact]
    public async Task The_Night_page_knows_a_name_only_person_waiting_by_the_web_hosts_sealed_name_and_trusts_no_other()
    {
        var night = await UseAsync(async sp => (await sp.GetRequiredService<IScheduleNights>().CreateOneOffAsync(
            new OneOffNightRequest(DateOnly.FromDateTime(DateTime.UtcNow).AddDays(152), new TimeOnly(19, 0), null, "Sealed waiting", null, null), app.Alex, Ct)).Value!.Id);
        await FillAsync(night);
        var waiting = await UseAsync(async sp => (await sp.GetRequiredService<IAddNameOnlyMember>().AddAsync($"Sea{Guid.NewGuid():N}"[..12], null, Channel.OpenLink, Ct)).Value!.Id);
        Assert.True((await UseAsync(sp => sp.GetRequiredService<IRegister>().WaitForPlaceAsync(night, waiting, app.Alex, Channel.Proxy, Ct))).IsSuccess);

        var protection = app.Services.GetRequiredService<Microsoft.AspNetCore.DataProtection.IDataProtectionProvider>();
        async Task<bool> IsWaitingAsync(string header)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(WithWaitingList(night), UriKind.Relative));
            request.Headers.Add(ForwardedCaller.Header, header);
            using var response = await app.Anonymous.SendAsync(request, Ct);
            using var page = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
            return page.RootElement.GetProperty("callerIsWaiting").GetBoolean();
        }

        Assert.True(await IsWaitingAsync(GameKnights.Web.Api.ForwardBrowser.Seal(protection, ForwardedCaller.AttendeeKey(waiting.Value, app.ClubLink))));
        Assert.False(await IsWaitingAsync(ForwardedCaller.AttendeeKey(waiting.Value, app.ClubLink)));
        Assert.False(await IsWaitingAsync(waiting.Value.ToString()));
        Assert.False(await IsWaitingAsync(GameKnights.Web.Api.ForwardBrowser.Seal(protection, ForwardedCaller.AttendeeKey(waiting.Value, "an-old-link"))));
        Assert.False((await app.Anonymous.Get(WithWaitingList(night)).Ok()).GetProperty("callerIsWaiting").GetBoolean());
    }

    [Fact]
    [Covers("PUT", "/api/nights/{nightId:guid}/wait")]
    public async Task Once_voting_has_closed_a_place_that_frees_up_moves_nobody_up()
    {
        var night = app.Night;
        var filler = await FillAsync(night);
        var waiting = await UseAsync(async sp => (await sp.GetRequiredService<IAddNameOnlyMember>().AddAsync($"Res {Guid.NewGuid():N}"[..12], null, Channel.OpenLink, Ct)).Value!.Id);
        Assert.True((await UseAsync(sp => sp.GetRequiredService<IRegister>().WaitForPlaceAsync(night, waiting, app.Alex, Channel.Proxy, Ct))).IsSuccess);
        using (var closed = await app.Organiser.Post($"/api/game-nights/{night.Value}/phases/Voting/close", new { }))
        {
            Assert.True(closed.IsSuccessStatusCode, await closed.Content.ReadAsStringAsync(Ct));
        }

        await app.Organiser.Delete($"{NightPage(night)}/registrations/{filler.Value}").Ok();

        var after = await UseAsync(async sp => (
            Coming: (await sp.GetRequiredService<IGameNightQueries>().GetRegistrationsAsync(night, Ct)).Select(r => r.PersonId).ToList(),
            WaitingList: await sp.GetRequiredService<IGameNightQueries>().GetWaitingListAsync(night, Ct)));
        Assert.DoesNotContain(waiting, after.Coming);
        Assert.Equal([waiting], after.WaitingList.Select(r => r.PersonId).ToArray());

        // The freed place is kept for the people waiting (FR-008): a new name or anyone not someone waiting is refused it, by register
        // or by join; the list stays offered on the page; an organiser can still sign anyone up.
        await app.Anonymous.Post($"{NightPage(night)}/registrations", new { name = $"Late {Guid.NewGuid():N}"[..13] }).Refused(HttpStatusCode.Conflict, "people-waiting");
        var outsider = await UseAsync(async sp => (await sp.GetRequiredService<IAddNameOnlyMember>().AddAsync($"Out {Guid.NewGuid():N}"[..12], null, Channel.OpenLink, Ct)).Value!.Id);
        await app.Anonymous.Post($"{NightPage(night)}/registrations", new { personId = outsider.Value }).Refused(HttpStatusCode.Conflict, "people-waiting");
        var page = await app.Anonymous.Get(WithWaitingList(night)).Ok();
        Assert.Equal([waiting.Value], Ids(page.GetProperty("waitingList")));
        Assert.True(page.GetProperty("callerMayWait").GetBoolean());
        Assert.True((await UseAsync(sp => sp.GetRequiredService<IRegister>().RegisterAsync(night, outsider, app.Alex, Channel.Proxy, Ct))).IsSuccess);
        await app.Organiser.Delete($"{NightPage(night)}/registrations/{outsider.Value}").Ok();

        // Raising the limit moves nobody up either.
        await app.Organiser.Put($"/api/game-nights/{night.Value}/settings", new { capacity = 0 }).Ok();
        Assert.Single(await UseAsync(sp => sp.GetRequiredService<IGameNightQueries>().GetWaitingListAsync(night, Ct)));

        // Once the list is empty, anyone may take a free place.
        Assert.True((await UseAsync(sp => sp.GetRequiredService<IRegister>().WithdrawAsync(night, waiting, app.Alex, Channel.Proxy, Ct))).IsSuccess);
        await app.Anonymous.Post($"{NightPage(night)}/registrations", new { personId = outsider.Value }).Ok();
    }

    [Fact]
    public async Task When_voting_reopens_the_first_person_waiting_gets_the_place_kept_for_them()
    {
        // A night of its own: closing its voting touches no other test's night.
        var night = await UseAsync(async sp =>
        {
            var opened = await sp.GetRequiredService<IScheduleNights>().CreateOneOffAsync(
                new OneOffNightRequest(DateOnly.FromDateTime(DateTime.UtcNow).AddDays(150), new TimeOnly(19, 0), null, "Reopen waiting", null, null), app.Alex, Ct);
            Assert.True(opened.IsSuccess, opened.Refusal?.Message);
            return opened.Value!.Id;
        });
        var filler = await FillAsync(night);
        var waiting = await UseAsync(async sp => (await sp.GetRequiredService<IAddNameOnlyMember>().AddAsync($"Reo{Guid.NewGuid():N}"[..12], null, Channel.OpenLink, Ct)).Value!.Id);
        Assert.True((await UseAsync(sp => sp.GetRequiredService<IRegister>().WaitForPlaceAsync(night, waiting, app.Alex, Channel.Proxy, Ct))).IsSuccess);
        foreach (var phase in new[] { "HostCall", "Voting" })
        {
            await app.Organiser.Post($"/api/game-nights/{night.Value}/phases/{phase}/close", new { until = (DateTimeOffset?)null }).Ok();
        }

        await app.Organiser.Delete($"{NightPage(night)}/registrations/{filler.Value}").Ok();
        Assert.Single(await UseAsync(sp => sp.GetRequiredService<IGameNightQueries>().GetWaitingListAsync(night, Ct)));

        await app.Organiser.Post($"/api/game-nights/{night.Value}/phases/Voting/reopen", new { until = DateTimeOffset.UtcNow.AddDays(2) }).Ok();

        var after = await UseAsync(async sp => (
            Coming: (await sp.GetRequiredService<IGameNightQueries>().GetRegistrationsAsync(night, Ct)).Select(r => r.PersonId).ToList(),
            WaitingList: await sp.GetRequiredService<IGameNightQueries>().GetWaitingListAsync(night, Ct)));
        Assert.Contains(waiting, after.Coming);
        Assert.Empty(after.WaitingList);
    }

    /// <summary>
    /// A place's refusals in order, for a sign-up and an offer to host alike: full first, then the caller's own
    /// wait, then other people's. Nothing is saved, and the night says the same code ahead of time.
    /// </summary>
    [Fact]
    [Covers("PUT", "/api/me/nights/{id:guid}/registration")]
    [Covers("POST", "/api/game-nights/{id:guid}/nominations")]
    public async Task A_sign_up_and_an_offer_to_host_are_refused_in_the_same_order()
    {
        var night = await UseAsync(async sp => (await sp.GetRequiredService<IScheduleNights>().CreateOneOffAsync(
            new OneOffNightRequest(DateOnly.FromDateTime(DateTime.UtcNow).AddDays(158), new TimeOnly(19, 0), null, "Refusal order", null, null), app.Alex, Ct)).Value!.Id);
        await app.Services.GetRequiredService<GameKnights.Workers.Dispatch.OutboxDispatcher>().DispatchPendingAsync(Ct);
        var filler = await FillAsync(night);
        await app.Member.Put($"/api/nights/{night.Value}/wait", new { }).NoContent();

        async Task RefusedAsync(HttpClient who, string code)
        {
            await who.Put($"/api/me/nights/{night.Value}/registration", new { }).Refused(HttpStatusCode.Conflict, code);
            await who.Post($"/api/game-nights/{night.Value}/nominations", new { bggId = 13, preferred = false }).Refused(HttpStatusCode.Conflict, code);
            Assert.Equal(code, (await who.Get($"/api/nights/{night.Value}/democracy?includeRefusals=true").Ok()).GetProperty("refusals").GetProperty("nomination").GetString());
            var tool = await Assert.ThrowsAnyAsync<Exception>(() => GameKnights.GameNights.Mcp.NightTools.RegisterForNight(ToolApi.For(who), night.Value, Ct));
            Assert.Contains(code, tool.Message, StringComparison.Ordinal);
        }

        await RefusedAsync(app.Member, "night-full");
        await RefusedAsync(app.As(app.Ellis), "night-full");

        // Nothing is open, so the place that frees up is kept; the host call then opens, and until Dana has the place it is still
        // kept: Dana is waiting, and Ellis is kept out by that wait.
        await app.HostCallOpensAsync(night, DateTimeOffset.UtcNow.AddDays(1));
        await app.Organiser.Delete($"{NightPage(night)}/registrations/{filler.Value}").Ok();
        await app.HostCallOpensAsync(night, DateTimeOffset.UtcNow.AddMinutes(-1));
        await RefusedAsync(app.Member, "already-waiting");
        await RefusedAsync(app.As(app.Ellis), "people-waiting");
        Assert.Equal([app.Dana], (await UseAsync(sp => sp.GetRequiredService<IGameNightQueries>().GetWaitingListAsync(night, Ct))).Select(r => r.PersonId).ToArray());
        Assert.Empty(await UseAsync(sp => sp.GetRequiredService<ISelectionQueries>().GetOfferedGamesAsync(night, Ct)));
    }

    /// <summary>
    /// FR-022: a person withdraws from the night, or leaves the waiting list, through the API and the assistant's
    /// withdraw_from_night; a host is refused <c>hosting</c> and stays.
    /// </summary>
    [Fact]
    [Covers("DELETE", "/api/me/nights/{id:guid}/registration")]
    [Covers("DELETE", "/api/n/{link}/nights/{nightId:guid}/registrations/{personId:guid}")]
    public async Task Anyone_withdraws_or_stops_waiting_through_the_API_and_the_assistant_and_a_host_is_refused()
    {
        var night = await UseAsync(async sp => (await sp.GetRequiredService<IScheduleNights>().CreateOneOffAsync(
            new OneOffNightRequest(DateOnly.FromDateTime(DateTime.UtcNow).AddDays(159), new TimeOnly(19, 0), null, "Withdrawing", null, null), app.Alex, Ct)).Value!.Id);
        await app.Services.GetRequiredService<GameKnights.Workers.Dispatch.OutboxDispatcher>().DispatchPendingAsync(Ct);
        async Task<PersonId[]> ComingAsync() => [.. (await UseAsync(sp => sp.GetRequiredService<IGameNightQueries>().GetRegistrationsAsync(night, Ct))).Select(r => r.PersonId)];
        var tools = ToolApi.For(app.Member);

        // Signed in, by the assistant and by the API.
        await GameKnights.GameNights.Mcp.NightTools.RegisterForNight(tools, night.Value, Ct);
        Assert.Contains(app.Dana, await ComingAsync());
        await GameKnights.GameNights.Mcp.NightTools.WithdrawFromNight(tools, night.Value, Ct);
        Assert.DoesNotContain(app.Dana, await ComingAsync());

        // A name-only member, through the club link.
        var name = await UseAsync(async sp => (await sp.GetRequiredService<IAddNameOnlyMember>().AddAsync($"Wdr{Guid.NewGuid():N}"[..12], null, Channel.OpenLink, Ct)).Value!.Id);
        var browser = await app.AttendeeAsAsync(name);
        await browser.Post($"{NightPage(night)}/registrations", new { personId = name.Value }).Ok();
        await browser.Delete($"{NightPage(night)}/registrations/{name.Value}").Ok();
        Assert.DoesNotContain(name, await ComingAsync());

        // Waiting: the same withdraw takes them off the list.
        await FillAsync(night);
        await GameKnights.GameNights.Mcp.NightTools.WaitForPlace(tools, night.Value, Ct);
        await GameKnights.GameNights.Mcp.NightTools.WithdrawFromNight(tools, night.Value, Ct);
        Assert.Empty(await UseAsync(sp => sp.GetRequiredService<IGameNightQueries>().GetWaitingListAsync(night, Ct)));

        // A host is told why they can't, by every way of withdrawing.
        await app.Organiser.Put($"/api/game-nights/{night.Value}/settings", new { capacity = 0 }).Ok();
        await app.Member.Post($"/api/game-nights/{night.Value}/nominations", new { bggId = 13, preferred = false }).Ok();
        Assert.Contains(app.Dana, await ComingAsync());
        await app.Member.Delete($"/api/me/nights/{night.Value}/registration").Refused(HttpStatusCode.Conflict, "hosting");
        await app.Member.Delete($"{NightPage(night)}/registrations/{app.Dana.Value}").Refused(HttpStatusCode.Conflict, "hosting");
        var refused = await Assert.ThrowsAnyAsync<Exception>(() => GameKnights.GameNights.Mcp.NightTools.WithdrawFromNight(tools, night.Value, Ct));
        Assert.Contains("hosting", refused.Message, StringComparison.Ordinal);
        Assert.Contains(app.Dana, await ComingAsync());
    }

    /// <summary>The audit trail says who joined, left or was taken off the waiting list, and marks an organiser acting for someone.</summary>
    [Fact]
    [Covers("GET", "/api/audit")]
    public async Task The_audit_trail_records_each_change_to_the_waiting_list()
    {
        var night = app.NextNight;
        await FillAsync(night);
        var name = $"Aud{Guid.NewGuid():N}"[..12];
        var person = await UseAsync(async sp => (await sp.GetRequiredService<IAddNameOnlyMember>().AddAsync(name, null, Channel.OpenLink, Ct)).Value!.Id);
        var browser = await app.AttendeeAsAsync(person);
        async Task<List<JsonElement>> TrailAsync()
        {
            await app.Services.GetRequiredService<GameKnights.Workers.Dispatch.OutboxDispatcher>().DispatchPendingAsync(Ct);
            return [.. (await app.Organiser.Get($"/api/audit?person={person.Value}&kind=WaitingListChanged").Ok()).GetProperty("entries").EnumerateArray()];
        }

        // Themself, by the club link: they join, then leave.
        await browser.Put($"/api/nights/{night.Value}/wait", new { }).NoContent();
        await browser.Delete($"{NightPage(night)}/registrations/{person.Value}").Ok();
        // They join again, and an organiser takes them off.
        await browser.Put($"/api/nights/{night.Value}/wait", new { }).NoContent();
        await app.Organiser.Delete($"{NightPage(night)}/registrations/{person.Value}").Ok();

        var trail = await TrailAsync();
        Assert.Equal(
            [("taken off the waiting list by an organiser", "Proxy", "Alex Organiser"),
             ("joined the waiting list", "OpenLink", null),
             ("left the waiting list", "OpenLink", null),
             ("joined the waiting list", "OpenLink", null)],
            trail.Select(e => (e.GetProperty("after").GetString()!, e.GetProperty("channel").GetString()!, e.GetProperty("channel").GetString() == "Proxy" ? e.GetProperty("actor").GetString() : null)).ToList());
        Assert.All(trail, e => Assert.EndsWith($" / {name}", e.GetProperty("subject").GetString(), StringComparison.Ordinal));

        // The assistant's get_audit_log gives the same.
        var tool = await GameKnights.Membership.Mcp.AuditTools.GetAuditLog(ToolApi.For(app.Organiser), personId: person.Value, kind: "WaitingListChanged", ct: Ct);
        Assert.Equal(trail.Select(e => e.GetProperty("after").GetString()), tool.Entries.Select(e => e.After));
    }
}