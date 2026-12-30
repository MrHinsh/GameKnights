using System.Net;
using System.Text.Json;
using GameKnights.Api.Client.Screens;
using GameKnights.GameNights.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.Selection.Mcp;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Options;
using GameKnights.Workers.Dispatch;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.Tests.Api.Selection;

/// <summary>
/// Ballots over HTTP (contracts/http-api.md, Open link and Members; FR-016 to FR-016d, FR-032): through the club
/// link for a name-only member, signed in for an account holder. Everyone's picks are open on the link (FR-032);
/// an account holder's ballot is changed by them alone, and teach answers and points are never shown beside
/// other people's picks (T077, T146, T170).
/// </summary>
public sealed class BallotTests(ApiApp app) : IClassFixture<ApiApp>
{
    private string Link => $"/api/n/{app.ClubLink}/nights/{app.Night.Value}";

    [Fact]
    [Covers("GET", "/api/n/{link}/nights/{nightId:guid}/ballots/{personId:guid}")]
    [Covers("PUT", "/api/n/{link}/nights/{nightId:guid}/ballots/{personId:guid}")]
    public async Task A_name_only_member_votes_through_the_link()
    {
        var gus = app.NameOnly["Gus"].Value;
        var catan = await app.GameAsync("CATAN");
        var azul = await app.GameAsync("Azul");
        var codenames = await app.GameAsync("Codenames");

        var asGus = await app.AttendeeAsAsync(app.NameOnly["Gus"]);

        var saved = await asGus.Put($"{Link}/ballots/{gus}",
            new BallotInput([catan], [azul], [codenames], new Dictionary<Guid, string> { [catan] = "KnowsGame" })).Ok<BallotView>();
        Assert.Equal([catan], saved.Ranks);
        Assert.Equal([azul], saved.Ok);
        Assert.Equal([codenames], saved.No);

        // Everyone's picks are open to read on the link (FR-032).
        var read = await app.Anonymous.Get($"{Link}/ballots/{gus}").Ok<BallotView>();
        Assert.Equal([catan], read.Ranks);

        // The same game twice is refused; so is a game the night does not offer.
        await asGus.Put($"{Link}/ballots/{gus}", new BallotInput([catan], [catan], [])).Refused(HttpStatusCode.BadRequest, "game-marked-twice");
        await asGus.Put($"{Link}/ballots/{gus}", new BallotInput([Guid.NewGuid()], [], [])).Refused(HttpStatusCode.BadRequest, "game-not-offered");
        await app.Anonymous.Get($"{Link}/ballots/{Guid.NewGuid()}").Refused(HttpStatusCode.NotFound, "person-not-found");
        await app.Anonymous.Get($"/api/n/not-the-link/nights/{app.Night.Value}/ballots/{gus}").Refused(HttpStatusCode.NotFound, "link-invalid");
    }

    [Fact]
    [Covers("PUT", "/api/n/{link}/nights/{nightId:guid}/ballots/{personId:guid}")]
    public async Task A_game_chosen_3rd_with_no_1st_or_2nd_stays_3rd()
    {
        var gus = app.NameOnly["Gus"].Value;
        var azul = await app.GameAsync("Azul");
        var asGus = await app.AttendeeAsAsync(app.NameOnly["Gus"]);

        // A Democracy night through the club link: each place is that exact place; Guid.Empty is an empty place.
        var saved = await asGus.Put($"{Link}/ballots/{gus}", new BallotInput([Guid.Empty, Guid.Empty, azul], [], [])).Ok<BallotView>();
        Assert.Equal([azul], saved.Ranks);
        Assert.Equal([Guid.Empty, Guid.Empty, azul], saved.Places);
        var read = await app.Anonymous.Get($"{Link}/ballots/{gus}").Ok<BallotView>();
        Assert.Equal([Guid.Empty, Guid.Empty, azul], read.Places);

        await asGus.Put($"{Link}/ballots/{gus}", new BallotInput([Guid.Empty, Guid.Empty, Guid.Empty, azul], [], [])).Refused(HttpStatusCode.BadRequest, "too-many-ranks");
    }

    /// <summary>A cancelled night takes no picks, from the person or from an organiser (#113), as it takes no sign-ups.</summary>
    [Fact]
    [Covers("PUT", "/api/me/nights/{id:guid}/ballot")]
    [Covers("PUT", "/api/game-nights/{id:guid}/ballots/{personId:guid}")]
    public async Task A_ballot_on_a_cancelled_night_is_refused()
    {
        var made = await app.Organiser.Post("/api/game-nights", new { date = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(31), startTime = "14:00" }).Ok<GameNightDto>();
        var night = made.Id.Value;
        await app.Organiser.Put($"/api/game-nights/{night}/registrations/{app.Dana.Value}", new { registered = true }).Ok();
        await app.Organiser.Post($"/api/game-nights/{night}/phases/Voting/open", new { until = (DateTimeOffset?)null }).Ok();
        await app.Member.Put($"/api/me/nights/{night}/ballot", new BallotInput([], [], [], AnyGame: true)).Ok<BallotView>();
        await app.Organiser.Post($"/api/game-nights/{night}/cancel").Ok();

        // A cancelled night has left the person's nights, so theirs is not found; an organiser's reaches the night itself.
        await app.Member.Put($"/api/me/nights/{night}/ballot", new BallotInput([], [], [])).Refused(HttpStatusCode.NotFound, "night-not-found");
        await app.Organiser.Put($"/api/game-nights/{night}/ballots/{app.Dana.Value}", new BallotInput([], [], [])).Refused(HttpStatusCode.Conflict, "night-not-open");
        using var scope = app.Services.CreateScope();
        var refused = await scope.ServiceProvider.GetRequiredService<IRankOfferedGames>().CastAsync(new(night), app.Dana, [], [], [], app.Dana, GameKnights.SharedKernel.Events.Channel.SignedIn, TestContext.Current.CancellationToken);
        Assert.Equal("night-not-open", refused.Refusal?.Code);
    }

    /// <summary>
    /// The assistant's set_my_picks on a Democracy night (#113): an empty place is kept, so a game picked 3rd only stays the
    /// 3rd, as on Sheet view, and get_my_picks and Sheet view say the same.
    /// </summary>
    [Fact]
    public async Task Set_my_picks_keeps_empty_places_on_a_Democracy_night()
    {
        var ct = TestContext.Current.CancellationToken;
        var azul = await app.GameAsync("Azul");
        var api = ToolApi.For(app.Member);
        Assert.Equal("Democracy", (await api.GetMyNightAsync(app.Night.Value, ct: ct)).Value!.Mode);

        var saved = await GameKnights.Selection.Mcp.GameChoiceTools.SetMyPicks(api, app.Night.Value, [Guid.Empty, Guid.Empty, azul], null, null, ct: ct);

        Assert.Equal([Guid.Empty, Guid.Empty, azul], saved.Ballot.Places);
        Assert.Equal([azul], saved.Ballot.Ranks);
        Assert.Equal([Guid.Empty, Guid.Empty, azul], (await GameKnights.Selection.Mcp.GameChoiceTools.GetMyPicks(api, app.Night.Value, ct)).Ballot.Places);
        var mine = (await api.GetDemocracyNightAsync(app.Night.Value, ct: ct)).Value!.Participants!.Single(p => p.Id == app.Dana.Value);
        Assert.Equal([null, null, azul], mine.Ranks.Select(g => g?.Id));
    }

