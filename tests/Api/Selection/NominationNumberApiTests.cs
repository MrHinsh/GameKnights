using System.Net;
using System.Text.Json;
using GameKnights.Api.Client.Screens;
using GameKnights.GameNights.Contracts;
using GameKnights.Library.Contracts;
using GameKnights.People.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.Selection.Mcp;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;
using GameKnights.Workers.Dispatch;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.Tests.Api.Selection;

/// <summary>
/// FR-019 (#113, acceptance 7a): a host's games by number, signed in, through the club link, for a member and by the
/// assistant. A number in use takes the place of the game there in one step; a refused choice leaves it; no number never replaces.
/// </summary>
public sealed class NominationNumberApiTests(ApiApp app) : IClassFixture<ApiApp>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static int _days = 400;

    private async Task<T> UseAsync<T>(Func<IServiceProvider, Task<T>> use)
    {
        using var scope = app.Services.CreateScope();
        return await use(scope.ServiceProvider);
    }

    private async Task<GameNightId> NightAsync()
    {
        var night = await UseAsync(async sp => (await sp.GetRequiredService<IScheduleNights>().CreateOneOffAsync(
            new OneOffNightRequest(DateOnly.FromDateTime(DateTime.UtcNow).AddDays(Interlocked.Increment(ref _days)), new TimeOnly(19, 0), null, "Numbers", null, null), app.Alex, Ct)).Value!.Id);
        await app.Services.GetRequiredService<OutboxDispatcher>().DispatchPendingAsync(Ct);
        return night;
    }

    private static object Own(string name, int? number = null, int min = 2, int max = 4) =>
        new { notOnBgg = new { name, minPlayers = 2, maxPlayers = 4, playingTimeMinutes = 30 }, preferred = false, number, minPlayers = min, maxPlayers = max };

    private static (string Name, int Number)[] Mine(HostCallView view) => [.. view.Mine.Select(m => (m.Game.Name, m.Number))];

    /// <summary>A game with no weight is in no band: the assistant is told so, and can ask for those games.</summary>
    [Fact]
    public async Task The_assistant_reads_a_game_with_no_weight_as_not_rated()
    {
        var night = await NightAsync();
        await app.Member.Post($"/api/game-nights/{night.Value}/nominations", Own("Weightless")).Ok();
        var tools = ToolApi.For(app.Member);

        Assert.Equal("Not rated", Assert.Single((await GameChoiceTools.ListOfferedGames(tools, night.Value, complexity: ["Not rated"], ct: Ct)).Games).Complexity);
        Assert.Empty((await GameChoiceTools.ListOfferedGames(tools, night.Value, complexity: ["Light"], ct: Ct)).Games);
    }

    /// <summary>Each host's game comes with that host's own tutorial, not the last one given for the game on any night.</summary>
    [Fact]
    [Covers("GET", "/api/nights/{nightId:guid}/democracy")]
    public async Task A_hosts_game_carries_the_tutorial_that_host_gave_and_none_when_they_gave_none()
    {
        var night = await NightAsync();
        var url = $"/api/game-nights/{night.Value}/nominations";
        await app.Member.Post(url, Own("With tutorial")).Ok();
        var mine = (await app.Member.Post(url, Own("Without tutorial")).Ok<HostCallView>()).Mine;
        await app.Member.Put($"{url}/{mine[0].NominationId}/tutorial", new { tutorialLink = "https://example.test/how" }).Ok();
        await UseAsync(sp => sp.GetRequiredService<IFindAGame>().SetTutorialLinkAsync(new GameId(mine[1].Game.Id), "https://example.test/another-night", Ct));

        var sheet = await app.Organiser.Get($"/api/nights/{night.Value}/democracy").Ok();
        var links = sheet.GetProperty("hosts").EnumerateArray().Single(h => h.GetProperty("personId").GetGuid() == app.Dana.Value).GetProperty("nominations").EnumerateArray()
            .Select(g => g.GetProperty("game").TryGetProperty("tutorialLink", out var l) ? l.GetString() : null).ToArray();
        Assert.Equal(["https://example.test/how", null], links);
    }

    [Fact]
    [Covers("POST", "/api/game-nights/{id:guid}/nominations")]
    [Covers("GET", "/api/nights/{nightId:guid}/democracy")]
    public async Task A_number_in_use_is_replaced_and_no_other_game_moves()
    {
        var night = await NightAsync();
        var url = $"/api/game-nights/{night.Value}/nominations";
        await app.Member.Post(url, Own("One")).Ok();
        await app.Member.Post(url, Own("Two")).Ok();
        var three = await app.Member.Post(url, Own("Three")).Ok<HostCallView>();
        Assert.Equal([("One", 1), ("Two", 2), ("Three", 3)], Mine(three));
        Assert.Null(three.ReplacedNominationId);
        var two = three.Mine[1].NominationId;

        // Preferred, then replaced: only number 2 changes.
        await app.Member.Post($"{url}/{two}/preferred", new { }).Ok();
        var replaced = await app.Member.Post(url, Own("New two", 2)).Ok<HostCallView>();
        Assert.Equal([("One", 1), ("New two", 2), ("Three", 3)], Mine(replaced));
        Assert.Equal(two, replaced.ReplacedNominationId);
        Assert.DoesNotContain(replaced.Mine, m => m.Preferred);

        // No number never replaces: with none free it is refused; with one free it takes that one.
        await app.Member.Post(url, Own("Never")).Refused(HttpStatusCode.Conflict, "nomination-limit");
        await app.Member.Delete($"{url}/{replaced.Mine[0].NominationId}").Ok();
        await app.Member.Post($"{url}/{replaced.Mine[2].NominationId}/preferred", new { }).Ok();

        // Everyone sees them by number, and the preferred one hasn't moved.
        var sheet = await app.Organiser.Get($"/api/nights/{night.Value}/democracy").Ok();
        var games = sheet.GetProperty("hosts").EnumerateArray().Single(h => h.GetProperty("personId").GetGuid() == app.Dana.Value).GetProperty("nominations").EnumerateArray()
            .Select(g => (g.GetProperty("game").GetProperty("name").GetString()!, g.GetProperty("number").GetInt32())).ToArray();
        Assert.Equal([("New two", 2), ("Three", 3)], games);
        var page = (await ToolApi.For(app.Organiser).GetMyNightAsync(night.Value, ct: Ct)).Value!;
        Assert.Equal([2, 3], page.OfferedGames!.SelectMany(o => o.Nominations!).Select(n => n.Number).Order().ToArray());
        Assert.All(page.OfferedGames!.SelectMany(o => o.Nominations!), n => Assert.Equal(("Dana Player", app.Dana.Value), (n.HostName, n.HostId)));

        Assert.Equal([("New one", 1), ("New two", 2), ("Three", 3)], Mine(await app.Member.Post(url, Own("New one")).Ok<HostCallView>()));
    }

    /// <summary>A nomination's refusals in order: the number before the game, and every refusal before the one it replaces goes.</summary>
    [Fact]
    [Covers("POST", "/api/game-nights/{id:guid}/nominations")]
    public async Task A_refused_choice_costs_the_host_nothing()
    {
        var night = await NightAsync();
        var url = $"/api/game-nights/{night.Value}/nominations";
        await app.Member.Post(url, Own("Kept one")).Ok();
        var before = await app.Member.Post(url, Own("Kept two")).Ok<HostCallView>();
        Task<int> GamesAsync() => UseAsync(sp => sp.GetRequiredService<GameKnights.Library.Data.GamesDbContext>().Set<GameKnights.Library.Domain.Game>().CountAsync(Ct));
        var games = await GamesAsync();

        foreach (var number in new[] { 0, -1, 4 })
        {
            await app.Member.Post(url, Own("Out of range", number)).Refused(HttpStatusCode.BadRequest, "nomination-number-invalid");
        }

        await app.Member.Post(url, new { gameId = Guid.NewGuid(), preferred = false, number = 9 }).Refused(HttpStatusCode.BadRequest, "nomination-number-invalid");
        Assert.Equal(games, await GamesAsync()); // the number is asked about before a game is added to the club's

        await app.Member.Post(url, new { gameId = Guid.NewGuid(), preferred = false, number = 1 }).Refused(HttpStatusCode.NotFound, "game-not-found");
        await app.Member.Post(url, new { gameId = before.Mine[1].Game.Id, preferred = false, number = 1 }).Refused(HttpStatusCode.Conflict, "already-nominated");
        await app.Member.Post(url, new { gameId = before.Mine[0].Game.Id, preferred = false, number = 1 }).Refused(HttpStatusCode.Conflict, "already-nominated");
        await app.Member.Post(url, new { gameId = await app.GameAsync("Azul"), preferred = false, number = 1, minPlayers = 5, maxPlayers = 2 }).Refused(HttpStatusCode.BadRequest, "players-out-of-range");

        var after = await app.Member.Get($"/api/game-nights/{night.Value}/host-call").Ok<HostCallView>();
        Assert.Equal(before.Mine.Select(m => m.NominationId), after.Mine.Select(m => m.NominationId));

        // The host call closed: nothing is replaced then either.
        await app.Organiser.Post($"/api/game-nights/{night.Value}/phases/HostCall/close", new { }).Ok();
        await app.Member.Post(url, Own("Too late", 1)).Refused(HttpStatusCode.Conflict, "host-call-closed");
        Assert.Equal(before.Mine.Select(m => m.NominationId), (await app.Member.Get($"/api/game-nights/{night.Value}/host-call").Ok<HostCallView>()).Mine.Select(m => m.NominationId));
    }

    /// <summary>
    /// FR-019: a game typed in as not on BGG joins the club's games only when it is offered: none of the refusals a nomination
    /// gives leaves it behind, for the host, for a name-only host through the club link and for an organiser acting for one.
    /// </summary>
    [Fact]
    [Covers("POST", "/api/game-nights/{id:guid}/nominations")]
    [Covers("POST", "/api/game-nights/{id:guid}/nominations/for/{personId:guid}")]
    [Covers("POST", "/api/n/{link}/nights/{nightId:guid}/host-call/{personId:guid}/nominations")]
    public async Task A_refused_game_that_is_not_on_BGG_is_not_added_to_the_clubs_games()
    {
        var night = await NightAsync();
        var url = $"/api/game-nights/{night.Value}/nominations";
        var forDana = $"{url}/for/{app.Dana.Value}";
        var name = await UseAsync(async sp => (await sp.GetRequiredService<IAddNameOnlyMember>().AddAsync($"Own{Guid.NewGuid():N}"[..12], null, Channel.OpenLink, Ct)).Value!.Id);
        var browser = await app.AttendeeAsAsync(name);
        var link = $"/api/n/{Uri.EscapeDataString(app.ClubLink)}/nights/{night.Value}/host-call/{name.Value}/nominations";
        foreach (var game in new[] { "Full one", "Full two", "Full three" })
        {
            await app.Member.Post(url, Own(game)).Ok();
            await browser.Post(link, Own(game)).Ok();
        }

        Task<List<string>> GamesAsync() => UseAsync(sp => sp.GetRequiredService<GameKnights.Library.Data.GamesDbContext>().Set<GameKnights.Library.Domain.Game>().Select(g => g.Name).OrderBy(n => n).ToListAsync(Ct));
        var games = await GamesAsync();

        await app.Member.Post(url, Own("One too many")).Refused(HttpStatusCode.Conflict, "nomination-limit");
        await browser.Post(link, Own("One too many by link")).Refused(HttpStatusCode.Conflict, "nomination-limit");
        await app.Organiser.Post(forDana, Own("One too many for a member")).Refused(HttpStatusCode.Conflict, "nomination-limit");
        await app.Member.Post(url, Own("Upside down", 1, min: 5, max: 2)).Refused(HttpStatusCode.BadRequest, "players-out-of-range");
        // The most given and the fewest the game's own: held together, as the nomination holds them.
        await app.Member.Post(url, new { notOnBgg = new { name = "Too few", minPlayers = 3, maxPlayers = 4, playingTimeMinutes = 30 }, preferred = false, number = 1, maxPlayers = 2 })
            .Refused(HttpStatusCode.BadRequest, "players-out-of-range");
        // The game's own details are still refused in their own words.
        await app.Member.Post(url, new { notOnBgg = new { name = "No such range", minPlayers = 5, maxPlayers = 2, playingTimeMinutes = 30 }, preferred = false, number = 1 })
            .Refused(HttpStatusCode.BadRequest, "game-players");

        // Voting has closed and the host call is open again: replacing is the organiser's alone.
        await app.Organiser.Post($"/api/game-nights/{night.Value}/phases/HostCall/close", new { }).Ok();
        await app.Organiser.Post($"/api/game-nights/{night.Value}/phases/Voting/close", new { }).Ok();
        await app.Organiser.Post($"/api/game-nights/{night.Value}/phases/HostCall/reopen", new { until = DateTimeOffset.UtcNow.AddDays(2) }).Ok();
        await app.Member.Post(url, Own("Replacing too late", 1)).Refused(HttpStatusCode.Conflict, "voting-closed");
        await browser.Post(link, Own("Replacing too late by link", 1)).Refused(HttpStatusCode.Conflict, "voting-closed");

        Assert.Equal(games, await GamesAsync());
    }

    /// <summary>
    /// FR-019: once voting has closed, with the host call open again, a number in use is an organiser's to replace; the host is
    /// refused, keeps the game, and may still offer one at a free number.
    /// </summary>
    [Fact]
    [Covers("POST", "/api/game-nights/{id:guid}/nominations")]
    [Covers("POST", "/api/game-nights/{id:guid}/nominations/for/{personId:guid}")]
    public async Task Once_voting_has_closed_only_an_organiser_replaces_a_numbered_game_though_the_host_call_is_open()
    {
        var night = await NightAsync();
        var url = $"/api/game-nights/{night.Value}/nominations";
        var kept = (await app.Member.Post(url, Own("Kept one")).Ok<HostCallView>()).Mine[0].NominationId;
        await app.Organiser.Post($"/api/game-nights/{night.Value}/phases/HostCall/close", new { }).Ok();
        await app.Organiser.Post($"/api/game-nights/{night.Value}/phases/Voting/close", new { }).Ok();
        await app.Organiser.Post($"/api/game-nights/{night.Value}/phases/HostCall/reopen", new { until = DateTimeOffset.UtcNow.AddDays(2) }).Ok();

        await app.Member.Post(url, Own("Host's new one", 1)).Refused(HttpStatusCode.Conflict, "voting-closed");
        var after = await app.Member.Get($"/api/game-nights/{night.Value}/host-call").Ok<HostCallView>();
        Assert.Equal((kept, "Kept one", 1), Assert.Single(after.Mine) is var m ? (m.NominationId, m.Game.Name, m.Number) : default);
        // It is the replacing that is refused: the host call is open, so a free number is still the host's to use.
        Assert.Equal([("Kept one", 1), ("Host's second", 2)], Mine(await app.Member.Post(url, Own("Host's second", 2)).Ok<HostCallView>()));

        var replaced = await app.Organiser.Post($"{url}/for/{app.Dana.Value}", Own("Organiser's new one", 1)).Ok<HostCallView>();
        Assert.Equal([("Organiser's new one", 1), ("Host's second", 2)], Mine(replaced));
        Assert.Equal(kept, replaced.ReplacedNominationId);
    }

    [Fact]
    [Covers("POST", "/api/n/{link}/nights/{nightId:guid}/host-call/{personId:guid}/nominations")]
    [Covers("POST", "/api/game-nights/{id:guid}/nominations/for/{personId:guid}")]
    public async Task A_number_works_through_the_club_link_and_for_a_member_and_only_an_organiser_acts_for_one()
    {
        var night = await NightAsync();
        var name = await UseAsync(async sp => (await sp.GetRequiredService<IAddNameOnlyMember>().AddAsync($"Num{Guid.NewGuid():N}"[..12], null, Channel.OpenLink, Ct)).Value!.Id);
        var browser = await app.AttendeeAsAsync(name);
        var link = $"/api/n/{Uri.EscapeDataString(app.ClubLink)}/nights/{night.Value}/host-call/{name.Value}/nominations";

        var second = await browser.Post(link, Own("Link two", 2)).Ok<HostCallView>();
        Assert.Equal([("Link two", 2)], Mine(second));
        var again = await browser.Post(link, Own("Link two again", 2)).Ok<HostCallView>();
        Assert.Equal((second.Mine[0].NominationId, "Link two again"), (again.ReplacedNominationId, Assert.Single(again.Mine).Game.Name));
        await browser.Post(link, Own("Link four", 4)).Refused(HttpStatusCode.BadRequest, "nomination-number-invalid");

        var forThem = $"/api/game-nights/{night.Value}/nominations/for/{name.Value}";
        Assert.Equal([("For one", 1), ("Link two again", 2)], Mine(await app.Organiser.Post(forThem, Own("For one", 1)).Ok<HostCallView>()));
        await app.Organiser.Post(forThem, Own("For four", 4)).Refused(HttpStatusCode.BadRequest, "nomination-number-invalid");
        await app.Member.Post(forThem, Own("Not an organiser", 1)).Refused(HttpStatusCode.Forbidden, "organisers-only");

        // Withdrawing and replacing are in the audit trail, as the ones who did them.
        var trail = (await app.Organiser.Get($"/api/audit?night={night.Value}&kind=NominationWithdrawn").Ok()).GetProperty("entries").EnumerateArray().ToList();
        Assert.Equal("OpenLink", Assert.Single(trail).GetProperty("channel").GetString());
    }

    [Fact]
    public async Task The_assistant_nominates_by_number_and_says_what_it_replaced()
    {
        var night = await NightAsync();
        var api = ToolApi.For(app.Member);
        Task<HostCallView> NominateAsync(string name, int? number) =>
            GameChoiceTools.NominateGame(api, night.Value, false, name: name, minPlayers: 2, maxPlayers: 4, playingTimeMinutes: 30, number: number, ct: Ct);

        var third = await NominateAsync("Tool three", 3);
        Assert.Equal([("Tool three", 3)], Mine(third));
        var replaced = await NominateAsync("Tool three again", 3);
        Assert.Equal(third.Mine[0].NominationId, replaced.ReplacedNominationId);
        Assert.Equal([("Tool one", 1), ("Tool three again", 3)], Mine(await NominateAsync("Tool one", null)));
        Assert.Contains("nomination-number-invalid", (await Assert.ThrowsAnyAsync<Exception>(() => NominateAsync("Tool nine", 9))).Message, StringComparison.Ordinal);

        var organiser = ToolApi.For(app.Organiser);
        var forDana = await NominateForMemberTools.NominateForMember(organiser, night.Value, app.Dana.Value, confirm: true, bggId: 13, number: 1, ct: Ct);
        Assert.Equal((1, 3), (forDana.Mine[0].Number, forDana.Mine[1].Number));
        Assert.NotNull(forDana.ReplacedNominationId);
    }

    /// <summary>FR-020: until a host changes a choice, their games stand in: the preferred first, then by number.</summary>
    [Fact]
    public async Task A_hosts_own_games_stand_in_as_their_choices_and_count_as_picks()
    {
        var night = await NightAsync();
        var url = $"/api/game-nights/{night.Value}/nominations";
        await app.Member.Post(url, Own("Stand one", 1)).Ok();
        await app.Member.Post(url, Own("Stand two", 2)).Ok();
        var view = await app.Member.Post(url, Own("Stand three", 3)).Ok<HostCallView>();
        await app.Member.Post($"{url}/{view.Mine[2].NominationId}/preferred", new { }).Ok();

        var sheet = (await ToolApi.For(app.Organiser).GetDemocracyNightAsync(night.Value, ct: Ct)).Value!;
        Assert.Equal(["Stand three", "Stand one", "Stand two"], sheet.Participants.Single(p => p.Id == app.Dana.Value).Ranks.Select(g => g?.Name).ToArray());
        var picks = await GameChoiceTools.GetMyPicks(ToolApi.For(app.Member), night.Value, Ct);
        Assert.True(picks.IsDefault);
        Assert.Equal(["Stand three", "Stand one", "Stand two"], picks.Ranked);

        // They count as picks: one of the one coming has picked.
        var control = await app.Organiser.Get($"/api/night-control?night={night.Value}").Ok();
        Assert.Contains("1 of 1 have picked", control.GetRawText(), StringComparison.Ordinal);
    }
}
