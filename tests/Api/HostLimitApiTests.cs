using System.Net;
using GameKnights.GameNights.Contracts;
using GameKnights.People.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;
using GameKnights.Workers.Dispatch;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.Tests.Api;

/// <summary>
/// Hosts count towards the limit like everyone else (#113, FR-008): while a night is full, or anyone is on its Reserves
/// List, someone who isn't coming can't offer a game by any route, and nothing is saved. Someone already coming offers as
/// usual, and an organiser can still sign a host up.
/// </summary>
public sealed class HostLimitApiTests(ApiApp app) : IClassFixture<ApiApp>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static int _days = 300;

    private async Task<T> UseAsync<T>(Func<IServiceProvider, Task<T>> use)
    {
        using var scope = app.Services.CreateScope();
        return await use(scope.ServiceProvider);
    }

    private Task<int> DeliverAsync() => app.Services.GetRequiredService<OutboxDispatcher>().DispatchPendingAsync(Ct);

    private Task<PersonId> NameAsync() => UseAsync(async sp =>
        (await sp.GetRequiredService<IAddNameOnlyMember>().AddAsync($"Lim{Guid.NewGuid():N}"[..12], null, Channel.OpenLink, Ct)).Value!.Id);

    /// <summary>A night of its own with its host call open, one person coming and this limit.</summary>
    private async Task<(GameNightId Night, PersonId Coming)> NightAsync(int limit)
    {
        var night = await UseAsync(async sp => (await sp.GetRequiredService<IScheduleNights>().CreateOneOffAsync(
            new OneOffNightRequest(DateOnly.FromDateTime(DateTime.UtcNow).AddDays(Interlocked.Increment(ref _days)), new TimeOnly(19, 0), null, "Host limit", null, limit), app.Alex, Ct)).Value!.Id);
        await DeliverAsync();
        var coming = await NameAsync();
        Assert.True((await UseAsync(sp => sp.GetRequiredService<IRegister>().RegisterAsync(night, coming, app.Alex, Channel.Proxy, Ct))).IsSuccess);
        return (night, coming);
    }

    private static object OwnGame(string name) => new { notOnBgg = new { name, minPlayers = 2, maxPlayers = 4, playingTimeMinutes = 30 }, preferred = false };

    /// <summary>What a refused offer must leave as it was: the night's offers, places and people waiting, and the club's games and people.</summary>
    private Task<(int Offers, int Coming, int WaitingList, int Games, int People)> StoredAsync(GameNightId night) => UseAsync(async sp =>
        ((await sp.GetRequiredService<ISelectionQueries>().GetOfferedGamesAsync(night, Ct)).Count,
        (await sp.GetRequiredService<IGameNightQueries>().GetRegistrationsAsync(night, Ct)).Count,
        (await sp.GetRequiredService<IGameNightQueries>().GetWaitingListAsync(night, Ct)).Count,
        await sp.GetRequiredService<GameKnights.Library.Data.GamesDbContext>().Set<GameKnights.Library.Domain.Game>().CountAsync(Ct),
        await sp.GetRequiredService<GameKnights.People.Data.PeopleDbContext>().People.CountAsync(Ct)));

    private async Task RefusedEverywhereAsync(GameNightId night, string code)
    {
        var visitor = await NameAsync();
        var before = await StoredAsync(night);

        // Signed in: Sheet view, the Night page and the assistant all offer through this.
        await app.Member.Post($"/api/game-nights/{night.Value}/nominations", OwnGame("Never saved")).Refused(HttpStatusCode.Conflict, code);
        // A name-only member, through the club link.
        var browser = await app.AttendeeAsAsync(visitor);
        await browser.Post($"/api/n/{Uri.EscapeDataString(app.ClubLink)}/nights/{night.Value}/host-call/{visitor.Value}/nominations", OwnGame("Never saved")).Refused(HttpStatusCode.Conflict, code);
        // The assistant's nominate_game says why.
        var tool = await Assert.ThrowsAnyAsync<Exception>(() => GameKnights.Selection.Mcp.GameChoiceTools.NominateGame(
            ToolApi.For(app.Member), night.Value, false, name: "Never saved", minPlayers: 2, maxPlayers: 4, playingTimeMinutes: 30, ct: Ct));
        Assert.Contains(code, tool.Message, StringComparison.Ordinal);

        await DeliverAsync();
        Assert.Equal(before, await StoredAsync(night));
        // The screens are told not to offer the finder.
        Assert.False((await app.Member.Get($"/api/game-nights/{night.Value}/host-call").Ok()).GetProperty("canNominate").GetBoolean());
    }

    [Fact]
    [Covers("POST", "/api/game-nights/{id:guid}/nominations")]
    [Covers("POST", "/api/n/{link}/nights/{nightId:guid}/host-call/{personId:guid}/nominations")]
    public async Task On_a_full_night_nobody_who_isnt_coming_can_offer_a_game_and_nothing_is_saved()
    {
        var (night, coming) = await NightAsync(limit: 1);
        await RefusedEverywhereAsync(night, "night-full");

        // They can join the waiting list instead, and someone waiting still can't offer.
        await app.Member.Put($"/api/nights/{night.Value}/wait", new { }).NoContent();
        await app.Member.Post($"/api/game-nights/{night.Value}/nominations", OwnGame("Never saved")).Refused(HttpStatusCode.Conflict, "night-full");

        // Someone already coming offers as usual.
        var theirs = await app.AttendeeAsAsync(coming);
        await theirs.Post($"/api/n/{Uri.EscapeDataString(app.ClubLink)}/nights/{night.Value}/host-call/{coming.Value}/nominations", OwnGame("Brought by " + coming)).Ok();
    }

    [Fact]
    public async Task While_anyone_is_on_the_waiting_list_a_free_place_is_not_a_hosts_to_take()
    {
        var (night, coming) = await NightAsync(limit: 1);
        var waiting = await NameAsync();
        Assert.True((await UseAsync(sp => sp.GetRequiredService<IRegister>().WaitForPlaceAsync(night, waiting, app.Alex, Channel.Proxy, Ct))).IsSuccess);
        // Nothing is open, so the place that frees up is kept; the host call then opens, and until the first person waiting has the place it is still kept.
        await app.HostCallOpensAsync(night, DateTimeOffset.UtcNow.AddDays(1));
        Assert.True((await UseAsync(sp => sp.GetRequiredService<IRegister>().WithdrawAsync(night, coming, app.Alex, Channel.Proxy, Ct))).IsSuccess);
        await app.HostCallOpensAsync(night, DateTimeOffset.UtcNow.AddMinutes(-1));
        Assert.Equal((0, 1), (await StoredAsync(night)) is var s ? (s.Coming, s.WaitingList) : default);

        await RefusedEverywhereAsync(night, "people-waiting");
    }

    [Fact]
    [Covers("POST", "/api/game-nights/{id:guid}/nominations/for/{personId:guid}")]
    public async Task An_organiser_can_still_sign_a_host_up_on_a_full_night()
    {
        var (night, _) = await NightAsync(limit: 1);
        var host = await NameAsync();
        await app.Organiser.Post($"/api/game-nights/{night.Value}/nominations/for/{host.Value}", OwnGame("For a host " + host)).Ok();
        await DeliverAsync();
        Assert.Contains(await UseAsync(sp => sp.GetRequiredService<IGameNightQueries>().GetRegistrationsAsync(night, Ct)), r => r.PersonId == host);
    }

    /// <summary>The last place goes between the offer and the sign-up it leads to: no place, so the offer comes back too.</summary>
    [Fact]
    public async Task An_offer_whose_place_went_before_the_sign_up_is_taken_back()
    {
        var (night, _) = await NightAsync(limit: 2);
        var (host, quicker) = (await NameAsync(), await NameAsync());
        var game = new GameId(await app.GameAsync("Azul"));
        var offered = await UseAsync(sp => sp.GetRequiredService<INominate>().NominateAsync(new NominateRequest(night, game, false, null, null), host, host, Channel.OpenLink, Ct));
        Assert.True(offered.IsSuccess, offered.Refusal?.Message);
        Assert.True((await UseAsync(sp => sp.GetRequiredService<IRegister>().RegisterAsync(night, quicker, null, Channel.OpenLink, Ct))).IsSuccess);

        // The offer's sign-up, then what GameNights says about it.
        await DeliverAsync();
        await DeliverAsync();

        Assert.DoesNotContain(await UseAsync(sp => sp.GetRequiredService<IGameNightQueries>().GetRegistrationsAsync(night, Ct)), r => r.PersonId == host);
        Assert.Empty(await UseAsync(sp => sp.GetRequiredService<ISelectionQueries>().GetOfferedGamesAsync(night, Ct)));
    }

    /// <summary>
    /// The same once voting has closed (review 5, finding 12): nobody hosts without a place then either, while a person
    /// still can't take a game back themself after voting closes.
    /// </summary>
    [Fact]
    public async Task An_offer_whose_place_went_is_taken_back_after_voting_has_closed_too()
    {
        var (night, coming) = await NightAsync(limit: 2);
        var (host, quicker) = (await NameAsync(), await NameAsync());
        var (game, kept) = (new GameId(await app.GameAsync("Azul")), new GameId(await app.GameAsync("Catan")));
        Assert.True((await UseAsync(sp => sp.GetRequiredService<INominate>().NominateAsync(new NominateRequest(night, kept, false, null, null), coming, coming, Channel.OpenLink, Ct))).IsSuccess);
        Assert.True((await UseAsync(sp => sp.GetRequiredService<INominate>().NominateAsync(new NominateRequest(night, game, false, null, null), host, host, Channel.OpenLink, Ct))).IsSuccess);
        Assert.True((await UseAsync(sp => sp.GetRequiredService<IRegister>().RegisterAsync(night, quicker, null, Channel.OpenLink, Ct))).IsSuccess);
        foreach (var phase in new[] { "HostCall", "Voting" })
        {
            var closed = await UseAsync(sp => sp.GetRequiredService<IControlPhases>().CloseAsync(night, phase, app.Alex, Ct));
            Assert.True(closed.IsSuccess, closed.Refusal?.Message);
        }

        await DeliverAsync();
        await DeliverAsync();

        var left = Assert.Single(await UseAsync(sp => sp.GetRequiredService<ISelectionQueries>().GetOfferedGamesAsync(night, Ct)));
        Assert.Equal(kept, left.GameId);

        // The rule for people is as it was: the club link and a signed-in host are refused once voting has closed.
        foreach (var channel in new[] { Channel.OpenLink, Channel.SignedIn })
        {
            var refused = await UseAsync(sp => sp.GetRequiredService<INominate>().WithdrawAsync(night, left.Hosts[0].NominationId, coming, channel, Ct));
            Assert.Equal("voting-closed", refused.Refusal?.Code);
        }
    }
}