    /// <summary>
    /// FR-021 (#113): any game in place of picks, through the club link, signed in and by the assistant: one or the other, the
    /// "Not for me" marks kept, no remembered OK beside it, counted as having picked, and cleared by withdrawing.
    /// </summary>
    [Fact]
    [Covers("PUT", "/api/n/{link}/nights/{nightId:guid}/ballots/{personId:guid}")]
    [Covers("PUT", "/api/me/nights/{id:guid}/ballot")]
    public async Task Any_game_replaces_the_picks_and_a_pick_replaces_any_game()
    {
        var ct = TestContext.Current.CancellationToken;
        var (azul, catan, splendor, codenames) = (await app.GameAsync("Azul"), await app.GameAsync("CATAN"), await app.GameAsync("Splendor"), await app.GameAsync("Codenames"));
        // Ellis is the only one of these tests' people on this night's list who also withdraws, so they come back at the end.
        var ellis = app.As(app.Ellis);
        var mine = $"/api/me/nights/{app.Night.Value}/ballot";
        await ellis.Put(mine, new BallotInput([azul], [catan], [codenames], new Dictionary<Guid, string> { [azul] = "NeedsTeach" })).Ok();

        await ellis.Put(mine, new { ranks = new[] { Guid.Empty, azul }, ok = Array.Empty<Guid>(), no = Array.Empty<Guid>(), anyGame = true }).Refused(HttpStatusCode.BadRequest, "any-game-with-picks");
        await ellis.Put(mine, new { ranks = Array.Empty<Guid>(), ok = new[] { azul }, no = Array.Empty<Guid>(), anyGame = true }).Refused(HttpStatusCode.BadRequest, "any-game-with-picks");

        var any = await ellis.Put(mine, new { ranks = Array.Empty<Guid>(), ok = Array.Empty<Guid>(), no = Array.Empty<Guid>(), anyGame = true }).Ok<BallotView>();
        Assert.True(any.AnyGame);
        Assert.Empty(any.Ranks.Concat(any.Places!).Concat(any.Ok));
        Assert.Empty(any.Teach!);
        Assert.Equal([codenames], any.No);

        // Ellis's OK on CATAN is remembered, but never offered beside any game; everyone sees it.
        var read = await ellis.Get($"{mine}?includeRemembered=true").Ok<BallotView>();
        Assert.True(read.AnyGame);
        Assert.Empty(read.RememberedOk!);
        var card = (await ToolApi.For(app.Organiser).GetDemocracyNightAsync(app.Night.Value, ct: ct)).Value!.Participants!.Single(p => p.Id == app.Ellis.Value);
        Assert.True(card.AnyGame);
        Assert.All(card.Ranks, g => Assert.Null(g));
        var person = (await ToolApi.For(app.Organiser).GetMyNightAsync(app.Night.Value, ct: ct)).Value!.Participants!.Single(p => p.Id == app.Ellis.Value);
        Assert.True(person.AnyGame);
        // It is in the audit trail.
        var audited = (await app.Organiser.Get($"/api/audit?person={app.Ellis.Value}&kind=VotesChanged").Ok()).GetProperty("entries")[0].GetProperty("after").GetString()!;
        Assert.Contains("\"anyGame\":true", audited, StringComparison.Ordinal);

        // The assistant: refused with both, and a game picked later replaces it without the earlier picks coming back.
        var tools = ToolApi.For(ellis);
        var both = await Assert.ThrowsAnyAsync<Exception>(() => GameKnights.Selection.Mcp.GameChoiceTools.SetMyPicks(tools, app.Night.Value, [azul], null, null, true, ct: ct));
        Assert.Contains("any-game-with-picks", both.Message, StringComparison.Ordinal);
        Assert.True((await GameKnights.Selection.Mcp.GameChoiceTools.GetMyPicks(tools, app.Night.Value, ct)).AnyGame);
        // Teach answers need a pick, so they change nothing.
        Assert.True((await GameKnights.Selection.Mcp.TeachTools.SetTeachAnswers(tools, app.Night.Value, [azul], null, ct)).AnyGame);
        var picked = await GameKnights.Selection.Mcp.GameChoiceTools.SetMyPicks(tools, app.Night.Value, [Guid.Empty, splendor], null, null, ct: ct);
        Assert.False(picked.AnyGame);
        Assert.Equal([Guid.Empty, splendor], picked.Ballot.Places);
        Assert.True((await GameKnights.Selection.Mcp.GameChoiceTools.SetMyPicks(tools, app.Night.Value, [], null, null, true, ct: ct)).AnyGame);

        // Withdrawing from the night clears it, and coming back doesn't bring it back.
        await ellis.Delete($"/api/me/nights/{app.Night.Value}/registration").Ok();
        await ellis.Put($"/api/me/nights/{app.Night.Value}/registration", new { }).Ok();
        Assert.False((await ellis.Get(mine).Ok<BallotView>()).AnyGame);
        await ellis.Put(mine, new BallotInput([azul], [], [])).Ok();
    }

    /// <summary>
    /// FR-027 (#113): how heavy someone on any game would like it, through every way a ballot is set and everywhere any game is
    /// read; refused without any game, or as any other word.
    /// </summary>
    [Fact]
    [Covers("PUT", "/api/n/{link}/nights/{nightId:guid}/ballots/{personId:guid}")]
    [Covers("PUT", "/api/me/nights/{id:guid}/ballot")]
    [Covers("PUT", "/api/game-nights/{id:guid}/ballots/{personId:guid}")]
    public async Task How_heavy_is_said_with_any_game_and_read_wherever_any_game_is()
    {
        var ct = TestContext.Current.CancellationToken;
        var azul = await app.GameAsync("Azul");
        var gus = app.NameOnly["Gus"].Value;
        var ways = new[]
        {
            (Who: gus, By: await app.AttendeeAsAsync(app.NameOnly["Gus"]), Url: $"{Link}/ballots/{gus}"),
            (Who: app.Dana.Value, By: app.Member, Url: $"/api/me/nights/{app.Night.Value}/ballot"),
            (Who: app.Dana.Value, By: app.Organiser, Url: $"/api/game-nights/{app.Night.Value}/ballots/{app.Dana.Value}"),
        };
        var asked = ToolApi.For(app.Organiser);
        foreach (var (who, by, url) in ways)
        {
            async Task<string?> Everywhere(bool anyGame)
            {
                var card = (await asked.GetDemocracyNightAsync(app.Night.Value, ct: ct)).Value!.Participants!.Single(p => p.Id == who);
                var person = (await asked.GetMyNightAsync(app.Night.Value, ct: ct)).Value!.Participants!.Single(p => p.Id == who);
                Assert.Equal((anyGame, anyGame), (card.AnyGame, person.AnyGame));
                Assert.Equal(card.PreferredComplexity, person.PreferredComplexity);
                return card.PreferredComplexity;
            }

            foreach (var heavy in new[] { "Light", "Medium", "Heavy" })
            {
                Assert.Equal(heavy, (await by.Put(url, new { anyGame = true, preferredComplexity = heavy }).Ok<BallotView>()).PreferredComplexity);
                Assert.Equal(heavy, await Everywhere(true));
            }

            await by.Put(url, new { anyGame = true, preferredComplexity = "Very heavy" }).Refused(HttpStatusCode.BadRequest, "complexity-unknown");
            await by.Put(url, new { preferredComplexity = "Light" }).Refused(HttpStatusCode.BadRequest, "complexity-without-any-game");
            await by.Put(url, new { ranks = new[] { azul }, preferredComplexity = "Light" }).Refused(HttpStatusCode.BadRequest, "complexity-without-any-game");
            Assert.Equal("Heavy", await Everywhere(true));

            // Nothing picked and any game not mentioned: both stay. Any game said again without it: no preference.
            Assert.Equal("Heavy", (await by.Put(url, new { }).Ok<BallotView>()).PreferredComplexity);
            Assert.Null((await by.Put(url, new { anyGame = true }).Ok<BallotView>()).PreferredComplexity);
            Assert.Null(await Everywhere(true));

            await by.Put(url, new { anyGame = true, preferredComplexity = "Light" }).Ok();
            Assert.Null((await by.Put(url, new { ranks = new[] { azul } }).Ok<BallotView>()).PreferredComplexity);
            Assert.Null(await Everywhere(false));
        }

        // The assistant, and the audit trail.
        var tools = ToolApi.For(app.Member);
        Assert.Equal("Medium", (await GameKnights.Selection.Mcp.GameChoiceTools.SetMyPicks(tools, app.Night.Value, [], null, null, true, "Medium", ct)).PreferredComplexity);
        Assert.Equal("Medium", (await GameKnights.Selection.Mcp.GameChoiceTools.GetMyPicks(tools, app.Night.Value, ct)).PreferredComplexity);
        var audited = (await app.Organiser.Get($"/api/audit?person={app.Dana.Value}&kind=VotesChanged").Ok()).GetProperty("entries")[0].GetProperty("after").GetString()!;
        Assert.Contains("\"preferredComplexity\":\"Medium\"", audited, StringComparison.Ordinal);
        var refused = await Assert.ThrowsAnyAsync<Exception>(() => GameKnights.Selection.Mcp.GameChoiceTools.SetMyPicks(tools, app.Night.Value, [azul], null, null, null, "Light", ct));
        Assert.Contains("complexity-without-any-game", refused.Message, StringComparison.Ordinal);
        await app.Member.Put($"/api/me/nights/{app.Night.Value}/ballot", new BallotInput([azul], [], [])).Ok();
    }

