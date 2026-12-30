using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.Tests.Api.Selection;

/// <summary>
/// Sheet view (#113, User Story 1): one call returns every card to everyone, the
/// caller's own marked isCaller, the published tables or none, and the code a change would be refused with.
/// No operation on Sheet view takes a person id other than the caller's; organisers keep their "for member" tools.
/// </summary>
public sealed class DemocracyNightApiTests(ApiApp app) : IClassFixture<ApiApp>
{
    private string Sheet => $"/api/nights/{app.Night.Value}/democracy";

    private static List<JsonElement> Cards(JsonElement sheet) => [.. sheet.GetProperty("participants").EnumerateArray()];

    private static JsonElement Card(JsonElement sheet, Guid person) => Cards(sheet).Single(c => c.GetProperty("id").GetGuid() == person);

    [Fact]
    [Covers("GET", "/api/nights/{nightId:guid}/democracy")]
    public async Task A_member_sees_every_card_with_only_their_own_marked_as_theirs()
    {
        var sheet = await app.Member.Get($"{Sheet}?includeRefusals=true").Ok();

        Assert.Equal(app.Night.Value, sheet.GetProperty("night").GetProperty("gameNightId").GetGuid());
        Assert.True(Cards(sheet).Count > 1, "Everyone's cards are on Sheet view");
        Assert.True(Card(sheet, app.Dana.Value).GetProperty("isCaller").GetBoolean());
        Assert.All(Cards(sheet).Where(c => c.GetProperty("id").GetGuid() != app.Dana.Value), c => Assert.False(c.GetProperty("isCaller").GetBoolean()));

        // Picks are shown in order, 1st to 3rd; Dana voted in the sample club.
        Assert.Equal(3, Card(sheet, app.Dana.Value).GetProperty("ranks").GetArrayLength());

        // Hosts take the first rows of the Voting column, in host order (board: Host NN and Participant NN are the same person).
        var hosts = sheet.GetProperty("hosts").EnumerateArray().Select(h => h.GetProperty("personId").GetGuid()).ToList();
        Assert.NotEmpty(hosts);
        Assert.Equal(hosts, Cards(sheet).Take(hosts.Count).Select(c => c.GetProperty("id").GetGuid()).Where(hosts.Contains).ToList());

        // Tables are not published yet: the Tables column is empty.
        Assert.Equal(JsonValueKind.Null, sheet.GetProperty("tables").ValueKind);
        Assert.False(sheet.GetProperty("tablesPublished").GetBoolean());

        // The Useful links text is the screen's own (SheetViewJourneyTests), so it is not here.
        Assert.False(sheet.TryGetProperty("links", out _));

        // Voting is open on the first night; the host call is closed.
        Assert.True(sheet.GetProperty("votingOpen").GetBoolean());
        Assert.False(sheet.GetProperty("hostCallOpen").GetBoolean());

        // The most games a host may bring, as the host call says it.
        Assert.Equal((await app.Host.Get($"/api/game-nights/{app.Night.Value}/host-call").Ok()).GetProperty("maxNominations").GetInt32(), sheet.GetProperty("maxNominationsPerHost").GetInt32());

        // The code a change would be refused with now: Dana may rank, and nobody may nominate.
        Assert.Equal(JsonValueKind.Null, sheet.GetProperty("refusals").GetProperty("ballot").ValueKind);
        Assert.Equal("host-call-closed", sheet.GetProperty("refusals").GetProperty("nomination").GetString());
    }

    /// <summary>#45: when each ballot was saved, the same on both views of a night; a host's untouched picks were never saved, so they have no time.</summary>
    [Fact]
    [Covers("GET", "/api/nights/{nightId:guid}/democracy")]
    [Covers("GET", "/api/n/{link}/nights/{nightId:guid}/")]
    public async Task Each_persons_ballot_says_when_it_was_saved_and_a_default_one_does_not()
    {
        var sheet = await app.Member.Get(Sheet).Ok();
        var night = await app.Member.Get($"/api/n/{Uri.EscapeDataString(app.ClubLink)}/nights/{app.Night.Value}").Ok();
        var people = night.GetProperty("participants").EnumerateArray().ToList();

        Assert.NotEmpty(people);
        Assert.All(people, p => Assert.Equal(p.GetProperty("ballotUpdatedAt").ToString(), Card(sheet, p.GetProperty("id").GetGuid()).GetProperty("ballotUpdatedAt").ToString()));
        Assert.Equal(JsonValueKind.String, Card(sheet, app.Dana.Value).GetProperty("ballotUpdatedAt").ValueKind);
        var untouched = people.Where(p => p.GetProperty("picksAreDefault").GetBoolean()).ToList();
        Assert.NotEmpty(untouched);
        Assert.All(untouched, p => Assert.Equal(JsonValueKind.Null, p.GetProperty("ballotUpdatedAt").ValueKind));
    }

