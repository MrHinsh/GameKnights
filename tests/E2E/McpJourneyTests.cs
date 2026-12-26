using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using GameKnights.Membership.Contracts;
using GameKnights.People.Contracts;
using GameKnights.People.SignIn.Development;
using GameKnights.SharedKernel;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace GameKnights.Tests.E2E;

/// <summary>
/// The MCP server (T120): an AI assistant's journeys through /mcp with a development access token, over
/// the real HTTP transport, against the running app and the sample club.
/// </summary>
[Collection(AppCollection.Name)]
public class McpJourneyTests(RunningApp app)
{
    private async Task<PersonId> AccountAsync(string name)
    {
        using var scope = app.Services.CreateScope();
        var accounts = await scope.ServiceProvider.GetRequiredService<IPeopleQueries>().GetAccountsAsync(default);
        return accounts.First(a => a.DisplayName == name).Id;
    }

    private async Task<McpClient> ConnectAsync(string name)
    {
        var token = DevelopmentToken.For(await AccountAsync(name));
        var transport = new HttpClientTransport(new HttpClientTransportOptions
        {
            Endpoint = new Uri(app.BaseUrl + "/mcp"),
            TransportMode = HttpTransportMode.StreamableHttp,
            AdditionalHeaders = new Dictionary<string, string> { ["Authorization"] = "Bearer " + token },
        });
        return await McpClient.CreateAsync(transport, cancellationToken: TestContext.Current.CancellationToken);
    }

    private static async Task<JsonElement> CallAsync(McpClient client, string tool, Dictionary<string, object?>? args = null)
    {
        var result = await client.CallToolAsync(tool, args ?? [], cancellationToken: TestContext.Current.CancellationToken);
        var text = string.Concat(result.Content.OfType<TextContentBlock>().Select(t => t.Text));
        Assert.True(result.IsError != true, $"{tool} failed: {text}");
        return text.StartsWith('{') || text.StartsWith('[') ? JsonDocument.Parse(text).RootElement : JsonSerializer.SerializeToElement(text);
    }

    private static async Task<(Guid First, Guid Second)> NightsAsync(McpClient client)
    {
        var nights = (await CallAsync(client, "list_upcoming_nights")).GetProperty("nights");
        return (nights[0].GetProperty("gameNightId").GetGuid(), nights[1].GetProperty("gameNightId").GetGuid());
    }

    /// <summary>#114 SC-004a: get_my_emails gives today's My messages list: kinds, order, help and when.</summary>
    [Fact]
    public async Task get_my_emails_gives_todays_My_messages_list()
    {
        await using var client = await ConnectAsync("Ellis Player");
        var answer = await CallAsync(client, "get_my_emails");
        var rows = (answer.ValueKind == JsonValueKind.Array ? answer : answer.GetProperty("result")).EnumerateArray().ToList();
        string? Text(JsonElement row, string name) => row.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

        Assert.Equal(
            ["NominationsOpen", "VotingOpen", "VotingClosesSoon", "VotingClosesSoon2", "VotingClosesSoon3", "PlaceOnNight", "TablesPublished", "SeatChanged", "NightCancelled", "NightMoved", "RoleChanged", "NameClaimed"],
            rows.Select(r => Text(r, "kind")));
        Assert.Equal(
            ["When the Host call opens and hosts can put games forward", "When sign-up and picks open", "Only where voting's close is scheduled", null, null,
             "When you're on the Reserves List and a place comes free.", "Which table you're at, with a link to the tables", "If an organiser moves you after the tables are out", "If a night you're coming to is cancelled",
             "If a night you're coming to moves to another date", "If you become an organiser or step down", "Organisers: when a member says which name on the list is theirs"],
            rows.Select(r => Text(r, "help")));
        Assert.Equal(
            ["When it opens", "When it opens", "When it happens", "When an organiser publishes", "When it happens", "When it happens", "When it happens", "When it happens", "When it happens"],
            rows.Where((_, i) => i is < 2 or > 4).Select(r => Text(r, "when")));
        Assert.All(rows.Skip(2).Take(3), r => Assert.Matches("^(.+ before the close|The club doesn't send this reminder)$", Text(r, "when")!));
    }