    /// <summary>"Have picked" counts someone on any game, on the dashboard and on Night control.</summary>
    [Fact]
    [Covers("GET", "/api/dashboard")]
    [Covers("GET", "/api/night-control")]
    public async Task Any_game_counts_as_having_picked()
    {
        var gus = app.NameOnly["Gus"];
        await app.Organiser.Put($"/api/game-nights/{app.Night.Value}/registrations/{gus.Value}", new { registered = true }).Ok();
        var asGus = await app.AttendeeAsAsync(gus);
        async Task<(int Dashboard, string Control)> CountsAsync() => (
            (await app.Organiser.Get("/api/dashboard").Ok()).GetProperty("picked").GetInt32(),
            System.Text.RegularExpressions.Regex.Match((await app.Organiser.Get($"/api/night-control?night={app.Night.Value}").Ok()).GetRawText(), @"\d+ of \d+ have picked").Value);

        await asGus.Put($"{Link}/ballots/{gus.Value}", new BallotInput([], [], [], AnyGame: false)).Ok();
        var without = await CountsAsync();
        await asGus.Put($"{Link}/ballots/{gus.Value}", new BallotInput([], [], [], AnyGame: true)).Ok();
        var with = await CountsAsync();
        await asGus.Put($"{Link}/ballots/{gus.Value}", new BallotInput([], [], [], AnyGame: false)).Ok();

        Assert.Equal(without.Dashboard + 1, with.Dashboard);
        Assert.NotEqual(without.Control, with.Control);
    }

    /// <summary>FR-017: a game its host withdraws empties only its own place, so the ballot read can be saved again as it is.</summary>
    [Fact]
    [Covers("GET", "/api/n/{link}/nights/{nightId:guid}/ballots/{personId:guid}")]
    public async Task A_withdrawn_game_empties_its_own_place_only()
    {
        var gus = app.NameOnly["Gus"];
        await app.Organiser.Put($"/api/game-nights/{app.Night.Value}/registrations/{gus.Value}", new { registered = true }).Ok();
        var asGus = await app.AttendeeAsAsync(gus);
        var azul = await app.GameAsync("Azul");
        var brought = await app.Organiser.Post($"/api/game-nights/{app.Night.Value}/nominations/for/{app.Blair.Value}",
            new { notOnBgg = new { name = "Soon gone", minPlayers = 2, maxPlayers = 4, playingTimeMinutes = 30 }, preferred = false }).Ok<HostCallView>();
        var (gone, nomination) = (brought.Mine[^1].Game.Id, brought.Mine[^1].NominationId);
        await asGus.Put($"{Link}/ballots/{gus.Value}", new BallotInput([gone, azul], [], [])).Ok();

        await app.Organiser.Delete($"/api/game-nights/{app.Night.Value}/nominations/for/{app.Blair.Value}/{nomination}").Ok();

        var read = await asGus.Get($"{Link}/ballots/{gus.Value}").Ok<BallotView>();
        Assert.Equal([Guid.Empty, azul], read.Places);
        Assert.False(read.AnyGame);
        await asGus.Put($"{Link}/ballots/{gus.Value}", new BallotInput(read.Places!, read.Ok, read.No)).Ok();
    }

    [Fact]
    public async Task An_account_holders_ballot_is_changed_by_them_alone()
    {
        var catan = await app.GameAsync("CATAN");
        await app.Anonymous.Put($"{Link}/ballots/{app.Dana.Value}", new BallotInput([catan], [], [])).Refused(HttpStatusCode.Forbidden, "not-yours");
        await app.As(app.Ellis).Put($"{Link}/ballots/{app.Dana.Value}", new BallotInput([catan], [], [])).Refused(HttpStatusCode.Forbidden, "not-yours");

        // Signed in as herself, through the link, it is her own (FR-003).
        var own = await app.Member.Put($"{Link}/ballots/{app.Dana.Value}", new BallotInput([catan], [], [])).Ok<BallotView>();
        Assert.Equal([catan], own.Ranks);
    }

    [Fact]
    public async Task Nobody_changes_a_name_only_members_picks_but_them()
    {
        // FR-305-9: each person changes only their own picks, a name without an account included.
        var gus = app.NameOnly["Gus"];
        var azul = await app.GameAsync("Azul");
        var body = new BallotInput([azul], [], []);

        await app.Anonymous.Put($"{Link}/ballots/{gus.Value}", body).Refused(HttpStatusCode.Forbidden, "not-yours");
        await (await app.AttendeeAsync()).Put($"{Link}/ballots/{gus.Value}", body).Refused(HttpStatusCode.Forbidden, "not-yours");
        await app.As(app.Ellis).Put($"{Link}/ballots/{gus.Value}", body).Refused(HttpStatusCode.Forbidden, "not-yours");
        await app.Organiser.Put($"{Link}/ballots/{gus.Value}", body).Refused(HttpStatusCode.Forbidden, "not-yours");
        var someoneElse = app.NameOnly.First(p => p.Key != "Gus").Value;
        await (await app.AttendeeAsAsync(someoneElse)).Put($"{Link}/ballots/{gus.Value}", body).Refused(HttpStatusCode.Forbidden, "not-yours");
    }

    [Fact]
    [Covers("GET", "/api/me/nights/{id:guid}/ballot")]
    [Covers("PUT", "/api/me/nights/{id:guid}/ballot")]
    public async Task A_member_reads_and_changes_their_own_ballot()
    {
        var pandemic = await app.GameAsync("Pandemic");
        var splendor = await app.GameAsync("Splendor");
        var mine = await app.As(app.Ellis).Get($"/api/me/nights/{app.Night.Value}/ballot").Ok<BallotView>();
        Assert.Equal(app.Ellis.Value, mine.PersonId);
        Assert.NotEmpty(mine.Ranks);

        var changed = await app.As(app.Ellis).Put($"/api/me/nights/{app.Night.Value}/ballot",
            new BallotInput([splendor, pandemic], [], [], new Dictionary<Guid, string> { [splendor] = "NeedsTeach" })).Ok<BallotView>();
        Assert.Equal([splendor, pandemic], changed.Ranks);
        Assert.Equal("NeedsTeach", changed.Teach![splendor]);

        await app.Anonymous.Get($"/api/me/nights/{app.Night.Value}/ballot").Forbidden();
        await app.Anonymous.Put($"/api/me/nights/{app.Night.Value}/ballot", new BallotInput([], [], [])).Forbidden();
        // Blair is not signed up for the second night, so has no ballot to change there.
        await app.PlainOrganiser.Put($"/api/me/nights/{app.NextNight.Value}/ballot", new BallotInput([], [], [])).Refused(HttpStatusCode.Conflict);
    }
}

/// <summary>
/// The host call over HTTP (contracts/http-api.md, Members and Open link; FR-012 to FR-012d, FR-037, FR-046a): a member
/// nominates and changes their games while the host call is open, a name-only member does it through the link,
/// an organiser for anyone at any time; a host sees the points for their own games only (T146).
/// </summary>
public sealed class HostCallTests(ApiApp app) : IClassFixture<ApiApp>
{
    private string Next => $"/api/game-nights/{app.NextNight.Value}";

    [Fact]
    [Covers("GET", "/api/game-nights/{id:guid}/host-call")]
    [Covers("GET", "/api/host-call")]
    public async Task A_host_sees_points_for_their_own_games_only()
    {
        var casey = await app.Host.Get($"/api/game-nights/{app.Night.Value}/host-call?includePoints=true").Ok<HostCallView>();
        Assert.Equal(2, casey.Mine.Count);
        Assert.Contains(casey.Mine, m => m.Game.Name.StartsWith("CATAN", StringComparison.OrdinalIgnoreCase) && m.Points > 0);
        Assert.All(casey.Mine, m => Assert.True(m is { NeedsTeach: not null, TableTeachByDefault: not null }));
        Assert.All(casey.Mine, m => Assert.DoesNotContain(m.Game.Name, new[] { "Pandemic", "Wingspan", "Azul", "Codenames" }));

        var dana = await app.Member.Get($"/api/game-nights/{app.Night.Value}/host-call").Ok<HostCallView>();
        Assert.Empty(dana.Mine);
        Assert.False(dana.CanNominate);

        var current = await app.Host.Get("/api/host-call").Ok<HostCallView>();
        Assert.Equal(app.Night.Value, current.GameNightId);
        await app.Anonymous.Get("/api/host-call").Forbidden();
        await app.Anonymous.Get($"/api/game-nights/{app.Night.Value}/host-call").Forbidden();
    }

