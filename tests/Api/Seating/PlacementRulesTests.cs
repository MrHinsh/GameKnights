using System.Net;
using System.Text;
using System.Text.Json;
using GameKnights.Seating.Contracts;

namespace GameKnights.Tests.Api.Seating;

/// <summary>
/// Placement rules and policies over HTTP (contracts/http-api.md, Placement rules; FR-043 to FR-046a, T222): the
/// club's list, one night's, a rule's settings, Keep-apart pairs and newcomer marks. Organisers only; Keep-apart
/// pairs are never shown to anyone else (FR-046).
/// </summary>
public sealed class PlacementRulesTests(ApiApp app) : IClassFixture<ApiApp>
{
    private string N => $"/api/game-nights/{app.Night.Value}";

    [Fact]
    [Covers("GET", "/api/seating/placement-rules")]
    [Covers("PUT", "/api/seating/placement-rules")]
    public async Task An_organiser_turns_the_clubs_rules_on_and_orders_them()
    {
        var rules = await app.Organiser.Get("/api/seating/placement-rules").Ok<PlacementRulesView>();
        Assert.Equal("club", rules.Scope);
        Assert.Contains(rules.Rules, r => r.Name == "KeepApart" && r.Built);

        var chosen = await app.Organiser.Put("/api/seating/placement-rules",
            new PlacementRulesInput([new("NewcomersAtTeachingTables", true), new("KeepApart", true)])).Ok<PlacementRulesView>();
        var on = chosen.Rules.Where(r => r.On).OrderBy(r => r.Order).Select(r => r.Name).ToList();
        Assert.Equal(["NewcomersAtTeachingTables", "KeepApart"], on);

        await app.Organiser.Put("/api/seating/placement-rules", new PlacementRulesInput([new("KeepApart", true), new("KeepApart", false)]))
            .Refused(HttpStatusCode.BadRequest, "rule-twice");
        await app.Organiser.Put("/api/seating/placement-rules", new PlacementRulesInput([new("NoSuchRule", true)]))
            .Refused(HttpStatusCode.NotFound, "rule-not-found");
    }