    [Fact]
    public async Task An_account_holder_lists_nights_and_registers_and_withdraws()
    {
        await using var client = await ConnectAsync("Ellis Player");
        var me = await CallAsync(client, "who_am_i");
        Assert.Equal("Ellis Player", me.GetProperty("name").GetString());

        var (first, second) = await NightsAsync(client);
        var nights = (await CallAsync(client, "list_upcoming_nights")).GetProperty("nights");
        Assert.True(nights[0].GetProperty("youAreComing").GetBoolean());
        Assert.False(nights[1].GetProperty("youAreComing").GetBoolean());
        Assert.NotEqual(first, second);

        await CallAsync(client, "register_for_night", new() { ["gameNightId"] = second });
        nights = (await CallAsync(client, "list_upcoming_nights")).GetProperty("nights");
        Assert.True(nights[1].GetProperty("youAreComing").GetBoolean());

        await CallAsync(client, "withdraw_from_night", new() { ["gameNightId"] = second });
        nights = (await CallAsync(client, "list_upcoming_nights")).GetProperty("nights");
        Assert.False(nights[1].GetProperty("youAreComing").GetBoolean());
    }

    [Fact]
    public async Task An_assistant_sees_people_on_a_night_by_their_Your_name()
    {
        // #42: get_night reads the same view as the club link, so people show by their "Your name" as typed.
        string link;
        using (var scope = app.Services.CreateScope())
        {
            link = Uri.EscapeDataString(await scope.ServiceProvider.GetRequiredService<GameKnights.Membership.Contracts.IClubLink>().GetTokenAsync(TestContext.Current.CancellationToken));
        }

        await using var client = await ConnectAsync("Ellis Player");
        var (first, _) = await NightsAsync(client);
        using var http = new HttpClient { BaseAddress = new Uri(app.BaseUrl) };
        var added = await http.PostAsJsonAsync($"/api/n/{link}/people", new { name = "Wren Halloway" }, TestContext.Current.CancellationToken);
        var id = (await added.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken)).GetProperty("id").GetGuid();
        var night = await CallAsync(client, "get_night", new() { ["gameNightId"] = first });

        // No list of names on the night (FR-314-2); suggest_names finds the name as typed (FR-314-1).
        Assert.False(night.TryGetProperty("knownNames", out _));
        var found = await CallAsync(client, "suggest_names", new() { ["link"] = Uri.UnescapeDataString(link), ["q"] = "wren" });
        Assert.Contains(found.EnumerateArray(), p => p.GetProperty("id").GetGuid() == id && p.GetProperty("name").GetString() == "Wren Halloway");