    /// <summary>Whether every nomination in the answer gives the points so far, the teach count and the teach default; null when only some do.</summary>
    internal static bool? GivesPoints(JsonElement answer)
    {
        var given = answer.GetProperty("mine").EnumerateArray()
            .SelectMany(m => new[] { "points", "needsTeach", "tableTeachByDefault" }.Select(field => m.TryGetProperty(field, out _))).ToList();
        Assert.NotEmpty(given);
        return given.All(g => g) ? true : given.Any(g => g) ? null : false;
    }

    [Fact]
    public async Task The_points_so_far_are_given_only_when_asked_for_on_a_read_and_on_every_change()
    {
        foreach (var read in (string[])[$"/api/game-nights/{app.Night.Value}/host-call", "/api/host-call"])
        {
            Assert.False(GivesPoints(await app.Host.Get(read).Ok()));
            Assert.True(GivesPoints(await app.Host.Get($"{read}?includePoints=true").Ok()));
        }

        var ellis = app.As(app.Ellis);
        var forEllis = $"{Next}/nominations/for/{app.Ellis.Value}";
        var own = (string name) => new { preferred = false, notOnBgg = new { name, minPlayers = 2, maxPlayers = 5, playingTimeMinutes = 45 } };
        Assert.False(GivesPoints(await ellis.Post($"{Next}/nominations", own("Stays put")).Ok()));
        var added = await ellis.Post($"{Next}/nominations?includePoints=true", own("Changed about")).Ok();
        Assert.True(GivesPoints(added));
        var mine = added.GetProperty("mine").EnumerateArray().Single(m => m.GetProperty("game").GetProperty("name").GetString() == "Changed about");
        var nomination = $"{Next}/nominations/{mine.GetProperty("nominationId").GetGuid()}";

        (string Path, Func<string, Task<JsonElement>> Change)[] changes =
        [
            ($"{nomination}/preferred", p => ellis.Post(p).Ok()),
            ($"{nomination}/players", p => ellis.Put(p, new { minPlayers = 2, maxPlayers = 3 }).Ok()),
            ($"{nomination}/teaching", p => ellis.Put(p, new { teaching = "WillingToTeach" }).Ok()),
            ($"{nomination}/table-teach", p => ellis.Put(p, new { on = (bool?)null }).Ok()),
            ($"{nomination}/tutorial", p => ellis.Put(p, new { tutorialLink = "https://example.test/how" }).Ok()),
            ($"{Next}/games/{mine.GetProperty("game").GetProperty("id").GetGuid()}", p => ellis.Put(p, new { name = "Changed about", minPlayers = 2, maxPlayers = 4, playingTimeMinutes = 45 }).Ok()),
        ];
        foreach (var (path, change) in changes)
        {
            Assert.False(GivesPoints(await change(path)));
            Assert.True(GivesPoints(await change($"{path}?includePoints=true")));
        }

        Assert.False(GivesPoints(await ellis.Post($"{nomination}/expansions", new { name = "One" }).Ok()));
        Assert.True(GivesPoints(await ellis.Post($"{nomination}/expansions?includePoints=true", new { name = "Two" }).Ok()));
        Assert.False(GivesPoints(await ellis.Delete($"{nomination}/expansions?name=One").Ok()));
        Assert.True(GivesPoints(await ellis.Delete($"{nomination}/expansions?name=Two&includePoints=true").Ok()));

        Assert.True(GivesPoints(await ellis.Delete($"{nomination}?includePoints=true").Ok()));
        var forThem = await app.Organiser.Post($"{forEllis}?includePoints=true", own("Offered for them")).Ok();
        Assert.True(GivesPoints(forThem));
        var offered = forThem.GetProperty("mine").EnumerateArray().Single(m => m.GetProperty("game").GetProperty("name").GetString() == "Offered for them");
        var after = await app.Organiser.Delete($"{forEllis}/{offered.GetProperty("nominationId").GetGuid()}").Ok();
        Assert.False(GivesPoints(after));

        // The other tests here share this night: nothing stays offered.
        var kept = after.GetProperty("mine").EnumerateArray().Single(m => m.GetProperty("game").GetProperty("name").GetString() == "Stays put");
        await ellis.Delete($"{Next}/nominations/{kept.GetProperty("nominationId").GetGuid()}").Ok();
    }

    [Fact]
    [Covers("POST", "/api/game-nights/{id:guid}/nominations")]
    [Covers("POST", "/api/game-nights/{id:guid}/nominations/{nid:guid}/preferred")]
    [Covers("PUT", "/api/game-nights/{id:guid}/nominations/{nid:guid}/players")]
    [Covers("POST", "/api/game-nights/{id:guid}/nominations/{nid:guid}/expansions")]
    [Covers("DELETE", "/api/game-nights/{id:guid}/nominations/{nid:guid}/expansions")]
    [Covers("PUT", "/api/game-nights/{id:guid}/nominations/{nid:guid}/teaching")]
    [Covers("PUT", "/api/game-nights/{id:guid}/nominations/{nid:guid}/table-teach")]
    [Covers("PUT", "/api/game-nights/{id:guid}/nominations/{nid:guid}/tutorial")]
    [Covers("DELETE", "/api/game-nights/{id:guid}/nominations/{nid:guid}")]
    public async Task A_member_nominates_a_game_and_sets_it_up()
    {
        var dana = app.As(app.Dana);
        var azul = await app.GameAsync("Azul");
        var view = await dana.Post($"{Next}/nominations", new { gameId = azul, preferred = false }).Ok<HostCallView>();
        var nomination = Assert.Single(view.Mine);
        var nid = nomination.NominationId;
        await dana.Post($"{Next}/nominations", new { gameId = azul, preferred = false }).Refused(HttpStatusCode.Conflict, "already-nominated");

        Assert.True((await dana.Post($"{Next}/nominations/{nid}/preferred").Ok<HostCallView>()).Mine.Single().Preferred);
        var players = await dana.Put($"{Next}/nominations/{nid}/players", new { minPlayers = 2, maxPlayers = 3 }).Ok<HostCallView>();
        Assert.Equal((2, 3), (players.Mine.Single().MinPlayers, players.Mine.Single().MaxPlayers));
        await dana.Put($"{Next}/nominations/{nid}/players", new { minPlayers = 4, maxPlayers = 2 }).Refused(HttpStatusCode.BadRequest);

        var withExpansion = await dana.Post($"{Next}/nominations/{nid}/expansions", new { bggId = (int?)null, name = "Promo tiles" }).Ok<HostCallView>();
        Assert.Contains("Promo tiles", withExpansion.Mine.Single().Expansions);
        var without = await dana.Delete($"{Next}/nominations/{nid}/expansions?name=Promo%20tiles").Ok<HostCallView>();
        Assert.DoesNotContain("Promo tiles", without.Mine.Single().Expansions);

        Assert.Equal("WillingToTeach", (await dana.Put($"{Next}/nominations/{nid}/teaching", new { teaching = "WillingToTeach" }).Ok<HostCallView>()).Mine.Single().Teaching);
        await dana.Put($"{Next}/nominations/{nid}/teaching", new { teaching = "Juggle" }).Refused(HttpStatusCode.BadRequest, "teaching-unknown");
        Assert.True((await dana.Put($"{Next}/nominations/{nid}/table-teach", new { on = true }).Ok<HostCallView>()).Mine.Single().TableTeach);
        var tutorial = await dana.Put($"{Next}/nominations/{nid}/tutorial", new { tutorialLink = "https://example.test/how-to-play" }).Ok<HostCallView>();
        Assert.Equal("https://example.test/how-to-play", tutorial.Mine.Single().TutorialLink);
        await dana.Put($"{Next}/nominations/{nid}/tutorial", new { tutorialLink = "not a link" }).Refused(HttpStatusCode.BadRequest, "tutorial-link-invalid");

        // Another member cannot change it.
        await app.As(app.Ellis).Put($"{Next}/nominations/{nid}/players", new { minPlayers = 2, maxPlayers = 4 }).Forbidden();
        await app.As(app.Ellis).Delete($"{Next}/nominations/{nid}").Forbidden();

        Assert.Empty((await dana.Delete($"{Next}/nominations/{nid}").Ok<HostCallView>()).Mine);
    }