    [Fact]
    [Covers("PUT", "/api/seating/placement-rules/{rule}/settings")]
    public async Task An_organiser_changes_a_rules_settings()
    {
        using var body = new StringContent("{\"weightLimit\":3.5}", Encoding.UTF8, "application/json");
        using var response = await app.Organiser.PutAsync(new Uri("/api/seating/placement-rules/NewcomersOffHeavyGames/settings", UriKind.Relative), body, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var view = await Api.Ok<PlacementRulesView>(app.Organiser.Get("/api/seating/placement-rules"));
        Assert.Contains("3.5", view.Rules.Single(r => r.Name == "NewcomersOffHeavyGames").Settings, StringComparison.Ordinal);

        using var bad = new StringContent("{\"weightLimit\":\"heavy\"}", Encoding.UTF8, "application/json");
        await Task.FromResult(app.Organiser.PutAsync(new Uri("/api/seating/placement-rules/NewcomersOffHeavyGames/settings", UriKind.Relative), bad, TestContext.Current.CancellationToken))
            .Unwrap().Refused(HttpStatusCode.BadRequest, "settings-invalid");
    }

    [Fact]
    [Covers("GET", "/api/seating/placement-rules/KeepApart/pairs")]
    [Covers("POST", "/api/seating/placement-rules/KeepApart/pairs")]
    [Covers("DELETE", "/api/seating/placement-rules/KeepApart/pairs/{pairId:guid}")]
    public async Task An_organiser_keeps_two_people_apart_and_no_one_else_sees_it()
    {
        var gus = app.NameOnly["Gus"].Value;
        var added = await app.Organiser.Post("/api/seating/placement-rules/KeepApart/pairs?includePairs=true", new KeepApartPairInput(app.Ellis.Value, gus)).Ok<PlacementRulesView>();
        var pair = Assert.Single(added.Pairs!, p => p.PersonA.Id == app.Ellis.Value && p.PersonB.Id == gus);

        // 409 when it exists or names one person twice (contract).
        await app.Organiser.Post("/api/seating/placement-rules/KeepApart/pairs", new KeepApartPairInput(app.Ellis.Value, gus)).Refused(HttpStatusCode.Conflict, "pair-exists");
        await app.Organiser.Post("/api/seating/placement-rules/KeepApart/pairs", new KeepApartPairInput(gus, gus)).Refused(HttpStatusCode.Conflict, "same-person");

        var listed = await app.Organiser.Get("/api/seating/placement-rules/KeepApart/pairs?includePairs=true").Ok<PlacementRulesView>();
        Assert.Contains(listed.Pairs!, p => p.Id == pair.Id);

        // Keep-apart pairs are for organisers only: members, hosts and anyone else are refused, and never told who.
        foreach (var who in new[] { app.Member, app.Host, app.Anonymous })
        {
            await who.Get("/api/seating/placement-rules/KeepApart/pairs").Forbidden();
            await who.Get("/api/seating/placement-rules").Forbidden();
            await who.Post("/api/seating/placement-rules/KeepApart/pairs", new KeepApartPairInput(app.Dana.Value, gus)).Forbidden();
            await who.Delete($"/api/seating/placement-rules/KeepApart/pairs/{pair.Id}").Forbidden();
        }

        var removed = await app.Organiser.Delete($"/api/seating/placement-rules/KeepApart/pairs/{pair.Id}?includePairs=true").Ok<PlacementRulesView>();
        Assert.DoesNotContain(removed.Pairs!, p => p.Id == pair.Id);
        await app.Organiser.Delete($"/api/seating/placement-rules/KeepApart/pairs/{pair.Id}").Refused(HttpStatusCode.NotFound, "pair-not-found");
    }

    /// <summary>#45: the pairs, the people and the newcomers are left out unless asked for, never given as none.</summary>
    [Fact]
    public async Task The_pairs_the_people_and_the_newcomers_are_given_only_when_asked_for()
    {
        string[] parts = ["pairs", "people", "newcomers"];
        void Gives(JsonElement answer, params string[] given)
        {
            Assert.True(answer.GetProperty("rules").GetArrayLength() > 0);
            Assert.Equal(given, parts.Where(p => answer.TryGetProperty(p, out _)));
        }

        foreach (var path in new[] { "/api/seating/placement-rules", $"{N}/seating/placement-rules", $"{N}/policies" })
        {
            Gives(await app.Organiser.Get(path).Ok(), []);
            Gives(await app.Organiser.Get($"{path}?includePairs=true").Ok(), "pairs");
            Gives(await app.Organiser.Get($"{path}?includePeople=true").Ok(), "people");
            Gives(await app.Organiser.Get($"{path}?includeNewcomers=true").Ok(), "newcomers");
            Gives(await app.Organiser.Get($"{path}?includePairs=true&includePeople=true&includeNewcomers=true").Ok(), parts);
            Gives(await app.Organiser.Get($"{path}?includePairs=false").Ok(), []);
        }

        // A change answers the same way. The pairs' own address always gives them.
        var policies = await app.Organiser.Get($"{N}/policies").Ok<PlacementRulesView>();
        var same = new PlacementRulesInput([.. policies.Rules.Select(r => new PlacementRuleChoice(r.Name, r.On))]);
        Gives(await app.Organiser.Put($"{N}/policies", same).Ok(), []);
        Gives(await app.Organiser.Put($"{N}/policies?includePeople=true", same).Ok(), "people");
        Gives(await app.Organiser.Get("/api/seating/placement-rules/KeepApart/pairs?includePairs=true").Ok(), "pairs");
        Gives(await app.Organiser.Get("/api/seating/placement-rules/KeepApart/pairs").Ok(), []);
    }

    [Fact]
    [Covers("GET", "/api/game-nights/{id:guid}/seating/placement-rules")]
    [Covers("PUT", "/api/game-nights/{id:guid}/seating/placement-rules")]
    [Covers("DELETE", "/api/game-nights/{id:guid}/seating/placement-rules")]
    [Covers("GET", "/api/game-nights/{id:guid}/policies")]
    [Covers("PUT", "/api/game-nights/{id:guid}/policies")]
    public async Task An_organiser_overrides_one_nights_rules_and_returns_it_to_the_clubs()
    {
        var night = await app.Organiser.Get($"{N}/seating/placement-rules").Ok<PlacementRulesView>();
        Assert.Equal(app.Night.Value, night.GameNightId);

        var own = await app.Organiser.Put($"{N}/seating/placement-rules", new PlacementRulesInput([new("NeedsATeachAtTeachingTables", true)])).Ok<PlacementRulesView>();
        Assert.True(own.Rules.Single(r => r.Name == "NeedsATeachAtTeachingTables").On);

        var policies = await app.Organiser.Get($"{N}/policies").Ok<PlacementRulesView>();
        Assert.Equal("night", policies.Scope);
        Assert.Equal(app.Night.Value, policies.ScopeId);
        var date = (await app.Organiser.Get("/api/game-nights/current").Ok<GameKnights.Api.Client.Screens.CurrentNightView>()).Date;
        Assert.Equal((date, null), (policies.NightDate, policies.SeriesName));
        Assert.True(policies.Rules.Single(r => r.Name == "NeedsATeachAtTeachingTables").On);
        var set = await app.Organiser.Put($"{N}/policies", new PlacementRulesInput([new("KeepApart", true)])).Ok<PlacementRulesView>();
        Assert.True(set.Rules.Single(r => r.Name == "KeepApart").On);

        await app.Organiser.Delete($"{N}/seating/placement-rules").Ok<PlacementRulesView>();

        foreach (var who in new[] { app.Member, app.Host, app.Anonymous })
        {
            await who.Get($"{N}/seating/placement-rules").Forbidden();
            await who.Put($"{N}/seating/placement-rules", new PlacementRulesInput([])).Forbidden();
            await who.Delete($"{N}/seating/placement-rules").Forbidden();
            await who.Get($"{N}/policies").Forbidden();
            await who.Put($"{N}/policies", new PlacementRulesInput([])).Forbidden();
        }

        await app.Organiser.Get($"/api/game-nights/{Guid.NewGuid()}/policies").Refused(HttpStatusCode.NotFound, "night-not-found");
    }

    [Fact]
    [Covers("PUT", "/api/members/{personId:guid}/new")]
    public async Task An_organiser_marks_someone_new_and_unmarks_them()
    {
        var indy = app.NameOnly["Indy"].Value;
        var marked = await app.Organiser.Put($"/api/members/{indy}/new?includeNewcomers=true", new NewcomerInput(true)).Ok<PlacementRulesView>();
        Assert.Contains(marked.Newcomers!, p => p.Id == indy && p.Name == "Indy");
        var unmarked = await app.Organiser.Put($"/api/members/{indy}/new?includeNewcomers=true", new NewcomerInput(false)).Ok<PlacementRulesView>();
        Assert.DoesNotContain(unmarked.Newcomers!, p => p.Id == indy);

        await app.Member.Put($"/api/members/{indy}/new", new NewcomerInput(true)).Forbidden();
        await app.Anonymous.Put($"/api/members/{indy}/new", new NewcomerInput(true)).Forbidden();
    }

    [Fact]
    [Covers("GET", "/api/selection/strategies")]
    public async Task Organisers_see_the_table_building_strategies()
    {
        var list = await app.Organiser.Get("/api/selection/strategies").Ok();
        Assert.Contains(list.EnumerateArray(), s => s.GetProperty("name").GetString() == "Democracy" && s.GetProperty("built").GetBoolean());

        // A mode gives its phases, in order, each with its purpose (#115); no other strategy has any.
        var mode = list.EnumerateArray().Single(s => s.GetProperty("name").GetString() == "Democracy");
        Assert.Equal([("HostCall", "HostCall"), ("Voting", "Voting")],
            mode.GetProperty("modePhases").EnumerateArray().Select(p => (p.GetProperty("kind").GetString(), p.GetProperty("purpose").GetString())));
        Assert.Equal(["Host call", "Voting"], mode.GetProperty("phases").EnumerateArray().Select(p => p.GetString()));
        Assert.All(list.EnumerateArray().Where(s => s.GetProperty("stage").GetString() != "Mode"),
            s => Assert.True(!s.TryGetProperty("modePhases", out var none) || none.ValueKind == System.Text.Json.JsonValueKind.Null));

        // The club defaults answer, which Series and Club settings read, gives the same phases for the mode, and none for a table building strategy.
        var defaults = await app.Organiser.Get("/api/club/defaults").Ok();
        var offered = defaults.GetProperty("selectionModes").EnumerateArray().Single(m => m.GetProperty("name").GetString() == "Democracy");
        Assert.Equal(mode.GetProperty("modePhases").GetRawText(), offered.GetProperty("modePhases").GetRawText());
        Assert.All(defaults.GetProperty("tableBuildingStrategies").EnumerateArray(),
            s => Assert.True(!s.TryGetProperty("modePhases", out var none) || none.ValueKind == System.Text.Json.JsonValueKind.Null));

        // Democracy's host selection is shown as "Open host call", and nothing offers to host or volunteers (T199, T219, NM-12).
        Assert.Contains(list.EnumerateArray(), s => s.GetProperty("name").GetString() == "Volunteer" && s.GetProperty("displayName").GetString() == "Open host call");
        Assert.All(list.EnumerateArray(), s =>
        {
            var words = s.GetProperty("displayName").GetString() + " " + s.GetProperty("howItWorks").GetString();
            Assert.DoesNotContain("offer to host", words, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("volunteer", words, StringComparison.OrdinalIgnoreCase);
        });
        await app.Member.Get("/api/selection/strategies").Forbidden();
        await app.Anonymous.Get("/api/selection/strategies").Forbidden();
    }
}