        var shown = found.EnumerateArray()
            .Concat(night.GetProperty("registeredPeople").EnumerateArray())
            .Select(p => p.GetProperty("name").GetString()!)
            .ToList();
        Assert.NotEmpty(shown);
        Assert.All(shown, n => Assert.False(string.IsNullOrWhiteSpace(n)));
    }

    [Fact]
    public async Task A_member_sees_their_sign_in_and_sets_and_clears_their_notifications_email()
    {
        await using var client = await ConnectAsync("Ellis Player");
        var me = await CallAsync(client, "who_am_i");
        Assert.False(string.IsNullOrEmpty(me.GetProperty("signIn").GetProperty("provider").GetString()));
        var original = me.GetProperty("notificationsEmail").GetProperty("address").GetString();

        try
        {
            var set = await CallAsync(client, "set_notifications_email", new() { ["email"] = "ellis.games@example.net" });
            Assert.Equal("ellis.games@example.net", set.GetProperty("notificationsEmail").GetProperty("address").GetString());
            Assert.False(set.GetProperty("notificationsEmail").GetProperty("confirmed").GetBoolean());
            Assert.Equal("ellis.games@example.net", (await CallAsync(client, "who_am_i")).GetProperty("notificationsEmail").GetProperty("address").GetString());

            var bad = await client.CallToolAsync("set_notifications_email", new Dictionary<string, object?> { ["email"] = "not an email" }, cancellationToken: TestContext.Current.CancellationToken);
            Assert.True(bad.IsError);

            var cleared = await CallAsync(client, "set_notifications_email", new() { ["email"] = "" });
            Assert.Equal(JsonValueKind.Null, cleared.GetProperty("notificationsEmail").GetProperty("address").ValueKind);
        }
        finally
        {
            await CallAsync(client, "set_notifications_email", new() { ["email"] = original });
        }
    }

    [Fact]
    public async Task A_host_finds_a_game_on_BGG_and_nominates_it()
    {
        await using var client = await ConnectAsync("Casey Host");
        var (_, second) = await NightsAsync(client);

        var hits = await CallAsync(client, "search_games", new() { ["query"] = "https://boardgamegeek.com/boardgame/9209/ticket-to-ride" });
        var bggId = hits[0].GetProperty("bggId").GetInt32();
        Assert.Equal(9209, bggId);

        var call = await CallAsync(client, "nominate_game", new() { ["gameNightId"] = second, ["bggId"] = bggId, ["preferred"] = true });
        Assert.Contains(call.GetProperty("mine").EnumerateArray(), n => n.GetProperty("game").GetProperty("name").GetString() == "Ticket to Ride");
    }

    [Fact]
    public async Task A_member_sees_the_games_offered_and_sets_their_picks()
    {
        await using var client = await ConnectAsync("Dana Player");
        var (first, _) = await NightsAsync(client);

        var offered = await CallAsync(client, "list_offered_games", new() { ["gameNightId"] = first });
        Assert.True(offered.GetProperty("votingOpen").GetBoolean());
        var wingspan = offered.GetProperty("games").EnumerateArray().First(g => g.GetProperty("name").GetString()!.StartsWith("Wingspan", StringComparison.Ordinal));
        // Dana's sample picks, put back at the end: other journeys read them.
        var before = (await CallAsync(client, "get_my_picks", new() { ["gameNightId"] = first })).GetProperty("ballot");
        Guid[] Ids(string p) => before.GetProperty(p).EnumerateArray().Select(e => e.GetGuid()).ToArray();

        var picks = await CallAsync(client, "set_my_picks", new()
        {
            ["gameNightId"] = first,
            ["ranked"] = new[] { wingspan.GetProperty("gameId").GetGuid() },
            ["ok"] = Array.Empty<Guid>(),
        });
        Assert.StartsWith("Wingspan", picks.GetProperty("ranked")[0].GetString(), StringComparison.Ordinal);

        var again = await CallAsync(client, "get_my_picks", new() { ["gameNightId"] = first });
        Assert.Equal(1, again.GetProperty("ranked").GetArrayLength());
        // Board 1d (FR-101-11): the ranking as the night page shows it, its places and how many are empty.
        Assert.Equal("Democracy", again.GetProperty("mode").GetString());
        var places = again.GetProperty("places").GetInt32();
        Assert.Equal(offered.GetProperty("maxRanks").GetInt32(), places);
        Assert.Equal(places - 1, again.GetProperty("placesEmpty").GetInt32());

        // Not for me on the ranked game takes it out of the ranking, as the page's button does, by sending the ballot again.
        var marked = await CallAsync(client, "set_my_picks", new()
        {
            ["gameNightId"] = first,
            ["ranked"] = Array.Empty<Guid>(),
            ["ok"] = Array.Empty<Guid>(),
            ["no"] = new[] { wingspan.GetProperty("gameId").GetGuid() },
        });
        Assert.Equal(0, marked.GetProperty("ranked").GetArrayLength());
        Assert.StartsWith("Wingspan", marked.GetProperty("no")[0].GetString(), StringComparison.Ordinal);
        Assert.Equal(places, marked.GetProperty("placesEmpty").GetInt32());

        await CallAsync(client, "set_my_picks", new() { ["gameNightId"] = first, ["ranked"] = Ids("ranks"), ["ok"] = Ids("ok"), ["no"] = Ids("no") });

        // FR-101-12: the Not for me just given is remembered for Dana, offered back while tonight's ballot has no mark for it.
        var wingspanId = wingspan.GetProperty("gameId").GetGuid();
        var after = await CallAsync(client, "get_my_picks", new() { ["gameNightId"] = first });
        if (!Ids("ranks").Concat(Ids("ok")).Concat(Ids("no")).Contains(wingspanId))
        {
            Assert.Contains(after.GetProperty("rememberedNo").EnumerateArray(), n => n.GetString()!.StartsWith("Wingspan", StringComparison.Ordinal));
            Assert.DoesNotContain(after.GetProperty("no").EnumerateArray(), n => n.GetString()!.StartsWith("Wingspan", StringComparison.Ordinal));
        }
        else
        {
            Assert.DoesNotContain(after.GetProperty("rememberedNo").EnumerateArray(), n => n.GetString()!.StartsWith("Wingspan", StringComparison.Ordinal));
        }
    }

    [Fact]
    public async Task Set_my_picks_changes_only_the_callers_own_picks()
    {
        // FR-305-9: each person changes only their own picks. The tool takes no person to act for.
        await using var client = await ConnectAsync("Dana Player");
        var tool = (await client.ListToolsAsync(cancellationToken: TestContext.Current.CancellationToken)).Single(t => t.Name == "set_my_picks");
        var parameters = tool.JsonSchema.GetProperty("properties").EnumerateObject().Select(p => p.Name).ToList();
        Assert.Equal(SetMyPicksParameters, parameters.Order(StringComparer.Ordinal));

        // Dana setting her picks leaves Ellis's as they were.
        var (first, _) = await NightsAsync(client);
        await using var ellis = await ConnectAsync("Ellis Player");
        var ellisBefore = (await CallAsync(ellis, "get_my_picks", new() { ["gameNightId"] = first })).GetProperty("ballot").GetRawText();
        var dana = (await CallAsync(client, "get_my_picks", new() { ["gameNightId"] = first })).GetProperty("ballot");
        Guid[] Ids(string p) => dana.GetProperty(p).EnumerateArray().Select(e => e.GetGuid()).ToArray();
        var saved = await CallAsync(client, "set_my_picks", new() { ["gameNightId"] = first, ["ranked"] = Ids("ranks"), ["ok"] = Ids("ok"), ["no"] = Ids("no") });
        Assert.Equal(dana.GetProperty("personId").GetGuid(), saved.GetProperty("ballot").GetProperty("personId").GetGuid());
        Assert.Equal(ellisBefore, (await CallAsync(ellis, "get_my_picks", new() { ["gameNightId"] = first })).GetProperty("ballot").GetRawText());
    }

    private static readonly string[] SetMyPicksParameters = ["anyGame", "gameNightId", "no", "ok", "preferredComplexity", "ranked"];
    private static readonly string[] Cooperative = ["Cooperative Game"];

    [Fact]
    public async Task A_member_searches_and_filters_the_games_offered_and_finds_people()
    {
        await using var client = await ConnectAsync("Dana Player");
        var (first, _) = await NightsAsync(client);

        // The same search, filters and sort as the screens (FR-018a), with BGG's mechanisms and description (FR-013).
        var all = await CallAsync(client, "list_offered_games", new() { ["gameNightId"] = first, ["sort"] = "name" });
        var total = all.GetProperty("games").GetArrayLength();
        var pandemic = await CallAsync(client, "list_offered_games", new() { ["gameNightId"] = first, ["mechanisms"] = Cooperative });
        var game = Assert.Single(pandemic.GetProperty("games").EnumerateArray());
        Assert.StartsWith("Pandemic", game.GetProperty("name").GetString(), StringComparison.Ordinal);
        Assert.Contains("Cooperative Game", game.GetProperty("mechanisms").EnumerateArray().Select(m => m.GetString()));
        Assert.False(string.IsNullOrEmpty(game.GetProperty("description").GetString()));
        Assert.Equal("https://boardgamegeek.com/boardgame/30549", game.GetProperty("bggUrl").GetString());
        Assert.Equal($"Showing 1 of {total} games", pandemic.GetProperty("shown").GetString());

        var none = await CallAsync(client, "list_offered_games", new() { ["gameNightId"] = first, ["search"] = "no such game at all" });
        Assert.Equal(0, none.GetProperty("games").GetArrayLength());
        Assert.StartsWith("No games match", none.GetProperty("shown").GetString(), StringComparison.Ordinal);

        // The game-list filters (FR-312-2): players, playing time, teaching and hide what I've picked, applied by the API.
        var games = all.GetProperty("games").EnumerateArray().ToList();
        var five = await CallAsync(client, "list_offered_games", new() { ["gameNightId"] = first, ["players"] = 5 });
        Assert.Equal(games.Count(g => g.GetProperty("maxPlayers").GetInt32() >= 5), five.GetProperty("games").GetArrayLength());
        Assert.Equal($"Showing {five.GetProperty("games").GetArrayLength()} of {total} games", five.GetProperty("shown").GetString());
        var quick = await CallAsync(client, "list_offered_games", new() { ["gameNightId"] = first, ["playTime"] = "short" });
        Assert.Equal(games.Count(g => g.GetProperty("playingTimeMinutes").GetInt32() <= 30), quick.GetProperty("games").GetArrayLength());
        var taught = await CallAsync(client, "list_offered_games", new() { ["gameNightId"] = first, ["teaching"] = true });
        var known = await CallAsync(client, "list_offered_games", new() { ["gameNightId"] = first, ["teaching"] = false });
        Assert.Equal(total, taught.GetProperty("games").GetArrayLength() + known.GetProperty("games").GetArrayLength());
        var mine = (await CallAsync(client, "get_my_picks", new() { ["gameNightId"] = first })).GetProperty("ballot").GetProperty("ranks")
            .EnumerateArray().Select(e => e.GetGuid()).ToHashSet();
        var unpicked = await CallAsync(client, "list_offered_games", new() { ["gameNightId"] = first, ["hidePicked"] = true });
        Assert.Equal(total - games.Count(g => mine.Contains(g.GetProperty("gameId").GetGuid())), unpicked.GetProperty("games").GetArrayLength());
        Assert.DoesNotContain(unpicked.GetProperty("games").EnumerateArray(), g => mine.Contains(g.GetProperty("gameId").GetGuid()));

        // Who's coming (FR-018): the viewer first, searchable.
        var night = await CallAsync(client, "get_night", new() { ["gameNightId"] = first });
        Assert.Equal("Dana Player", night.GetProperty("participants")[0].GetProperty("name").GetString());
        var found = await CallAsync(client, "get_night", new() { ["gameNightId"] = first, ["peopleSearch"] = "Frankie" });
        Assert.Contains(found.GetProperty("participants").EnumerateArray(), p => p.GetProperty("name").GetString()!.StartsWith("Frankie", StringComparison.Ordinal));
        Assert.True(found.GetProperty("participants").GetArrayLength() < night.GetProperty("participants").GetArrayLength());
    }

    [Fact]
    public async Task A_hosts_picks_default_to_their_own_nominations_until_they_change_them()
    {
        await using var client = await ConnectAsync("Casey Host");
        var (_, second) = await NightsAsync(client);
        var hits = await CallAsync(client, "search_games", new() { ["query"] = "Carcassonne" });
        await CallAsync(client, "nominate_game", new() { ["gameNightId"] = second, ["bggId"] = hits[0].GetProperty("bggId").GetInt32(), ["preferred"] = true });

        // Their games stand in once they are coming (#113, FR-022): nominating signs them up a moment later, from the outbox.
        var picks = await CallAsync(client, "get_my_picks", new() { ["gameNightId"] = second });
        for (var i = 0; i < 50 && !picks.GetProperty("isDefault").GetBoolean(); i++)
        {
            await Task.Delay(100, TestContext.Current.CancellationToken);
            picks = await CallAsync(client, "get_my_picks", new() { ["gameNightId"] = second });
        }

        // FR-016a: shown as the host's picks, counted as their ballot, until they change them.
        Assert.True(picks.GetProperty("isDefault").GetBoolean());
        Assert.Equal("Carcassonne", picks.GetProperty("ranked")[0].GetString());
    }

    [Fact]
    public async Task An_organiser_sees_the_themes_the_club_can_choose()
    {
        await using var client = await ConnectAsync("Alex Organiser");

        var themes = await CallAsync(client, "get_club_themes");
        Assert.Equal(2, themes.GetProperty("themes").GetArrayLength());
        Assert.All(themes.GetProperty("themes").EnumerateArray(), t => Assert.False(t.TryGetProperty("checks", out _)));
    }

    [Fact]
    public async Task A_member_asks_where_they_are_sitting_before_the_tables_are_published()
    {
        // The second night's tables are never published in the sample club (other journeys publish the first's).
        await using var client = await ConnectAsync("Dana Player");
        var (_, second) = await NightsAsync(client);
        var table = await CallAsync(client, "where_am_i_sitting", new() { ["gameNightId"] = second });
        Assert.False(table.GetProperty("tablesPublished").GetBoolean());
        Assert.Equal(JsonValueKind.Null, table.GetProperty("table").ValueKind);
    }

    [Fact]
    public async Task A_member_claims_their_name_once_and_an_organiser_undoes_it()
    {
        PersonSummary nameOnly;
        using (var scope = app.Services.CreateScope())
        {
            var ct = TestContext.Current.CancellationToken;
            nameOnly = (await scope.ServiceProvider.GetRequiredService<IAddNameOnlyMember>().AddAsync("Mcpclaimed", null, GameKnights.SharedKernel.Events.Channel.OpenLink, ct)).Value!;
            var claimer = await scope.ServiceProvider.GetRequiredService<ISignIn>().SignInAsync("development", "mcp-claimer", SignInEmail.Verified("mcp-claimer@example.com"), "Mcp Claimer", ct);
            Assert.True(claimer.IsSuccess);
            var link = scope.ServiceProvider.GetRequiredService<IClubLink>();
            Assert.True((await link.JoinAsync(await link.GetTokenAsync(ct), claimer.Value!.Id, ct)).IsSuccess);
        }

        await using var member = await ConnectAsync("Mcp Claimer");
        var step = await CallAsync(member, "claim_name");
        Assert.True(step.GetProperty("show").GetBoolean());
        var names = step.GetProperty("names").EnumerateArray().Select(n => n.GetProperty("name").GetString()).ToList();
        Assert.Contains("Mcpclaimed", names);
        Assert.DoesNotContain("Alex Organiser", names);

        var done = await CallAsync(member, "claim_name", new() { ["personId"] = nameOnly.Id.Value });
        Assert.False(done.GetProperty("show").GetBoolean());
        var again = await member.CallToolAsync("claim_name", new Dictionary<string, object?> { ["none"] = true }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(again.IsError);

        await using var organiser = await ConnectAsync("Alex Organiser");
        var claims = await CallAsync(organiser, "list_name_claims");
        var account = claims.EnumerateArray().Single(c => c.GetProperty("name").GetString() == "Mcpclaimed").GetProperty("accountId").GetGuid();
        await CallAsync(organiser, "undo_member_merge", new() { ["accountId"] = account, ["confirm"] = true });
        Assert.DoesNotContain((await CallAsync(organiser, "list_name_claims")).EnumerateArray(), c => c.GetProperty("name").GetString() == "Mcpclaimed");
    }

    [Fact]
    public async Task A_member_cannot_use_organiser_tools()
    {
        await using var client = await ConnectAsync("Dana Player");
        var result = await client.CallToolAsync("list_members", cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(result.IsError);
    }

    [Fact]
    public async Task An_organiser_exports_the_night_as_CSV_text()
    {
        await using var client = await ConnectAsync("Alex Organiser");
        var registrations = (await CallAsync(client, "export_registrations_csv", new() { ["gameNightId"] = app.CurrentNight.Value })).GetString()!;
        Assert.StartsWith("Name,Registered at,Through,1st,2nd,3rd", registrations, StringComparison.Ordinal);
        Assert.Contains("Harper", registrations, StringComparison.Ordinal);

        var tables = (await CallAsync(client, "export_tables_csv", new() { ["gameNightId"] = app.CurrentNight.Value })).GetString()!;
        Assert.StartsWith("Table,Game,Host,Player,Role", tables, StringComparison.Ordinal);

        await using var member = await ConnectAsync("Dana Player");
        var refused = await member.CallToolAsync("export_registrations_csv", new Dictionary<string, object?> { ["gameNightId"] = app.CurrentNight.Value }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(refused.IsError);
    }

    [Fact]
    public async Task An_organiser_nominates_and_signs_up_for_a_member()
    {
        // NM-17: nominate_for_member (M21) and sign_up_for_member (M34), proxy changes; members are refused.
        await using var client = await ConnectAsync("Alex Organiser");
        var (_, second) = await NightsAsync(client);
        var members = await CallAsync(client, "add_name_only_member", new() { ["name"] = "Sol Proxyhost" });
        var sol = members.GetProperty("nameOnly").EnumerateArray().First(m => m.GetProperty("name").GetString() == "Sol Proxyhost").GetProperty("id").GetGuid();
        members = await CallAsync(client, "add_name_only_member", new() { ["name"] = "Tam Proxyplayer" });
        var tam = members.GetProperty("nameOnly").EnumerateArray().First(m => m.GetProperty("name").GetString() == "Tam Proxyplayer").GetProperty("id").GetGuid();

        var call = await CallAsync(client, "nominate_for_member", new() { ["gameNightId"] = second, ["personId"] = sol, ["confirm"] = true, ["bggId"] = 9209 });
        var nomination = call.GetProperty("mine").EnumerateArray().Single(n => n.GetProperty("game").GetProperty("name").GetString() == "Ticket to Ride");
        await CallAsync(client, "nominate_for_member", new() { ["gameNightId"] = second, ["personId"] = sol, ["confirm"] = true, ["nominationId"] = nomination.GetProperty("nominationId").GetGuid() });

        await CallAsync(client, "sign_up_for_member", new() { ["gameNightId"] = second, ["personId"] = tam, ["confirm"] = true });
        var night = await CallAsync(client, "get_night", new() { ["gameNightId"] = second, ["peopleSearch"] = "Tam" });
        Assert.Contains(night.GetProperty("participants").EnumerateArray(), p => p.GetProperty("id").GetGuid() == tam);
        await CallAsync(client, "sign_up_for_member", new() { ["gameNightId"] = second, ["personId"] = tam, ["confirm"] = true, ["registered"] = false });

        await using var member = await ConnectAsync("Dana Player");
        var refused = await member.CallToolAsync("sign_up_for_member", new Dictionary<string, object?> { ["gameNightId"] = second, ["personId"] = tam, ["confirm"] = true }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(refused.IsError);
        refused = await member.CallToolAsync("nominate_for_member", new Dictionary<string, object?> { ["gameNightId"] = second, ["personId"] = sol, ["confirm"] = true, ["bggId"] = 9209 }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(refused.IsError);
    }

    [Fact]
    public async Task An_organiser_changes_an_open_night_and_a_member_cannot()
    {
        // NM-17: change_night (M50), an open night's venue, closing time and limits.
        await using var client = await ConnectAsync("Alex Organiser");
        var date = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(40);
        var night = await CallAsync(client, "create_one_off_night", new() { ["night"] = new Dictionary<string, object?> { ["date"] = date.ToString("yyyy-MM-dd"), ["startTime"] = "13:00", ["name"] = "Change Test" } });
        var id = night.GetProperty("id") is { ValueKind: JsonValueKind.Object } o ? o.GetProperty("value").GetGuid() : night.GetProperty("id").GetGuid();

        var changed = await CallAsync(client, "change_night", new() { ["nightId"] = id, ["change"] = new Dictionary<string, object?> { ["venue"] = "Upstairs", ["capacity"] = 10 } });
        Assert.Equal("Upstairs", changed.GetProperty("venue").GetString());
        Assert.Equal(10, changed.GetProperty("capacity").GetInt32());

        await using var member = await ConnectAsync("Dana Player");
        var refused = await member.CallToolAsync("change_night", new Dictionary<string, object?> { ["nightId"] = id, ["change"] = new Dictionary<string, object?> { ["capacity"] = 2 } }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(refused.IsError);
        await CallAsync(client, "cancel_night", new() { ["nightId"] = id, ["confirm"] = true });
    }

    [Fact]
    public async Task An_organiser_lists_the_selection_strategies_and_a_member_cannot()
    {
        await using var client = await ConnectAsync("Alex Organiser");
        var strategies = (await CallAsync(client, "list_strategies", [])).EnumerateArray().ToList();

        Assert.Contains(strategies, s => s.GetProperty("stage").GetString() == "Mode" && s.GetProperty("name").GetString() == "Democracy");
        var host = Assert.Single(strategies, s => s.GetProperty("stage").GetString() == "HostSelection");
        Assert.Equal("Volunteer", host.GetProperty("name").GetString());
        Assert.Equal("Open host call", host.GetProperty("displayName").GetString());
        Assert.All(strategies, s => Assert.True(s.GetProperty("built").GetBoolean()));

        await using var member = await ConnectAsync("Dana Player");
        Assert.True((await member.CallToolAsync("list_strategies", cancellationToken: TestContext.Current.CancellationToken)).IsError);
    }

    [Fact]
    public async Task An_organiser_reads_the_audit_log_filtered_by_person_and_kind()
    {
        await using var client = await ConnectAsync("Alex Organiser");
        var members = await CallAsync(client, "add_name_only_member", new() { ["name"] = "Rae Audit" });
        var rae = members.GetProperty("nameOnly").EnumerateArray().First(m => m.GetProperty("name").GetString() == "Rae Audit").GetProperty("id").GetGuid();

        // The trail is written as the change's event is delivered.
        JsonElement log = default;
        for (var i = 0; i < 40; i++)
        {
            log = await CallAsync(client, "get_audit_log", new() { ["personId"] = rae, ["kind"] = "NameOnlyMemberAdded" });
            if (log.GetProperty("total").GetInt32() > 0)
            {
                break;
            }

            await Task.Delay(250, TestContext.Current.CancellationToken);
        }

        var entry = Assert.Single(log.GetProperty("entries").EnumerateArray());
        Assert.Equal("Alex Organiser", entry.GetProperty("actor").GetString());
        Assert.Equal("SignedIn", entry.GetProperty("channel").GetString());
        Assert.Contains("NameOnlyMemberAdded", log.GetProperty("kinds").EnumerateArray().Select(k => k.GetString()));

        var future = await CallAsync(client, "get_audit_log", new() { ["from"] = "2099-01-01" });
        Assert.Equal(0, future.GetProperty("total").GetInt32());

        await using var member = await ConnectAsync("Dana Player");
        var refused = await member.CallToolAsync("get_audit_log", new Dictionary<string, object?>(), cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(refused.IsError);
    }

    [Fact]
    public async Task Without_a_token_the_server_refuses_and_points_to_its_metadata()
    {
        using var http = new HttpClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, app.BaseUrl + "/mcp")
        {
            Content = new StringContent("""{"jsonrpc":"2.0","id":1,"method":"tools/list"}""", System.Text.Encoding.UTF8, "application/json"),
        };
        request.Headers.Accept.ParseAdd("application/json");
        request.Headers.Accept.ParseAdd("text/event-stream");
        using var response = await http.SendAsync(request, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Contains("resource_metadata", response.Headers.WwwAuthenticate.ToString(), StringComparison.Ordinal);

        // A club link is not a key to the MCP server, and neither is a made-up token.
        using var bad = new HttpRequestMessage(HttpMethod.Post, app.BaseUrl + "/mcp") { Content = new StringContent("""{"jsonrpc":"2.0","id":1,"method":"tools/list"}""", System.Text.Encoding.UTF8, "application/json") };
        bad.Headers.Accept.ParseAdd("application/json");
        bad.Headers.Accept.ParseAdd("text/event-stream");
        bad.Headers.Authorization = new("Bearer", "dev-" + Guid.NewGuid());
        using var refused = await http.SendAsync(bad, TestContext.Current.CancellationToken);
        Assert.True(refused.StatusCode == HttpStatusCode.Unauthorized, $"{refused.StatusCode}: {await refused.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)} {refused.Headers.WwwAuthenticate}");
    }

    [Fact]
    public async Task An_organiser_sees_every_method_previews_one_and_the_board_with_its_problems()
    {
        // T254: the same moments as Build tables' method panel, through get_build_tables and propose_tables.
        await using var client = await ConnectAsync("Alex Organiser");
        var before = await CallAsync(client, "get_build_tables");
        var strategies = before.GetProperty("build").GetProperty("strategies").EnumerateArray().ToList();
        Assert.Equal(["By hand", "Points (Borda)", "Runoff (STV)"], strategies.Select(s => s.GetProperty("plainName").GetString()));
        var board = before.GetProperty("board");
        Assert.True(board.TryGetProperty("problems", out _));
        Assert.True(board.TryGetProperty("suggestions", out _));
        Assert.Equal(before.GetProperty("unseated").GetArrayLength() > 0, board.GetProperty("problems").EnumerateArray().Any(p => p.GetProperty("kind").GetString() == "NotSeated"));

        // A preview keeps a draft to compare and changes nothing on the board.
        var previewed = await CallAsync(client, "propose_tables", new() { ["strategy"] = "Borda", ["gamesToRun"] = null });
        Assert.Contains(previewed.GetProperty("build").GetProperty("proposals").EnumerateArray(), p => p.GetProperty("strategy").GetString() == "Borda");
        Assert.Equal(before.GetProperty("tables").GetRawText(), previewed.GetProperty("tables").GetRawText());
    }}