    [Fact]
    public async Task The_host_call_closed_refuses_a_members_nomination()
    {
        var azul = await app.GameAsync("Azul");
        await app.As(app.Ellis).Post($"/api/game-nights/{app.Night.Value}/nominations", new { gameId = azul, preferred = false })
            .Refused(HttpStatusCode.Conflict, "host-call-closed");
        await app.Anonymous.Post($"{Next}/nominations", new { gameId = azul, preferred = false }).Forbidden();
    }

    [Fact]
    [Covers("POST", "/api/game-nights/{id:guid}/nominations/for/{personId:guid}")]
    [Covers("DELETE", "/api/game-nights/{id:guid}/nominations/for/{personId:guid}/{nid:guid}")]
    public async Task An_organiser_nominates_for_a_member_at_any_time()
    {
        var splendor = await app.GameAsync("Splendor");
        var ellis = await app.Organiser.Post($"/api/game-nights/{app.Night.Value}/nominations/for/{app.Ellis.Value}", new { gameId = splendor, preferred = false }).Ok<HostCallView>();
        var nid = Assert.Single(ellis.Mine).NominationId;
        await app.Member.Post($"/api/game-nights/{app.Night.Value}/nominations/for/{app.Ellis.Value}", new { gameId = splendor, preferred = false }).Forbidden();
        await app.Member.Delete($"/api/game-nights/{app.Night.Value}/nominations/for/{app.Ellis.Value}/{nid}").Forbidden();

        var after = await app.Organiser.Delete($"/api/game-nights/{app.Night.Value}/nominations/for/{app.Ellis.Value}/{nid}").Ok<HostCallView>();
        Assert.Empty(after.Mine);
    }

    [Fact]
    [Covers("PUT", "/api/game-nights/{id:guid}/games/{gameId:guid}")]
    public async Task A_host_adds_a_game_not_on_bgg_and_changes_it()
    {
        var ellis = app.As(app.Ellis);
        var added = await ellis.Post($"{Next}/nominations", new { preferred = false, notOnBgg = new { name = "Kitchen Table Quest", minPlayers = 2, maxPlayers = 5, playingTimeMinutes = 45 } }).Ok<HostCallView>();
        var game = Assert.Single(added.Mine).Game;
        var changed = await ellis.Put($"{Next}/games/{game.Id}", new { name = "Kitchen Table Quest II", minPlayers = 2, maxPlayers = 6, playingTimeMinutes = 60 }).Ok<HostCallView>();
        Assert.Equal("Kitchen Table Quest II", changed.Mine.Single().Game.Name);

        // Only its host changes it.
        await app.As(app.Dana).Put($"{Next}/games/{game.Id}", new { name = "Mine now", minPlayers = 2, maxPlayers = 6, playingTimeMinutes = 60 }).Forbidden();
    }
}

/// <summary>The host call through the club link, for a host with no account (decided 2026-12-09).</summary>
public sealed class LinkHostCallTests(ApiApp app) : IClassFixture<ApiApp>
{
    private string Host(Guid person) => $"/api/n/{app.ClubLink}/nights/{app.NextNight.Value}/host-call/{person}";

    [Fact]
    [Covers("GET", "/api/n/{link}/nights/{nightId:guid}/host-call/{personId:guid}")]
    [Covers("POST", "/api/n/{link}/nights/{nightId:guid}/host-call/{personId:guid}/nominations")]
    [Covers("POST", "/api/n/{link}/nights/{nightId:guid}/host-call/{personId:guid}/nominations/{nid:guid}/preferred")]
    [Covers("PUT", "/api/n/{link}/nights/{nightId:guid}/host-call/{personId:guid}/nominations/{nid:guid}/players")]
    [Covers("POST", "/api/n/{link}/nights/{nightId:guid}/host-call/{personId:guid}/nominations/{nid:guid}/expansions")]
    [Covers("DELETE", "/api/n/{link}/nights/{nightId:guid}/host-call/{personId:guid}/nominations/{nid:guid}/expansions")]
    [Covers("PUT", "/api/n/{link}/nights/{nightId:guid}/host-call/{personId:guid}/nominations/{nid:guid}/teaching")]
    [Covers("PUT", "/api/n/{link}/nights/{nightId:guid}/host-call/{personId:guid}/nominations/{nid:guid}/table-teach")]
    [Covers("PUT", "/api/n/{link}/nights/{nightId:guid}/host-call/{personId:guid}/nominations/{nid:guid}/tutorial")]
    [Covers("DELETE", "/api/n/{link}/nights/{nightId:guid}/host-call/{personId:guid}/nominations/{nid:guid}")]
    [Covers("PUT", "/api/n/{link}/nights/{nightId:guid}/host-call/{personId:guid}/games/{gameId:guid}")]
    public async Task A_name_only_member_hosts_through_the_link()
    {
        var jo = app.NameOnly["Jo"].Value;
        var link = app.Anonymous;
        Assert.Empty((await link.Get(Host(jo)).Ok<HostCallView>()).Mine);

        var codenames = await app.GameAsync("Codenames");
        var nid = Assert.Single((await link.Post($"{Host(jo)}/nominations", new { gameId = codenames, preferred = false }).Ok<HostCallView>()).Mine).NominationId;
        var n = $"{Host(jo)}/nominations/{nid}";
        Assert.True((await link.Post($"{n}/preferred").Ok<HostCallView>()).Mine.Single().Preferred);
        // The points so far come only when asked for, as for a signed-in host.
        Assert.False(HostCallTests.GivesPoints(await link.Get(Host(jo)).Ok()));
        Assert.True(HostCallTests.GivesPoints(await link.Get($"{Host(jo)}?includePoints=true").Ok()));
        Assert.True(HostCallTests.GivesPoints(await link.Post($"{n}/preferred?includePoints=true").Ok()));
        Assert.Equal(6, (await link.Put($"{n}/players", new { minPlayers = 4, maxPlayers = 6 }).Ok<HostCallView>()).Mine.Single().MaxPlayers);
        Assert.Contains("Deep Undercover", (await link.Post($"{n}/expansions", new { name = "Deep Undercover" }).Ok<HostCallView>()).Mine.Single().Expansions);
        Assert.Empty((await link.Delete($"{n}/expansions?name=Deep%20Undercover").Ok<HostCallView>()).Mine.Single().Expansions);
        Assert.Equal("WillingToTeach", (await link.Put($"{n}/teaching", new { teaching = "WillingToTeach" }).Ok<HostCallView>()).Mine.Single().Teaching);
        Assert.False((await link.Put($"{n}/table-teach", new { on = false }).Ok<HostCallView>()).Mine.Single().TableTeach);
        Assert.Equal("https://example.test/rules", (await link.Put($"{n}/tutorial", new { tutorialLink = "https://example.test/rules" }).Ok<HostCallView>()).Mine.Single().TutorialLink);
        Assert.Empty((await link.Delete(n).Ok<HostCallView>()).Mine);

        var own = await link.Post($"{Host(jo)}/nominations", new { preferred = false, notOnBgg = new { name = "Garden Gnomes", minPlayers = 2, maxPlayers = 4, playingTimeMinutes = 30 } }).Ok<HostCallView>();
        var game = own.Mine.Single().Game.Id;
        Assert.Equal("Garden Gnomes Deluxe", (await link.Put($"{Host(jo)}/games/{game}", new { name = "Garden Gnomes Deluxe", minPlayers = 2, maxPlayers = 4, playingTimeMinutes = 30 }).Ok<HostCallView>()).Mine.Single().Game.Name);
    }

    [Fact]
    public async Task An_account_holders_games_are_changed_only_by_them_signed_in()
    {
        var azul = await app.GameAsync("Azul");
        await app.Anonymous.Post($"{Host(app.Dana.Value)}/nominations", new { gameId = azul, preferred = false }).Refused(HttpStatusCode.Forbidden, "account-holder");
    }
}

