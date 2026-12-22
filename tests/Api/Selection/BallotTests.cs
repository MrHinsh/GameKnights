using System.Net;
using System.Text.Json;
using GameKnights.Api.Client.Screens;
using GameKnights.Selection.Contracts;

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

        // My picks on a night that is not Democracy: each place is that exact place; Guid.Empty is an empty place.
        var saved = await asGus.Put($"{Link}/ballots/{gus}", new BallotInput([Guid.Empty, Guid.Empty, azul], [], [])).Ok<BallotView>();
        Assert.Equal([azul], saved.Ranks);
        Assert.Equal([Guid.Empty, Guid.Empty, azul], saved.Places);
        var read = await app.Anonymous.Get($"{Link}/ballots/{gus}").Ok<BallotView>();
        Assert.Equal([Guid.Empty, Guid.Empty, azul], read.Places);

        await asGus.Put($"{Link}/ballots/{gus}", new BallotInput([Guid.Empty, Guid.Empty, Guid.Empty, azul], [], [])).Refused(HttpStatusCode.BadRequest, "too-many-ranks");
    }

    /// <summary>
    /// The assistant's set_my_picks on a Democracy night (#113): an empty place is kept, so a game picked 3rd only stays the
    /// 3rd, as on Sheet view, and get_my_picks and the sheet say the same.
    /// </summary>
    [Fact]
    public async Task Set_my_picks_keeps_empty_places_on_a_Democracy_night()
    {
        var ct = TestContext.Current.CancellationToken;
        var azul = await app.GameAsync("Azul");
        var api = ToolApi.For(app.Member);
        Assert.Equal("Democracy", (await api.GetMyNightAsync(app.Night.Value, ct)).Value!.Mode);

        var saved = await GameKnights.Selection.Mcp.GameChoiceTools.SetMyPicks(api, app.Night.Value, [Guid.Empty, Guid.Empty, azul], null, null, ct);

        Assert.Equal([Guid.Empty, Guid.Empty, azul], saved.Ballot.Places);
        Assert.Equal([azul], saved.Ballot.Ranks);
        Assert.Equal([Guid.Empty, Guid.Empty, azul], (await GameKnights.Selection.Mcp.GameChoiceTools.GetMyPicks(api, app.Night.Value, ct)).Ballot.Places);
        var mine = (await api.GetDemocracyNightAsync(app.Night.Value, ct: ct)).Value!.Participants.Single(p => p.Id == app.Dana.Value);
        Assert.Equal([null, null, azul], mine.Ranks.Select(g => g?.Id));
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
        var casey = await app.Host.Get($"/api/game-nights/{app.Night.Value}/host-call").Ok<HostCallView>();
        Assert.Equal(2, casey.Mine.Count);
        Assert.Contains(casey.Mine, m => m.Game.Name.StartsWith("CATAN", StringComparison.OrdinalIgnoreCase) && m.Points > 0);
        Assert.All(casey.Mine, m => Assert.DoesNotContain(m.Game.Name, new[] { "Pandemic", "Wingspan", "Azul", "Codenames" }));

        var dana = await app.Member.Get($"/api/game-nights/{app.Night.Value}/host-call").Ok<HostCallView>();
        Assert.Empty(dana.Mine);
        Assert.False(dana.CanNominate);

        var current = await app.Host.Get("/api/host-call").Ok<HostCallView>();
        Assert.Equal(app.Night.Value, current.GameNightId);
        await app.Anonymous.Get("/api/host-call").Forbidden();
        await app.Anonymous.Get($"/api/game-nights/{app.Night.Value}/host-call").Forbidden();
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
        var read = await ellis.Get(me).Ok<BallotView>();
        Assert.Empty(read.Ok);
        Assert.Empty(read.No);
        Assert.Equal([azul], read.RememberedOk);
        Assert.Equal([codenames], read.RememberedNo);

        // Never shown to others.
        var other = await app.Anonymous.Get($"{Link}/ballots/{app.Ellis.Value}").Ok<BallotView>();
        Assert.Null(other.RememberedOk);
        Assert.Null(other.RememberedNo);

        // Changing a mark updates the remembered one; a game marked tonight is not offered from last time.
        await ellis.Put(me, new BallotInput([], [codenames], [])).Ok();
        read = await ellis.Get(me).Ok<BallotView>();
        Assert.Equal([codenames], read.Ok);
        Assert.Equal([azul], read.RememberedOk);
        Assert.Empty(read.RememberedNo!);
        await ellis.Put(me, new BallotInput([], [], [])).Ok();
        read = await ellis.Get(me).Ok<BallotView>();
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
        Assert.NotEmpty(all.OfferedGames);
        var total = all.OfferedGames.Count;

        var four = await app.As(app.Ellis).Get($"{Night}?players=4").Ok<OpenLinkView>();
        Assert.Equal(total, four.OfferedTotal);
        Assert.Equal(all.OfferedGames.Count(g => (g.MaxPlayers ?? g.Game.MaxPlayers) >= 4), four.OfferedGames.Count);
        Assert.All(four.OfferedGames, g => Assert.True((g.MaxPlayers ?? g.Game.MaxPlayers) >= 4));

        foreach (var (band, minutes) in new[] { ("short", 30), ("medium", 60), ("long", 120) })
        {
            var timed = await app.As(app.Ellis).Get($"{Night}?playTime={band}").Ok<OpenLinkView>();
            Assert.Equal(all.OfferedGames.Count(g => g.Game.PlayingTimeMinutes <= minutes), timed.OfferedGames.Count);
        }

        var taught = await app.As(app.Ellis).Get($"{Night}?teaching=true").Ok<OpenLinkView>();
        var known = await app.As(app.Ellis).Get($"{Night}?teaching=false").Ok<OpenLinkView>();
        Assert.All(taught.OfferedGames, g => Assert.Equal("Willing to teach", g.Teaching));
        Assert.All(known.OfferedGames, g => Assert.NotEqual("Willing to teach", g.Teaching));
        Assert.Equal(total, taught.OfferedGames.Count + known.OfferedGames.Count);

        await app.As(app.Ellis).Get($"{Night}?playTime=forever").Refused(HttpStatusCode.BadRequest, "invalid-filter");
        await app.As(app.Ellis).Get($"{Night}?players=0").Refused(HttpStatusCode.BadRequest, "invalid-filter");
        await app.Anonymous.Get($"{Night}?players=4").Forbidden();
    }

    [Fact]
    public async Task Hide_what_I_have_picked_leaves_out_only_the_callers_own_picks()
    {
        var splendor = await app.GameAsync("Splendor");
        var catan = await app.GameAsync("CATAN");
        await app.As(app.Ellis).Put($"{Night}/ballot", new BallotInput([splendor], [], [])).Ok();
        await app.Member.Put($"{Night}/ballot", new BallotInput([catan], [], [])).Ok();

        var ellis = await app.As(app.Ellis).Get($"{Night}?hidePicked=true").Ok<OpenLinkView>();
        Assert.DoesNotContain(ellis.OfferedGames, g => g.Game.Id == splendor);
        Assert.Contains(ellis.OfferedGames, g => g.Game.Id == catan);
        Assert.Equal(ellis.OfferedTotal - 1, ellis.OfferedGames.Count);

        var off = await app.As(app.Ellis).Get($"{Night}?hidePicked=false").Ok<OpenLinkView>();
        Assert.Contains(off.OfferedGames, g => g.Game.Id == splendor);
    }
}