    [Fact]
    [Covers("GET", "/api/nights/{nightId:guid}/democracy")]
    public async Task A_name_only_member_is_known_by_the_club_link_cookie_with_no_person_id_sent()
    {
        var browser = app.NewClient();
        var before = await browser.Get($"{Sheet}?link={Uri.EscapeDataString(app.ClubLink)}").Ok();
        var frankie = app.NameOnly.Values.First(p => Cards(before).All(c => c.GetProperty("id").GetGuid() != p.Value));
        using (await browser.Get($"/attend/remember?link={Uri.EscapeDataString(app.ClubLink)}&person={frankie.Value}")) { }

        // Not coming yet, so no card is theirs; the call still knows them (no 401).
        var sheet = await browser.Get(Sheet).Ok();
        Assert.All(Cards(sheet), c => Assert.False(c.GetProperty("isCaller").GetBoolean()));
        Assert.Equal(frankie.Value, sheet.GetProperty("callerId").GetGuid());

        await browser.Post($"/api/n/{app.ClubLink}/nights/{app.Night.Value}/registrations", new { personId = frankie.Value }).Ok();
        sheet = await browser.Get(Sheet).Ok();
        Assert.True(Card(sheet, frankie.Value).GetProperty("isCaller").GetBoolean());
    }

    [Fact]
    [Covers("GET", "/api/nights/{nightId:guid}/democracy")]
    public async Task A_visitor_with_the_club_link_sees_Sheet_view_with_no_card_theirs_and_without_it_is_refused()
    {
        var visitor = app.NewClient();
        await visitor.Get(Sheet).Refused(HttpStatusCode.Unauthorized, "sign-in-or-name-required");
        await visitor.Get($"{Sheet}?link=bad-link").Refused(HttpStatusCode.NotFound, "link-invalid");

        var sheet = await visitor.Get($"{Sheet}?link={Uri.EscapeDataString(app.ClubLink)}").Ok();
        Assert.All(Cards(sheet), c => Assert.False(c.GetProperty("isCaller").GetBoolean()));
        Assert.Equal(JsonValueKind.Null, sheet.GetProperty("callerId").ValueKind);
    }

    /// <summary>The approved names (FR-023): the whole night's fields, a host's and an upcoming night's, with no earlier name beside them.</summary>
    [Fact]
    [Covers("GET", "/api/nights/{nightId:guid}/democracy")]
    [Covers("GET", "/api/me/nights")]
    public async Task The_whole_night_is_read_by_its_approved_names_alone()
    {
        static string[] Names(JsonElement e) => [.. e.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal)];