/// <summary>
/// Remembered marks (FR-101-12): a member's last OK or Not for me on a game comes back on the picks read for games with
/// no mark tonight, to that member alone; the night's ballot is unchanged until the member saves.
/// </summary>
public sealed class RememberedMarkTests(ApiApp app) : IClassFixture<ApiApp>
{
    private string Link => $"/api/n/{app.ClubLink}/nights/{app.Night.Value}";

    [Fact]
    [Covers("GET", "/api/me/nights/{id:guid}/ballot")]
    [Covers("GET", "/api/n/{link}/nights/{nightId:guid}/ballots/{personId:guid}")]
    public async Task A_mark_is_remembered_for_the_member_alone_and_changing_it_updates_it()
    {
        var azul = await app.GameAsync("Azul");
        var codenames = await app.GameAsync("Codenames");
        var me = $"/api/me/nights/{app.Night.Value}/ballot";
        var ellis = app.As(app.Ellis);

        await ellis.Put(me, new BallotInput([], [azul], [codenames])).Ok();
        // Marks taken off tonight: the ballot holds none, the remembered ones come back to Ellis.
        var cleared = await ellis.Put(me, new BallotInput([], [], [])).Ok<BallotView>();
        Assert.Empty(cleared.Ok);
        var asked = $"{me}?includeRemembered=true";
        var read = await ellis.Get(asked).Ok<BallotView>();
        Assert.Empty(read.Ok);
        Assert.Empty(read.No);
        Assert.Equal([azul], read.RememberedOk);
        Assert.Equal([codenames], read.RememberedNo);

        Assert.Equal([azul], (await ellis.Get($"{Link}/ballots/{app.Ellis.Value}?includeRemembered=true").Ok<BallotView>()).RememberedOk);

        // Left out unless asked for, and never given to others, who asked or not.
        JsonElement[] without =
        [
            await ellis.Get(me).Ok(),
            await ellis.Get($"{Link}/ballots/{app.Ellis.Value}").Ok(),
            await app.Anonymous.Get($"{Link}/ballots/{app.Ellis.Value}?includeRemembered=true").Ok(),
        ];
        Assert.All(without, b => Assert.False(b.TryGetProperty("rememberedOk", out _) || b.TryGetProperty("rememberedNo", out _)));

        // Changing a mark updates the remembered one; a game marked tonight is not offered from last time.
        await ellis.Put(me, new BallotInput([], [codenames], [])).Ok();
        read = await ellis.Get(asked).Ok<BallotView>();
        Assert.Equal([codenames], read.Ok);
        Assert.Equal([azul], read.RememberedOk);
        Assert.Empty(read.RememberedNo!);
        await ellis.Put(me, new BallotInput([], [], [])).Ok();
        read = await ellis.Get(asked).Ok<BallotView>();
        Assert.Equal(new[] { azul, codenames }.Order(), read.RememberedOk!.Order());
    }
}

/// <summary>
/// The offered games' list filters over HTTP (FR-312-2, T029): players, playing time, teaching and "hide what I've picked"
/// on the signed-in night read; with none the night comes back as before, and "hide what I've picked" uses the caller's own
/// picks only.
/// </summary>
public sealed class OfferedGameFilterTests(ApiApp app) : IClassFixture<ApiApp>
{
    private string Night => $"/api/me/nights/{app.Night.Value}";

    [Fact]
    [Covers("GET", "/api/me/nights/{id:guid}")]
    public async Task The_offered_games_filter_by_players_playing_time_and_teaching()
    {
        var all = await app.As(app.Ellis).Get(Night).Ok<OpenLinkView>();
        Assert.Null(all.OfferedTotal);
        Assert.NotEmpty(all.OfferedGames!);
        var total = all.OfferedGames!.Count;

        var four = await app.As(app.Ellis).Get($"{Night}?players=4").Ok<OpenLinkView>();
        Assert.Equal(total, four.OfferedTotal);
        Assert.Equal(all.OfferedGames.Count(g => (g.MaxPlayers ?? g.Game.MaxPlayers) >= 4), four.OfferedGames!.Count);
        Assert.All(four.OfferedGames, g => Assert.True((g.MaxPlayers ?? g.Game.MaxPlayers) >= 4));

        foreach (var (band, minutes) in new[] { ("short", 30), ("medium", 60), ("long", 120) })
        {
            var timed = await app.As(app.Ellis).Get($"{Night}?playTime={band}").Ok<OpenLinkView>();
            Assert.Equal(all.OfferedGames.Count(g => g.Game.PlayingTimeMinutes <= minutes), timed.OfferedGames!.Count);
        }

        var taught = await app.As(app.Ellis).Get($"{Night}?teaching=true").Ok<OpenLinkView>();
        var known = await app.As(app.Ellis).Get($"{Night}?teaching=false").Ok<OpenLinkView>();
        Assert.All(taught.OfferedGames!, g => Assert.Equal("Willing to teach", g.Teaching));
        Assert.All(known.OfferedGames!, g => Assert.NotEqual("Willing to teach", g.Teaching));
        Assert.Equal(total, taught.OfferedGames!.Count + known.OfferedGames!.Count);

        await app.As(app.Ellis).Get($"{Night}?playTime=forever").Refused(HttpStatusCode.BadRequest, "invalid-filter");
        await app.As(app.Ellis).Get($"{Night}?players=0").Refused(HttpStatusCode.BadRequest, "invalid-filter");
        await app.Anonymous.Get($"{Night}?players=4").Forbidden();
    }

    /// <summary>The offered games' own read gives the games the night does, for the same filters, and a search by name, host or who picked them.</summary>
    [Fact]
    [Covers("GET", "/api/me/nights/{id:guid}/offered-games")]
    public async Task The_offered_games_alone_are_the_nights_own_with_its_filters_and_a_search()
    {
        var ellis = app.As(app.Ellis);
        static string Json(object? value) => JsonSerializer.Serialize(value);
        var night = await ellis.Get($"{Night}?includeShownMarks=true").Ok<OpenLinkView>();
        var games = await ellis.Get($"{Night}/offered-games").Ok<OfferedGamesView>();
        Assert.Equal(Json(night.OfferedGames), Json(games.OfferedGames));
        Assert.Equal(
            (night.GameNightId, night.Date, night.VotingOpen, night.MaxRanks, night.ShowOkMarks, night.ShowNoMarks, night.OfferedGames!.Count),
            (games.GameNightId, games.Date, games.VotingOpen, games.MaxRanks, (bool?)games.ShowOkMarks, (bool?)games.ShowNoMarks, games.OfferedTotal));

        foreach (var filter in new[] { "players=4", "playTime=medium", "teaching=true", "hidePicked=true" })
        {
            var (whole, alone) = (await ellis.Get($"{Night}?{filter}").Ok<OpenLinkView>(), await ellis.Get($"{Night}/offered-games?{filter}").Ok<OfferedGamesView>());
            Assert.Equal(Json(whole.OfferedGames), Json(alone.OfferedGames));
            Assert.Equal(whole.OfferedTotal, alone.OfferedTotal);
        }

        async Task<IReadOnlyList<Guid>> FoundAsync(string text) =>
            [.. (await ellis.Get($"{Night}/offered-games?search={Uri.EscapeDataString(text)}").Ok<OfferedGamesView>()).OfferedGames.Select(g => g.Game.Id)];
        var picked = night.OfferedGames.First(g => g.PickedBy.Count > 0);
        foreach (var text in new[] { picked.Game.Name, picked.HostNames[0], picked.PickedBy[0].Name })
        {
            Assert.Equal(new OfferedGameFinder(text, Sort: OfferedGameFinder.ByName).Apply(night.OfferedGames).Select(g => g.Game.Id).Order(), (await FoundAsync(text)).Order());
            Assert.Contains(picked.Game.Id, await FoundAsync(text));
        }

        Assert.Empty(await FoundAsync("no game is called this"));

        await ellis.Get($"{Night}/offered-games?playTime=forever").Refused(HttpStatusCode.BadRequest, "invalid-filter");
        await ellis.Get($"{Night}/offered-games?players=0").Refused(HttpStatusCode.BadRequest, "invalid-filter");
        await ellis.Get($"/api/me/nights/{Guid.NewGuid()}/offered-games").Refused(HttpStatusCode.NotFound, "night-not-found");
        await app.Anonymous.Get($"{Night}/offered-games").Forbidden();
        var (newcomer, _) = await app.NewAccountAsync("offered-games@example.test", "Newcomer Games");
        await newcomer.Get($"{Night}/offered-games").Refused(HttpStatusCode.Forbidden, "members-only");
        await newcomer.Get($"{Night}/offered-games?search=a&playTime=forever").Refused(HttpStatusCode.Forbidden, "members-only");
    }

    /// <summary>What can be picked is the night's own places, mode and games by name, and holds nobody else.</summary>
    [Fact]
    [Covers("GET", "/api/me/nights/{id:guid}/offered-games/to-pick")]
    public async Task What_can_be_picked_is_the_nights_places_mode_and_games_and_nothing_else()
    {
        var ellis = app.As(app.Ellis);
        var night = await ellis.Get(Night).Ok<OpenLinkView>();
        var toPick = await ellis.Get($"{Night}/offered-games/to-pick").Ok<OfferedGamesToPickView>();
        Assert.Equal((night.MaxRanks, night.Mode), (toPick.MaxRanks, toPick.Mode));
        Assert.Equal(night.OfferedGames!.Select(g => (g.Game.Id, g.Game.Name)), toPick.OfferedGames.Select(g => (g.Id, g.Name)));

        var json = await ellis.Get($"{Night}/offered-games/to-pick").Ok<JsonElement>();
        Assert.Equal(["maxRanks", "mode", "offeredGames", "picksFillInOrder"], json.EnumerateObject().Select(p => p.Name).Order());
        Assert.All(json.GetProperty("offeredGames").EnumerateArray(), g => Assert.Equal(["id", "name"], g.EnumerateObject().Select(p => p.Name).Order()));

        await ellis.Get($"/api/me/nights/{Guid.NewGuid()}/offered-games/to-pick").Refused(HttpStatusCode.NotFound, "night-not-found");
        await app.Anonymous.Get($"{Night}/offered-games/to-pick").Forbidden();
        var (newcomer, _) = await app.NewAccountAsync("games-to-pick@example.test", "Newcomer Picks");
        await newcomer.Get($"{Night}/offered-games/to-pick").Refused(HttpStatusCode.Forbidden, "members-only");
    }

    /// <summary>The assistant's picks tools are for the club's members, as what can be picked is: anyone else is told so, and nothing is saved.</summary>
    [Fact]
    public async Task The_picks_tools_are_for_the_clubs_members()
    {
        var ct = TestContext.Current.CancellationToken;
        var (client, id) = await app.NewAccountAsync("picks-tools@example.test", "Newcomer Tools");
        await app.Organiser.Put($"/api/game-nights/{app.Night.Value}/registrations/{id}", new { registered = true }).Ok();
        var api = ToolApi.For(client);

        var read = await Assert.ThrowsAsync<ModelContextProtocol.McpException>(() => GameChoiceTools.GetMyPicks(api, app.Night.Value, ct));
        var save = await Assert.ThrowsAsync<ModelContextProtocol.McpException>(() => GameChoiceTools.SetMyPicks(api, app.Night.Value, [], null, null, anyGame: true, ct: ct));

        var teach = await Assert.ThrowsAsync<ModelContextProtocol.McpException>(() => TeachTools.SetTeachAnswers(api, app.Night.Value, [], [], ct));

        Assert.All([read, save, teach], refused => Assert.Contains("not a club member yet", refused.Message, StringComparison.Ordinal));
        Assert.False(await HasBallotAsync(id));
        await app.Organiser.Put($"/api/game-nights/{app.Night.Value}/registrations/{id}", new { registered = false }).Ok();
    }

    private async Task<bool> HasBallotAsync(Guid person)
    {
        using var scope = app.Services.CreateScope();
        var ballots = await scope.ServiceProvider.GetRequiredService<ISelectionQueries>().GetBallotsAsync(app.Night, TestContext.Current.CancellationToken);
        return ballots.Any(b => b.PersonId.Value == person);
    }

    /// <summary>Signing up, withdrawing, the ballot, the table and the reserves are for the club's members: anyone else signed in is refused, and nothing changes.</summary>
    [Fact]
    [Covers("PUT", "/api/me/nights/{id:guid}/registration")]
    [Covers("DELETE", "/api/me/nights/{id:guid}/registration")]
    [Covers("GET", "/api/me/nights/{id:guid}/ballot")]
    [Covers("PUT", "/api/me/nights/{id:guid}/ballot")]
    [Covers("GET", "/api/me/nights/{id:guid}/table")]
    [Covers("PUT", "/api/nights/{nightId:guid}/wait")]
    public async Task What_a_member_does_on_a_night_is_refused_to_an_account_that_is_not_a_member()
    {
        var ct = TestContext.Current.CancellationToken;
        async Task<bool> ComingAsync(Guid person)
        {
            using var scope = app.Services.CreateScope();
            var coming = await scope.ServiceProvider.GetRequiredService<GameKnights.GameNights.Contracts.IGameNightQueries>().GetRegistrationsAsync(app.Night, ct);
            return coming.Any(r => r.PersonId.Value == person);
        }

        var (client, id) = await app.NewAccountAsync("night-actions@example.test", "Newcomer Actions");
        await client.Put($"{Night}/registration").Refused(HttpStatusCode.Forbidden, "members-only");
        await client.Put($"/api/nights/{app.Night.Value}/wait", new { }).Refused(HttpStatusCode.Forbidden, "members-only");
        Assert.False(await ComingAsync(id));

        // An organiser signs them up: they are coming, and still not a member.
        await app.Organiser.Put($"/api/game-nights/{app.Night.Value}/registrations/{id}", new { registered = true }).Ok();
        await client.Delete($"{Night}/registration").Refused(HttpStatusCode.Forbidden, "members-only");
        await client.Get($"{Night}/ballot").Refused(HttpStatusCode.Forbidden, "members-only");
        await client.Put($"{Night}/ballot", new BallotInput([], [], [], AnyGame: true)).Refused(HttpStatusCode.Forbidden, "members-only");
        await client.Get($"{Night}/table").Refused(HttpStatusCode.Forbidden, "members-only");
        Assert.True(await ComingAsync(id));
        Assert.False(await HasBallotAsync(id));
        await app.Organiser.Put($"/api/game-nights/{app.Night.Value}/registrations/{id}", new { registered = false }).Ok();
    }