        var sheet = await app.Member.Get($"{Sheet}?includeRefusals=true&includeNightPresentation=true").Ok();
        Assert.Equal(
            ["callerId", "hostCallOpen", "hosts", "maxNominationsPerHost", "maxRanks", "mustWaitForPlace", "night", "nightOpened", "nightPresentation",
                "offerNightPresentationChoice", "participants", "refusals", "tables", "tablesPublished", "votingOpen", "waitingList"],
            Names(sheet));
        // The refusals and how it is presented are left out unless asked for.
        Assert.Equal(Names(sheet).Except(["nightPresentation", "refusals"]), Names(await app.Member.Get(Sheet).Ok()));
        Assert.Equal(["isCaller", "name", "nominations", "personId"], Names(sheet.GetProperty("hosts")[0]));
        // The club link's list gives who is waiting, and so always whether a place must be waited for.
        var upcoming = (await app.Anonymous.Get($"/api/n/{app.ClubLink}/nights").Ok()).GetProperty("nights")[0];
        Assert.Contains("mustWaitForPlace", Names(upcoming));
        Assert.DoesNotContain("keptForWaiting", Names(upcoming));
        Assert.DoesNotContain("keptForWaiting", Names((await app.Member.Get("/api/me/nights").Ok()).GetProperty("nights")[0]));
    }

    /// <summary>
    /// What Sheet view reads and changes for someone signed in, or known by the club-link cookie: the server says who they are.
    /// None can be sent a person id: not in the address, not in the query and not in what is sent.
    /// </summary>
    public static TheoryData<string, string> OwnOperations => new()
    {
        { "GET", "/api/nights/{nightId:guid}/democracy" },
        { "PUT", "/api/nights/{nightId:guid}/wait" },
        { "PUT", "/api/me/night-presentation" },
        { "POST", "/api/app-feedback" },
        { "PUT", "/api/me/nights/{id:guid}/registration" },
        { "DELETE", "/api/me/nights/{id:guid}/registration" },
        { "GET", "/api/me/nights/{id:guid}/ballot" },
        { "PUT", "/api/me/nights/{id:guid}/ballot" },
        { "GET", "/api/game-nights/{id:guid}/host-call" },
        { "POST", "/api/game-nights/{id:guid}/nominations" },
        { "DELETE", "/api/game-nights/{id:guid}/nominations/{nid:guid}" },
        { "POST", "/api/game-nights/{id:guid}/nominations/{nid:guid}/preferred" },
        { "PUT", "/api/game-nights/{id:guid}/nominations/{nid:guid}/players" },
        { "POST", "/api/game-nights/{id:guid}/nominations/{nid:guid}/expansions" },
        { "DELETE", "/api/game-nights/{id:guid}/nominations/{nid:guid}/expansions" },
        { "PUT", "/api/game-nights/{id:guid}/nominations/{nid:guid}/teaching" },
        { "PUT", "/api/game-nights/{id:guid}/nominations/{nid:guid}/table-teach" },
        { "PUT", "/api/game-nights/{id:guid}/nominations/{nid:guid}/tutorial" },
    };

    [Theory]
    [MemberData(nameof(OwnOperations))]
    public void No_operation_on_Sheet_view_takes_a_person_id(string method, string route)
    {
        static string Plain(string? r) => "/" + (r ?? "").Trim('/');
        var endpoint = Assert.Single(app.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>(),
            e => Plain(e.RoutePattern.RawText) == route && e.Metadata.GetMetadata<IHttpMethodMetadata>()!.HttpMethods.Contains(method));

        // The handler's own parameters: the address and the query by name, and every field of what is sent.
        var handler = endpoint.Metadata.OfType<System.Reflection.MethodInfo>().Single();
        // includeRemembered is yes or no: it asks for the caller's own marks from other nights, and names nobody.
        var asked = handler.GetParameters().Where(p => p.Name != "includeRemembered" || p.ParameterType != typeof(bool?)).SelectMany(p => Fields(p.ParameterType, p.Name!)).ToList();
        Assert.NotEmpty(asked);
        Assert.DoesNotContain(asked, f => f.Contains("person", StringComparison.OrdinalIgnoreCase) || f.Contains("member", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>A parameter's name, and for a request body each of its fields, however deep; services say nothing.</summary>
    private static IEnumerable<string> Fields(Type type, string name)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        var sent = type.IsClass && type.Namespace?.StartsWith("GameKnights", StringComparison.Ordinal) == true
            && type.GetMethod("<Clone>$") is not null;
        return sent
            ? type.GetProperties().Where(p => p.Name != "EqualityContract").SelectMany(p => Fields(p.PropertyType, $"{name}.{p.Name}"))
            : type.IsClass && type != typeof(string) && type.Namespace?.StartsWith("GameKnights", StringComparison.Ordinal) == true ? [] : [name];
    }

    /// <summary>
    /// Through the club link the address names the person, as nobody is signed in. Someone else's account is refused on every one
    /// Sheet view uses, to a visitor and to another member; the ballot of any other name is too (BallotTests).
    /// </summary>
    [Fact]
    [Covers("POST", "/api/n/{link}/nights/{nightId:guid}/registrations")]
    [Covers("DELETE", "/api/n/{link}/nights/{nightId:guid}/registrations/{personId:guid}")]
    [Covers("PUT", "/api/n/{link}/nights/{nightId:guid}/ballots/{personId:guid}")]
    [Covers("GET", "/api/n/{link}/nights/{nightId:guid}/host-call/{personId:guid}")]
    [Covers("POST", "/api/n/{link}/nights/{nightId:guid}/host-call/{personId:guid}/nominations")]
    public async Task Nobody_changes_an_account_holders_entries_through_the_club_link()
    {
        var night = $"/api/n/{Uri.EscapeDataString(app.ClubLink)}/nights/{app.NextNight.Value}";
        var (dana, game, any) = (app.Dana.Value, await app.GameAsync("Azul"), Guid.NewGuid());
        var hosting = $"{night}/host-call/{dana}";
        foreach (var who in new[] { app.Anonymous, await app.AttendeeAsAsync(app.NameOnly["Harper"]), app.As(app.Ellis) })
        {
            await who.Put($"{night}/ballots/{dana}", new { ranks = new[] { game }, ok = Array.Empty<Guid>(), no = Array.Empty<Guid>() }).Refused(HttpStatusCode.Forbidden, "not-yours");
            await who.Post($"{night}/registrations", new { personId = dana }).Refused(HttpStatusCode.Forbidden, "account-holder");
            await who.Delete($"{night}/registrations/{dana}").Refused(HttpStatusCode.Forbidden, "account-holder");
            await who.Get(hosting).Refused(HttpStatusCode.Forbidden, "account-holder");
            await who.Post($"{hosting}/nominations", new { gameId = game, preferred = false }).Refused(HttpStatusCode.Forbidden, "account-holder");
            await who.Delete($"{hosting}/nominations/{any}").Refused(HttpStatusCode.Forbidden, "account-holder");
            await who.Post($"{hosting}/nominations/{any}/preferred").Refused(HttpStatusCode.Forbidden, "account-holder");
            await who.Put($"{hosting}/nominations/{any}/players", new { minPlayers = 2, maxPlayers = 4 }).Refused(HttpStatusCode.Forbidden, "account-holder");
            await who.Post($"{hosting}/nominations/{any}/expansions", new { name = "More" }).Refused(HttpStatusCode.Forbidden, "account-holder");
            await who.Delete($"{hosting}/nominations/{any}/expansions?name=More").Refused(HttpStatusCode.Forbidden, "account-holder");
            await who.Put($"{hosting}/games/{game}", new { name = "Mine", minPlayers = 2, maxPlayers = 4, playingTimeMinutes = 30 }).Refused(HttpStatusCode.Forbidden, "account-holder");
        }
    }

    [Fact]
    [Covers("GET", "/api/nights/{nightId:guid}/democracy")]
    public async Task An_organiser_gets_no_edit_on_anyone_elses_card_and_keeps_the_for_member_tools()
    {
        var sheet = await app.Organiser.Get(Sheet).Ok();
        Assert.All(Cards(sheet).Where(c => c.GetProperty("id").GetGuid() != app.Alex.Value), c => Assert.False(c.GetProperty("isCaller").GetBoolean()));
        Assert.All(sheet.GetProperty("hosts").EnumerateArray().Where(h => h.GetProperty("personId").GetGuid() != app.Alex.Value),
            h => Assert.False(h.GetProperty("isCaller").GetBoolean()));

        // sign_up_for_member still works for an organiser.
        var gus = app.NameOnly["Gus"];
        await app.Organiser.Put($"/api/game-nights/{app.Night.Value}/registrations/{gus.Value}", new { registered = true }).Ok();
        sheet = await app.Organiser.Get(Sheet).Ok();
        Assert.False(Card(sheet, gus.Value).GetProperty("isCaller").GetBoolean());

        // nominate_for_member still works on a night whose host call is open.
        await app.Organiser.Post($"/api/game-nights/{app.NextNight.Value}/nominations/for/{gus.Value}", new { bggId = 13, preferred = false }).Ok();
    }

    /// <summary>docs/specs/architecture.md: "Tools that act for someone else take `confirm` and refuse without it."</summary>
    [Fact]
    public async Task The_for_member_tools_change_nothing_until_the_person_has_confirmed()
    {
        var ct = TestContext.Current.CancellationToken;
        var api = ToolApi.For(app.Organiser);
        var jo = app.NameOnly["Jo"].Value;

        await Assert.ThrowsAsync<ModelContextProtocol.McpException>(() => GameKnights.GameNights.Mcp.SignUpForMemberTools.SignUpForMember(api, app.NextNight.Value, jo, confirm: false, ct: ct));
        await Assert.ThrowsAsync<ModelContextProtocol.McpException>(() => GameKnights.Selection.Mcp.NominateForMemberTools.NominateForMember(api, app.NextNight.Value, jo, confirm: false, bggId: 13, ct: ct));

        var night = (await api.GetDemocracyNightAsync(app.NextNight.Value, ct: ct)).Value!;
        Assert.DoesNotContain(night.Participants, p => p.Id == jo);
        Assert.DoesNotContain(night.Hosts, h => h.PersonId == jo);
    }

    /// <summary>A past night's names are never shown: Sheet view refuses the same nights as the Night page.</summary>
    [Fact]
    [Covers("GET", "/api/nights/{nightId:guid}/democracy")]
    public async Task A_past_night_is_refused_to_everyone_as_the_Night_page_refuses_it()
    {
        var ct = TestContext.Current.CancellationToken;
        Guid past;
        using (var scope = app.Services.CreateScope())
        {
            var recorded = await scope.ServiceProvider.GetRequiredService<GameKnights.GameNights.Contracts.IRecordPastNights>().RecordAsync(
                new GameKnights.GameNights.Contracts.PastNight(DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-40), new TimeOnly(19, 0), new TimeOnly(23, 0), "Hall", 1, [app.Dana, app.Casey]), app.Alex, ct);
            Assert.True(recorded.IsSuccess, recorded.Refusal?.Message);
            past = recorded.Value!.Id.Value;
        }

        var link = Uri.EscapeDataString(app.ClubLink);
        var remembered = await app.AttendeeAsAsync(app.NameOnly["Harper"]);
        foreach (var who in new[] { app.Anonymous, remembered, app.Member, app.Organiser })
        {
            await who.Get($"/api/n/{link}/nights/{past}").Refused(HttpStatusCode.NotFound, "night-not-found");
            await who.Get($"/api/nights/{past}/democracy?link={link}").Refused(HttpStatusCode.NotFound, "night-not-found");
        }

        await app.Member.Get($"/api/nights/{past}/democracy").Refused(HttpStatusCode.NotFound, "night-not-found");
    }

    /// <summary>
    /// A night whose stored mode is no longer offered runs the first mode the app registers, Democracy, so it has a sheet; the
    /// stored name stays (#115). A night of another offered mode has none (BallotOfAnotherModeTests).
    /// </summary>
    [Fact]
    [Covers("GET", "/api/nights/{nightId:guid}/democracy")]
    public async Task A_night_whose_mode_is_no_longer_offered_has_the_first_modes_Sheet_view()
    {
        var ct = TestContext.Current.CancellationToken;
        var night = await NotOpenYetNight.CreateAsync(app.Services, app.Alex, () => app.Services.GetRequiredService<GameKnights.Workers.Dispatch.OutboxDispatcher>().DispatchPendingAsync(ct), ct, daysAhead: 174);
        await app.Member.Get($"/api/nights/{night.Value}/democracy").Ok();
        using (var scope = app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<GameKnights.Selection.Data.SelectionDbContext>();
            var settings = await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.SingleAsync(
                db.Set<GameKnights.Selection.Domain.Settings.NightSettings>().Where(s => s.GameNightId == night), ct);
            db.Entry(settings).Property(s => s.Mode).CurrentValue = "RankedChoiceOnly";
            await db.SaveChangesAsync(ct);
        }

        await app.Member.Get($"/api/nights/{night.Value}/democracy").Ok();
        var page = await app.Member.Get($"/api/n/{Uri.EscapeDataString(app.ClubLink)}/nights/{night.Value}").Ok();
        Assert.Equal("Democracy", page.GetProperty("mode").GetString());
        using var after = app.Services.CreateScope();
        var kept = await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.SingleAsync(
            after.ServiceProvider.GetRequiredService<GameKnights.Selection.Data.SelectionDbContext>()
                .Set<GameKnights.Selection.Domain.Settings.NightSettings>().Where(s => s.GameNightId == night), ct);
        Assert.Equal("RankedChoiceOnly", kept.Mode);
    }

    /// <summary>
    /// Each choice in the cell it was made in, on everyone's Sheet view and for the assistant: a 3rd choice alone is the 3rd, and
    /// clearing the 1st leaves the 2nd and 3rd. The ballot's ranks, which count and seat, still leave the empty places out.
    /// </summary>
    [Fact]
    [Covers("GET", "/api/nights/{nightId:guid}/democracy")]
    public async Task Sheet_view_gives_each_choice_in_its_own_place()
    {
        var ct = TestContext.Current.CancellationToken;
        var (azul, catan, splendor) = (await app.GameAsync("Azul"), await app.GameAsync("CATAN"), await app.GameAsync("Splendor"));
        var mine = $"/api/me/nights/{app.Night.Value}/ballot";
        var ellis = app.As(app.Ellis);

        async Task ShownAsync(params Guid?[] expected)
        {
            foreach (var who in new[] { ellis, app.Organiser })
            {
                var picks = Card(await who.Get(Sheet).Ok(), app.Ellis.Value).GetProperty("ranks").EnumerateArray()
                    .Select(p => p.ValueKind == JsonValueKind.Null ? (Guid?)null : p.GetProperty("id").GetGuid()).ToArray();
                Assert.Equal(expected, picks);
            }

            var tool = await GameKnights.Selection.Mcp.DemocracyNightTools.GetDemocracyNight(ToolApi.For(app.Organiser), app.Night.Value, ct);
            Assert.Equal(expected, tool.Participants.Single(p => p.Id == app.Ellis.Value).Ranks.Select(p => p?.Id).ToArray());
        }

        await ellis.Put(mine, new { ranks = new[] { Guid.Empty, Guid.Empty, azul }, ok = Array.Empty<Guid>(), no = Array.Empty<Guid>() }).Ok();
        await ShownAsync(null, null, azul);
        Assert.Equal([azul], (await ellis.Get(mine).Ok()).GetProperty("ranks").EnumerateArray().Select(g => g.GetGuid()).ToArray());

        await ellis.Put(mine, new { ranks = new[] { Guid.Empty, catan, splendor }, ok = new[] { azul }, no = Array.Empty<Guid>() }).Ok();
        await ShownAsync(null, catan, splendor);
        // The games marked OK are on the card too, for everyone.
        Assert.Equal([azul], Card(await app.Organiser.Get(Sheet).Ok(), app.Ellis.Value).GetProperty("okGames").EnumerateArray().Select(g => g.GetProperty("id").GetGuid()).ToArray());
        Assert.Equal([catan, splendor], (await ellis.Get(mine).Ok()).GetProperty("ranks").EnumerateArray().Select(g => g.GetGuid()).ToArray());

        // A host who has picked nothing shows their own games, from the 1st down (FR-016a).
        var casey = Card(await app.Host.Get(Sheet).Ok(), app.Casey.Value).GetProperty("ranks").EnumerateArray().ToList();
        Assert.NotEqual(JsonValueKind.Null, casey[0].ValueKind);
    }

    /// <summary>A night not open yet (its Host call has not started, FR-055d) says so, as the Night page does: nobody signs up.</summary>
    [Fact]
    [Covers("GET", "/api/nights/{nightId:guid}/democracy")]
    public async Task A_night_whose_host_call_has_not_started_is_not_open_yet()
    {
        var ct = TestContext.Current.CancellationToken;
        Assert.True((await app.Member.Get(Sheet).Ok()).GetProperty("nightOpened").GetBoolean());

        var night = await NotOpenYetNight.CreateAsync(app.Services, app.Alex, () => app.Services.GetRequiredService<GameKnights.Workers.Dispatch.OutboxDispatcher>().DispatchPendingAsync(ct), ct);

        var sheet = await app.Member.Get($"/api/nights/{night.Value}/democracy").Ok();
        Assert.False(sheet.GetProperty("nightOpened").GetBoolean());
    }
}