    /// <summary>
    /// The club link lets anyone in, signed in or not: someone signed in who is not a member does on a night, with the
    /// current link, what they are refused without it. An old link is refused.
    /// </summary>
    [Fact]
    [Covers("POST", "/api/n/{link}/nights/{nightId:guid}/registrations")]
    [Covers("DELETE", "/api/n/{link}/nights/{nightId:guid}/registrations/{personId:guid}")]
    [Covers("GET", "/api/n/{link}/nights/{nightId:guid}/ballots/{personId:guid}")]
    [Covers("PUT", "/api/n/{link}/nights/{nightId:guid}/ballots/{personId:guid}")]
    [Covers("PUT", "/api/nights/{nightId:guid}/wait")]
    public async Task With_the_club_link_an_account_that_is_not_a_member_signs_up_picks_waits_and_withdraws()
    {
        var ct = TestContext.Current.CancellationToken;
        var (client, id) = await app.NewAccountAsync("with-the-link@example.test", "Newcomer Link");
        var current = Uri.EscapeDataString(app.ClubLink);
        var byLink = $"/api/n/{current}/nights/{app.Night.Value}";
        var wait = $"/api/nights/{app.Night.Value}/wait";
        var picks = new BallotInput([await app.GameAsync("CATAN")], [], []);
        async Task<(bool Coming, bool Waiting, PersonId[] Registered)> StandsAsync()
        {
            using var scope = app.Services.CreateScope();
            var nights = scope.ServiceProvider.GetRequiredService<IGameNightQueries>();
            var registered = (await nights.GetRegistrationsAsync(app.Night, ct)).Select(r => r.PersonId).ToArray();
            return (registered.Any(p => p.Value == id), (await nights.GetWaitingListAsync(app.Night, ct)).Any(w => w.PersonId.Value == id), registered);
        }

        await client.Put($"{Night}/registration").Refused(HttpStatusCode.Forbidden, "members-only");
        await client.Post($"/api/n/an-old-link/nights/{app.Night.Value}/registrations", new { personId = id }).Refused(HttpStatusCode.NotFound, "link-invalid");
        Assert.False((await StandsAsync()).Coming);

        await client.Post($"{byLink}/registrations", new { personId = id }).Ok();
        Assert.True((await StandsAsync()).Coming);
        await client.Get($"{Night}/ballot").Refused(HttpStatusCode.Forbidden, "members-only");
        await client.Get($"{byLink}/ballots/{id}").Ok();
        await client.Put($"{Night}/ballot", picks).Refused(HttpStatusCode.Forbidden, "members-only");
        Assert.False(await HasBallotAsync(id));
        Assert.Equal(picks.Ranks, (await client.Put($"{byLink}/ballots/{id}", picks).Ok<BallotView>()).Ranks);

        await client.Delete($"{Night}/registration").Refused(HttpStatusCode.Forbidden, "members-only");
        await client.Delete($"{byLink}/registrations/{id}").Ok();
        Assert.False((await StandsAsync()).Coming);

        // A full night: they wait with the link they came by.
        await app.Organiser.Put($"/api/game-nights/{app.Night.Value}/settings", new { capacity = (await StandsAsync()).Registered.Length }).Ok();
        await client.Put(wait, new { }).Refused(HttpStatusCode.Forbidden, "members-only");
        await client.Put($"{wait}?link=an-old-link", new { }).Refused(HttpStatusCode.NotFound, "link-invalid");
        Assert.False((await StandsAsync()).Waiting);
        await client.Put($"{wait}?link={current}", new { }).NoContent();
        Assert.True((await StandsAsync()).Waiting);
        await client.Delete($"{byLink}/registrations/{id}").Ok();
        Assert.False((await StandsAsync()).Waiting);
        await app.Organiser.Put($"/api/game-nights/{app.Night.Value}/settings", new { capacity = 0 }).Ok();
    }

    /// <summary>A host's points so far are for that host and the organisers: another host's id in the address of a withdrawal gets neither the withdrawal nor their points.</summary>
    [Fact]
    [Covers("DELETE", "/api/game-nights/{id:guid}/nominations/for/{personId:guid}/{nid:guid}")]
    public async Task Withdrawing_for_someone_needs_the_nomination_to_be_theirs()
    {
        var splendor = await app.GameAsync("Splendor");
        var forNight = $"/api/game-nights/{app.Night.Value}/nominations/for";
        var ellis = await app.Organiser.Post($"{forNight}/{app.Ellis.Value}", new { gameId = splendor, preferred = false }).Ok<HostCallView>();
        var dana = await app.Organiser.Post($"{forNight}/{app.Dana.Value}", new { gameId = splendor, preferred = false }).Ok<HostCallView>();
        var danas = Assert.Single(dana.Mine).NominationId;

        await app.Member.Delete($"{forNight}/{app.Ellis.Value}/{danas}?includePoints=true").Refused(HttpStatusCode.NotFound, "nomination-not-found");

        // Still there, for its own host to withdraw.
        Assert.Empty((await app.Member.Delete($"{forNight}/{app.Dana.Value}/{danas}?includePoints=true").Ok<HostCallView>()).Mine);
        await app.Organiser.Delete($"{forNight}/{app.Ellis.Value}/{Assert.Single(ellis.Mine).NominationId}").Ok();
    }

    [Fact]
    public async Task Hide_what_I_have_picked_leaves_out_only_the_callers_own_picks()
    {
        var splendor = await app.GameAsync("Splendor");
        var catan = await app.GameAsync("CATAN");
        await app.As(app.Ellis).Put($"{Night}/ballot", new BallotInput([splendor], [], [])).Ok();
        await app.Member.Put($"{Night}/ballot", new BallotInput([catan], [], [])).Ok();

        var ellis = await app.As(app.Ellis).Get($"{Night}?hidePicked=true").Ok<OpenLinkView>();
        Assert.DoesNotContain(ellis.OfferedGames!, g => g.Game.Id == splendor);
        Assert.Contains(ellis.OfferedGames!, g => g.Game.Id == catan);
        Assert.Equal(ellis.OfferedTotal - 1, ellis.OfferedGames!.Count);

        var off = await app.As(app.Ellis).Get($"{Night}?hidePicked=false").Ok<OpenLinkView>();
        Assert.Contains(off.OfferedGames!, g => g.Game.Id == splendor);
    }
}

/// <summary>FR-017 (#113): an empty place is kept on a night of any mode, not only a Democracy one.</summary>
public sealed class BallotOfAnotherModeTests : IAsyncLifetime
{
    private readonly ApiApp _app = new() { AlsoOffers = [new AnotherMode()] };

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    [Covers("PUT", "/api/me/nights/{id:guid}/ballot")]
    [Covers("GET", "/api/me/nights/{id:guid}/ballot")]
    public async Task A_game_chosen_3rd_alone_stays_3rd_on_a_night_that_is_not_Democracy()
    {
        Guid night;
        using (var scope = _app.Services.CreateScope())
        {
            var made = await scope.ServiceProvider.GetRequiredService<IScheduleNights>().CreateOneOffAsync(
                new OneOffNightRequest(DateOnly.FromDateTime(DateTime.UtcNow).AddDays(300), new TimeOnly(19, 0), null, "Another mode", null, null, SelectionMode: AnotherMode.Called), _app.Alex, Ct);
            Assert.True(made.IsSuccess, made.Refusal?.Message);
            night = made.Value!.Id.Value;
        }

        await _app.Services.GetRequiredService<OutboxDispatcher>().DispatchPendingAsync(Ct);
        var url = $"/api/game-nights/{night}";
        await _app.Organiser.Post($"{url}/nominations/for/{_app.Casey.Value}", new { notOnBgg = new { name = "Lone third", minPlayers = 2, maxPlayers = 4, playingTimeMinutes = 30 }, preferred = false }).Ok();
        await _app.Organiser.Put($"{url}/registrations/{_app.Dana.Value}", new { registered = true }).Ok();
        await _app.Organiser.Post($"{url}/phases/HostCall/close", new { }).Ok();

        var dana = ToolApi.For(_app.Member);
        var page = (await dana.GetMyNightAsync(night, ct: Ct)).Value!;
        Assert.Equal((AnotherMode.Called, true), (page.Mode, page.VotingOpen));
        await _app.Member.Get($"/api/nights/{night}/democracy").Refused(HttpStatusCode.NotFound, "night-not-found");
        var game = Assert.Single(page.OfferedGames!).Game.Id;
        Guid[] third = [Guid.Empty, Guid.Empty, game];

        var saved = await _app.Member.Put($"/api/me/nights/{night}/ballot", new BallotInput(third, [], [])).Ok<BallotView>();
        Assert.Equal(third, saved.Places);
        Assert.Equal([game], saved.Ranks);
        Assert.Equal(third, (await _app.Member.Get($"/api/me/nights/{night}/ballot").Ok<BallotView>()).Places);

        // The assistant: the 2nd, then the 3rd again, each kept where it was put.
        var second = await GameChoiceTools.SetMyPicks(dana, night, [Guid.Empty, game], null, null, ct: Ct);
        Assert.Equal((AnotherMode.Called, "Lone third"), (second.Mode, second.RankedByPlace![1]));
        await GameChoiceTools.SetMyPicks(dana, night, third, null, null, ct: Ct);
        Assert.Equal([null, null, "Lone third"], (await GameChoiceTools.GetMyPicks(dana, night, Ct)).RankedByPlace);
    }

    /// <summary>Democracy's phases and stages under another name, so only the mode differs.</summary>
    private sealed class AnotherMode : ISelectionMode
    {
        public const string Called = "AnotherMode";
        private static readonly GameKnights.Selection.Modes.Democracy.Democracy Same = new();

        public string Name => Called;
        public OptionDescription Description => Same.Description;
        public Type SettingsType => Same.SettingsType;
        public SelectionStages Stages(SelectionClubSettings club) => Same.Stages(club);
        public IReadOnlyList<ModePhase> Phases(SelectionClubSettings club) => Same.Phases(club);
        /// <summary>Each pick is an exact place, not one of an ordered list.</summary>
        public bool PicksFillInOrder => false;
    }
}