/// <summary>Sheet view once the tables are published (#113, FR-026): the same tables as the Night page, on every way in. On its own club, as it publishes.</summary>
public sealed class PublishedSheetApiTests(ApiApp app) : IClassFixture<ApiApp>
{
    [Fact]
    [Covers("GET", "/api/nights/{nightId:guid}/democracy")]
    [Covers("GET", "/api/n/{link}/nights/{nightId:guid}/")]
    public async Task Sheet_views_tables_are_the_Night_pages_once_published_and_none_before()
    {
        var ct = TestContext.Current.CancellationToken;
        var link = Uri.EscapeDataString(app.ClubLink);
        var (sheet, page) = ($"/api/nights/{app.Night.Value}/democracy?link={link}", $"/api/n/{link}/nights/{app.Night.Value}?includeTables=true");
        await app.Organiser.Post($"/api/game-nights/{app.Night.Value}/seating/build", new { strategy = "Borda" }).Ok();

        // A draft is no table yet, to an organiser either.
        foreach (var who in new[] { app.Anonymous, app.Member, app.Organiser })
        {
            var before = await who.Get(sheet).Ok();
            Assert.Equal(JsonValueKind.Null, before.GetProperty("tables").ValueKind);
            Assert.False(before.GetProperty("tablesPublished").GetBoolean());
            Assert.False((await who.Get(page).Ok()).TryGetProperty("tables", out _));
        }

        await app.Organiser.Post($"/api/game-nights/{app.Night.Value}/seating/publish").Ok();

        foreach (var who in new[] { app.Anonymous, app.Member, app.Organiser })
        {
            var after = await who.Get(sheet).Ok();
            var tables = after.GetProperty("tables");
            Assert.True(after.GetProperty("tablesPublished").GetBoolean());
            Assert.True(tables.GetArrayLength() > 1);
            Assert.All(tables.EnumerateArray(), t => Assert.True(t.GetProperty("names").GetArrayLength() > 0));
            Assert.Contains(tables.EnumerateArray(), t => t.GetProperty("names").GetArrayLength() > 2);
            Assert.Equal((await who.Get(page).Ok()).GetProperty("tables").GetRawText(), tables.GetRawText());

            // Picks and offers are over: nobody but an organiser may change either.
            Assert.False(after.GetProperty("votingOpen").GetBoolean());
            Assert.False(after.GetProperty("hostCallOpen").GetBoolean());
        }

        var tool = await GameKnights.Selection.Mcp.DemocracyNightTools.GetDemocracyNight(ToolApi.For(app.Member), app.Night.Value, ct);
        var night = await GameKnights.GameNights.Mcp.NightTools.GetNight(ToolApi.For(app.Member), app.Night.Value, ct: ct);
        Assert.Equal(JsonSerializer.Serialize(night.Tables), JsonSerializer.Serialize(tool.Tables));
        Assert.NotEmpty(tool.Tables!);
    }
}

/// <summary>
/// What Sheet view says a change would be refused with is what the change is then refused with (#113; contracts/api.md, "The
/// rest"): asked of Sheet view first, then done through the operations Sheet view uses, in every state of a night. On its own
/// club, as it publishes tables.
/// </summary>
public sealed class SheetRefusalsApiTests(ApiApp app) : IClassFixture<ApiApp>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static int _days = 700;

    private async Task PhaseAsync(Guid night, string kind, string action) =>
        await app.Organiser.Post($"/api/game-nights/{night}/phases/{kind}/{action}", new { until = (DateTimeOffset?)null }).Ok();

    /// <summary>A night in this state, with the member and the organiser coming to it or not.</summary>
    private async Task<Guid> NightAsync(string state, bool coming)
    {
        if (state == "tables published")
        {
            await app.Organiser.Post($"/api/game-nights/{app.Night.Value}/seating/build", new { strategy = "Borda" }).Ok();
            await app.Organiser.Post($"/api/game-nights/{app.Night.Value}/seating/publish").Ok();
            return app.Night.Value;
        }

        Guid night;
        using (var scope = app.Services.CreateScope())
        {
            var schedule = scope.ServiceProvider.GetRequiredService<GameKnights.GameNights.Contracts.IScheduleNights>();
            var opened = await schedule.CreateOneOffAsync(new GameKnights.GameNights.Contracts.OneOffNightRequest(
                DateOnly.FromDateTime(DateTime.UtcNow).AddDays(Interlocked.Increment(ref _days)), new TimeOnly(19, 0), null, "Refusals", null, null), app.Alex, Ct);
            Assert.True(opened.IsSuccess, opened.Refusal?.Message);
            night = opened.Value!.Id.Value;
        }

        await app.Services.GetRequiredService<GameKnights.Workers.Dispatch.OutboxDispatcher>().DispatchPendingAsync(Ct);
        foreach (var person in coming ? new[] { app.Dana, app.Alex } : [])
        {
            await app.Organiser.Put($"/api/game-nights/{night}/registrations/{person.Value}", new { registered = true }).Ok();
        }

        if (state is "voting open" or "voting closed")
        {
            await PhaseAsync(night, "HostCall", "close");
        }

        if (state == "voting closed")
        {
            await PhaseAsync(night, "Voting", "close");
        }

        if (state == "not open yet")
        {
            await app.HostCallOpensAsync(new(night), DateTimeOffset.UtcNow.AddDays(1));
        }

        return night;
    }

    private static async Task<string?> CodeAsync(Task<HttpResponseMessage> call)
    {
        using var answer = await call;
        var text = await answer.Content.ReadAsStringAsync(Ct);
        if (answer.IsSuccessStatusCode)
        {
            return null;
        }

        using var problem = JsonDocument.Parse(text);
        return problem.RootElement.GetProperty("code").GetString();
    }

    [Theory]
    [InlineData("games being offered", true, false, "voting-not-open")]
    [InlineData("games being offered", false, false, "voting-not-open")]
    [InlineData("games being offered", true, true, null)]
    [InlineData("games being offered", false, true, "not-registered")]
    [InlineData("voting open", true, false, null)]
    [InlineData("voting open", false, false, "not-registered")]
    [InlineData("voting open", false, true, "not-registered")]
    [InlineData("voting closed", true, false, "voting-closed")]
    [InlineData("voting closed", false, false, "voting-closed")]
    [InlineData("voting closed", true, true, null)]
    [InlineData("tables published", true, false, "voting-closed")]
    [InlineData("not open yet", true, false, "voting-not-open")]
    [Covers("GET", "/api/nights/{nightId:guid}/democracy")]
    [Covers("PUT", "/api/me/nights/{id:guid}/ballot")]
    public async Task Saving_choices_is_refused_with_the_code_Sheet_view_gave(string state, bool coming, bool organiser, string? code)
    {
        var night = await NightAsync(state, coming);
        var who = organiser ? app.Organiser : app.Member;

        var said = (await who.Get($"/api/nights/{night}/democracy?includeRefusals=true").Ok()).GetProperty("refusals").GetProperty("ballot").GetString();
        var refused = await CodeAsync(who.Put($"/api/me/nights/{night}/ballot", new { ranks = Array.Empty<Guid>(), ok = Array.Empty<Guid>(), no = Array.Empty<Guid>() }));

        Assert.Equal((code, code), (said, refused));
    }

    /// <summary>A cancelled night has left Sheet view, so there is no code for it to give: it and a change to the caller's choices both answer that it isn't coming up.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Covers("GET", "/api/nights/{nightId:guid}/democracy")]
    [Covers("PUT", "/api/me/nights/{id:guid}/ballot")]
    public async Task A_cancelled_night_has_no_Sheet_view_and_takes_no_choices(bool organiser)
    {
        var night = await NightAsync("voting open", coming: true);
        await app.Organiser.Post($"/api/game-nights/{night}/cancel").Ok();
        var who = organiser ? app.Organiser : app.Member;

        await who.Get($"/api/nights/{night}/democracy").Refused(System.Net.HttpStatusCode.NotFound, "night-not-found");
        await who.Put($"/api/me/nights/{night}/ballot", new { ranks = Array.Empty<Guid>(), ok = Array.Empty<Guid>(), no = Array.Empty<Guid>() }).Refused(System.Net.HttpStatusCode.NotFound, "night-not-found");
    }

    /// <summary>The same for a host's game, a place included: no room, room kept for the caller who is waiting, and room kept for someone else.</summary>
    [Theory]
    [InlineData("games being offered", true, false, null)]
    [InlineData("games being offered", false, false, null)]
    [InlineData("not open yet", true, false, "host-call-closed")]
    [InlineData("voting open", true, false, "host-call-closed")]
    [InlineData("voting closed", true, true, null)]
    [InlineData("full", false, false, "night-full")]
    [InlineData("full", false, true, null)]
    [InlineData("kept for the caller", false, false, "already-waiting")]
    [InlineData("kept for someone else", false, false, "people-waiting")]
    [Covers("GET", "/api/nights/{nightId:guid}/democracy")]
    [Covers("POST", "/api/game-nights/{id:guid}/nominations")]
    public async Task Offering_a_game_is_refused_with_the_code_Sheet_view_gave(string state, bool coming, bool organiser, string? code)
    {
        var night = await NightAsync(state, coming);
        if (state is "full" or "kept for the caller" or "kept for someone else")
        {
            var (gus, link) = (app.NameOnly["Gus"].Value, $"/api/game-nights/{night}");
            await app.Organiser.Put($"{link}/registrations/{gus}", new { registered = true }).Ok();
            await app.Organiser.Put($"{link}/settings", new { capacity = 1 }).Ok();
            if (state != "full")
            {
                // The place comes free while nothing is open; the host call has just opened and nobody has been given it yet.
                await (state == "kept for the caller" ? app.Member : app.As(app.Ellis)).Put($"/api/nights/{night}/wait", new { }).NoContent();
                await app.HostCallOpensAsync(new(night), DateTimeOffset.UtcNow.AddDays(1));
                await app.Organiser.Put($"{link}/registrations/{gus}", new { registered = false }).Ok();
                await app.HostCallOpensAsync(new(night), DateTimeOffset.UtcNow.AddMinutes(-1));
            }
        }

        var who = organiser ? app.Organiser : app.Member;
        var said = (await who.Get($"/api/nights/{night}/democracy?includeRefusals=true").Ok()).GetProperty("refusals").GetProperty("nomination").GetString();
        var refused = await CodeAsync(who.Post($"/api/game-nights/{night}/nominations", new { gameId = await app.GameAsync("Azul"), preferred = false }));

        Assert.Equal((code, code), (said, refused));
    }

    /// <summary>At the most games per host the caller may still nominate, by replacing one: the read gives no code, no number is refused and a number in use is taken.</summary>
    [Fact]
    [Covers("GET", "/api/nights/{nightId:guid}/democracy")]
    [Covers("POST", "/api/game-nights/{id:guid}/nominations")]
    public async Task A_host_with_the_most_games_may_only_replace_one()
    {
        var night = await NightAsync("games being offered", coming: true);
        var most = (await app.Member.Get($"/api/nights/{night}/democracy").Ok()).GetProperty("maxNominationsPerHost").GetInt32();
        var games = await app.OfferedGamesAsync(most + 1);
        Task<HttpResponseMessage> Nominate(Guid game, int? number) => app.Member.Post($"/api/game-nights/{night}/nominations", new { gameId = game, preferred = false, number });
        foreach (var game in games.Take(most))
        {
            Assert.Null(await CodeAsync(Nominate(game, null)));
        }

        Assert.Null((await app.Member.Get($"/api/nights/{night}/democracy?includeRefusals=true").Ok()).GetProperty("refusals").GetProperty("nomination").GetString());
        Assert.Equal("nomination-limit", await CodeAsync(Nominate(games[most], null)));
        Assert.Null(await CodeAsync(Nominate(games[most], 1)));
    }

    /// <summary>Someone signed in who hasn't joined the club: room and an open host call are not enough (Selection asks the night's host selection).</summary>
    [Fact]
    [Covers("GET", "/api/nights/{nightId:guid}/democracy")]
    public async Task An_account_that_has_not_joined_is_given_the_codes_it_is_then_refused_with()
    {
        var night = await NightAsync("games being offered", coming: false);
        var (client, id) = await app.NewAccountAsync("not-joined-sheet@example.com", "Nora Notjoined");

        var said = (await client.Get($"/api/nights/{night}/democracy?includeRefusals=true&link={Uri.EscapeDataString(app.ClubLink)}").Ok()).GetProperty("refusals");

        Assert.Equal("members-only", said.GetProperty("nomination").GetString());
        Assert.Equal("members-only", await CodeAsync(client.Post($"/api/game-nights/{night}/nominations", new { gameId = await app.GameAsync("Azul"), preferred = false })));

        // Picks are theirs to change with the link they came by, so the code is the one the link's own operation gives.
        var none = new { ranks = Array.Empty<Guid>(), ok = Array.Empty<Guid>(), no = Array.Empty<Guid>() };
        Assert.Equal("voting-not-open", said.GetProperty("ballot").GetString());
        Assert.Equal("voting-not-open", await CodeAsync(client.Put($"/api/n/{Uri.EscapeDataString(app.ClubLink)}/nights/{night}/ballots/{id}", none)));
        Assert.Equal("members-only", await CodeAsync(client.Put($"/api/me/nights/{night}/ballot", none)));
    }

    /// <summary>The night's reads for a member need the caller to be of the club, or to hold its current link.</summary>
    [Fact]
    [Covers("GET", "/api/nights/{nightId:guid}/democracy")]
    [Covers("GET", "/api/me/nights")]
    [Covers("GET", "/api/me/nights/{id:guid}")]
    public async Task A_night_is_read_by_members_and_with_the_current_link()
    {
        var night = await NightAsync("games being offered", coming: false);
        var (client, _) = await app.NewAccountAsync("reads-not-joined@example.com", "Rhea Notjoined");
        var read = $"/api/nights/{night}/democracy";

        await client.Get(read).Refused(HttpStatusCode.Forbidden, "members-only");
        await client.Get($"{read}?link=an-old-link").Refused(HttpStatusCode.NotFound, "link-invalid");
        await client.Get($"{read}?link={Uri.EscapeDataString(app.ClubLink)}").Ok();
        await client.Get("/api/me/nights").Refused(HttpStatusCode.Forbidden, "members-only");
        await client.Get($"/api/me/nights/{night}").Refused(HttpStatusCode.Forbidden, "members-only");

        await app.Member.Get(read).Ok();
        await app.Member.Get("/api/me/nights").Ok();
        await app.Member.Get($"/api/me/nights/{night}").Ok();
    }

    /// <summary>Through the club link: with no name given either change needs one first; a name-only member may nominate, as the link then lets them.</summary>
    [Fact]
    [Covers("GET", "/api/nights/{nightId:guid}/democracy")]
    [Covers("POST", "/api/n/{link}/nights/{nightId:guid}/host-call/{personId:guid}/nominations")]
    public async Task A_visitor_is_asked_for_a_name_first_and_a_name_only_member_may_nominate()
    {
        var night = await NightAsync("games being offered", coming: false);
        var link = Uri.EscapeDataString(app.ClubLink);

        var visitor = (await (await app.AttendeeAsync()).Get($"/api/nights/{night}/democracy?link={link}&includeRefusals=true").Ok()).GetProperty("refusals");
        Assert.Equal(("sign-in-or-name-required", "sign-in-or-name-required"), (visitor.GetProperty("ballot").GetString(), visitor.GetProperty("nomination").GetString()));

        var gus = app.NameOnly["Gus"];
        var browser = await app.AttendeeAsAsync(gus);
        var named = (await browser.Get($"/api/nights/{night}/democracy?includeRefusals=true").Ok()).GetProperty("refusals");
        Assert.Equal(("voting-not-open", null), (named.GetProperty("ballot").GetString(), named.GetProperty("nomination").GetString()));
        await browser.Post($"/api/n/{link}/nights/{night}/host-call/{gus.Value}/nominations", new { gameId = await app.GameAsync("Azul"), preferred = false }).Ok();
    }
}
/// <summary>Makes a one-off night whose phases have not started: its Host call opens in ten days (FR-055d).</summary>
internal static class NotOpenYetNight
{
    public static async Task<GameKnights.SharedKernel.GameNightId> CreateAsync(IServiceProvider services, GameKnights.SharedKernel.PersonId organiser, Func<Task> deliver, CancellationToken ct, int daysAhead = 170)
    {
        GameKnights.SharedKernel.GameNightId night;
        using (var scope = services.CreateScope())
        {
            var opened = await scope.ServiceProvider.GetRequiredService<GameKnights.GameNights.Contracts.IScheduleNights>().CreateOneOffAsync(
                new GameKnights.GameNights.Contracts.OneOffNightRequest(DateOnly.FromDateTime(DateTime.UtcNow).AddDays(daysAhead), new TimeOnly(19, 0), null, "Not open yet", null, null), organiser, ct);
            Assert.True(opened.IsSuccess, opened.Refusal?.Message);
            night = opened.Value!.Id;
        }

        await deliver(); // the night's phases are set up from its GameNightOpened event
        using (var scope = services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<GameKnights.Selection.Data.SelectionDbContext>();
            var phases = await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.ToListAsync(
                db.Set<GameKnights.Selection.Domain.Phases.Phase>().Where(p => p.GameNightId == night), ct);
            Assert.NotEmpty(phases);
            foreach (var phase in phases)
            {
                db.Entry(phase).Property(p => p.OpensAt).CurrentValue = phase.Kind == "HostCall" ? DateTimeOffset.UtcNow.AddDays(10) : null;
                db.Entry(phase).Property(p => p.ClosesAt).CurrentValue = null;
            }

            await db.SaveChangesAsync(ct);
        }

        return night;
    }
}
