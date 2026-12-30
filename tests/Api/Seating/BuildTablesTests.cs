using System.Net;
using GameKnights.Api.Client.Screens;
using GameKnights.Seating.Contracts;
using GameKnights.Selection.Contracts;

namespace GameKnights.Tests.Api.Seating;

/// <summary>
/// Build tables over HTTP (contracts/http-api.md, Organisers: seating, publish, overrides; FR-021 to FR-026, T208,
/// T254, T280): who may read and change the draft, each change's answer and its documented refusals.
/// </summary>
public sealed class BuildTablesAccessTests(ApiApp app) : IClassFixture<ApiApp>
{
    private string N => $"/api/game-nights/{app.Night.Value}";

    [Fact]
    [Covers("GET", "/api/seating/current")]
    public async Task The_current_nights_seating_is_for_organisers_only()
    {
        var view = await app.Organiser.Get("/api/seating/current").Ok<SeatingView>();
        Assert.Equal(app.Night.Value, view.GameNightId);
        Assert.Equal("Sample Board Game Club", view.ClubName);
        Assert.False(view.Published);
        Assert.Equal(6, view.Build.Games.Count);
        Assert.Contains(view.Build.Strategies, s => s.Name == "ByHand");

        await app.Member.Get("/api/seating/current").Forbidden("organisers-only");
        await app.Host.Get("/api/seating/current").Forbidden("organisers-only");
        await app.Anonymous.Get("/api/seating/current").Forbidden();
    }

    [Fact]
    [Covers("GET", "/api/game-nights/{id:guid}/seating/draft")]
    [Covers("GET", "/api/game-nights/{id:guid}/seating/voters")]
    [Covers("GET", "/api/game-nights/{id:guid}/seating/analyses")]
    [Covers("GET", "/api/game-nights/{id:guid}/seating/builds")]
    public async Task The_nights_draft_voters_analyses_and_history_are_for_organisers_only()
    {
        var draft = await app.Organiser.Get($"{N}/seating/draft").Ok<SeatingView>();
        Assert.Equal(app.Night.Value, draft.GameNightId);
        Assert.NotNull(draft.TablesLink);

        // Points and Voters by game: the organiser sees each game's points and who voted for it (FR-022).
        var voters = await app.Organiser.Get($"{N}/seating/voters").Ok<BuildTablesView>();
        var catan = voters.Games.Single(g => g.GameName.StartsWith("CATAN", StringComparison.OrdinalIgnoreCase));
        Assert.True(catan.Points > 0);
        Assert.Equal("Casey Host", catan.Host.Name);

        var analyses = await app.Organiser.Get($"{N}/seating/analyses").Ok<TableAnalysesView>();
        Assert.Equal(app.Night.Value, analyses.GameNightId);
        Assert.NotEmpty(analyses.Drafts);

        await app.Organiser.Get($"{N}/seating/builds").Ok<List<TablesBuildView>>();

        foreach (var path in new[] { "draft", "voters", "analyses", "builds" })
        {
            await app.Member.Get($"{N}/seating/{path}").Forbidden("organisers-only");
            await app.Host.Get($"{N}/seating/{path}").Forbidden("organisers-only");
            await app.Anonymous.Get($"{N}/seating/{path}").Forbidden();
        }
    }

    [Fact]
    public async Task A_night_that_does_not_exist_is_not_found()
    {
        var missing = $"/api/game-nights/{Guid.NewGuid()}";
        await app.Organiser.Get($"{missing}/seating/draft").Refused(HttpStatusCode.NotFound, "night-not-found");
        await app.Organiser.Put($"{missing}/seating/games-that-run", new { offerIds = Array.Empty<Guid>() })
            .Refused(HttpStatusCode.NotFound, "night-not-found");
    }

    public static TheoryData<string, string> Changes => new()
    {
        { "PUT", "seating/games-that-run" },
        { "POST", "seating/build" },
        { "POST", "seating/proposals" },
        { "PUT", "seating/games-to-run" },
        { "PUT", "seating/points" },
        { "POST", "seating/tables" },
        { "DELETE", "seating/tables/1" },
        { "PUT", "seating/tables/1/game" },
        { "POST", "seating/tables/1/first-choices" },
        { "PUT", "seating/draft" },
        { "PUT", "seating/draft/tables/1" },
        { "POST", "seating/publish" },
        { "POST", $"seating/proposals/{Guid.Empty}/adopt" },
        { "POST", $"seating/builds/{Guid.Empty}/restore" },
    };

    [Theory]
    [MemberData(nameof(Changes))]
    public async Task Only_organisers_change_the_draft(string method, string path)
    {
        var body = new { offerIds = Array.Empty<Guid>(), strategy = "ByHand", count = 2, offerId = Guid.Empty, personId = app.Dana.Value, tableNo = 1, hostId = app.Casey.Value, minPlayers = 2, maxPlayers = 4 };
        foreach (var who in new[] { app.Member, app.Host, app.Anonymous })
        {
            var call = method switch
            {
                "PUT" => who.Put($"{N}/{path}", body),
                "POST" => who.Post($"{N}/{path}", body),
                _ => who.Delete($"{N}/{path}"),
            };
            await call.Forbidden();
        }

        // Nothing changed.
        var draft = await app.Organiser.Get($"{N}/seating/draft").Ok<SeatingView>();
        Assert.False(draft.Published);
        Assert.DoesNotContain(draft.Tables.SelectMany(t => t.Seats), s => s.Id == app.Dana.Value);
    }

    [Fact]
    public async Task Only_organisers_sign_people_up_or_change_their_ballots()
    {
        var harper = app.NameOnly["Harper"].Value;
        foreach (var who in new[] { app.Member, app.Host, app.Anonymous })
        {
            await who.Put($"{N}/registrations/{harper}", new { registered = false }).Forbidden();
            await who.Put($"{N}/ballots/{harper}", new BallotInput([], [], [])).Forbidden();
        }
    }
}

/// <summary>Building a night's tables from start to publish, on its own club so the changes are free to make.</summary>
public sealed class BuildTablesJourneyTests(ApiApp app) : IClassFixture<ApiApp>
{
    private string N => $"/api/game-nights/{app.Night.Value}";

    private async Task<OfferPointsView> Offer(string game) =>
        (await app.Organiser.Get($"{N}/seating/voters").Ok<BuildTablesView>()).Games
        .Single(g => g.GameName.StartsWith(game, StringComparison.OrdinalIgnoreCase));

    private static SeatingTableView Table(SeatingView v, string game) =>
        v.Tables.Single(t => t.GameName.StartsWith(game, StringComparison.OrdinalIgnoreCase));

    [Fact]
    [Covers("PUT", "/api/game-nights/{id:guid}/seating/games-that-run")]
    [Covers("POST", "/api/game-nights/{id:guid}/seating/tables")]
    [Covers("DELETE", "/api/game-nights/{id:guid}/seating/tables/{tableNo:int}")]
    [Covers("PUT", "/api/game-nights/{id:guid}/seating/tables/{tableNo:int}/game")]
    [Covers("POST", "/api/game-nights/{id:guid}/seating/tables/{tableNo:int}/first-choices")]
    [Covers("PUT", "/api/game-nights/{id:guid}/seating/draft")]
    [Covers("PUT", "/api/game-nights/{id:guid}/seating/draft/tables/{tableNo:int}")]
    public async Task An_organiser_builds_tables_by_hand()
    {
        var catan = await Offer("CATAN");
        var splendor = await Offer("Splendor");
        var pandemic = await Offer("Pandemic");
        var wingspan = await Offer("Wingspan");
        var azul = await Offer("Azul");

        // The games that run: one table each, its host seated (FR-021).
        var run = await app.Organiser.Put($"{N}/seating/games-that-run", new { offerIds = new[] { catan.OfferId, pandemic.OfferId } }).Ok<SeatingView>();
        Assert.Equal(2, run.Tables.Count);
        Assert.Contains(Table(run, "CATAN").Seats, s => s.Id == app.Casey.Value);
        Assert.Contains(Table(run, "Pandemic").Seats, s => s.Id == app.Blair.Value);

        // A host runs one game (409 one-game-per-host).
        await app.Organiser.Put($"{N}/seating/games-that-run", new { offerIds = new[] { catan.OfferId, splendor.OfferId } })
            .Refused(HttpStatusCode.Conflict, "one-game-per-host");

        // Add a table, then a second for the same host is refused; change its game, then drop it.
        var added = await app.Organiser.Post($"{N}/seating/tables", new { offerId = wingspan.OfferId }).Ok<SeatingView>();
        var wingspanTable = Table(added, "Wingspan").TableNo;
        await app.Organiser.Post($"{N}/seating/tables", new { offerId = azul.OfferId }).Refused(HttpStatusCode.Conflict, "one-game-per-host");
        var swapped = await app.Organiser.Put($"{N}/seating/tables/{wingspanTable}/game", new { offerId = azul.OfferId }).Ok<SeatingView>();
        Assert.Equal(wingspanTable, Table(swapped, "Azul").TableNo);
        var dropped = await app.Organiser.Delete($"{N}/seating/tables/{wingspanTable}").Ok<SeatingView>();
        Assert.Equal(2, dropped.Tables.Count);

        // Seat all 1st choices: Dana and Harper put CATAN first (404 table-not-found for no such table).
        var catanTable = Table(dropped, "CATAN").TableNo;
        var firsts = await app.Organiser.Post($"{N}/seating/tables/{catanTable}/first-choices").Ok<SeatingView>();
        var catanSeats = Table(firsts, "CATAN").Seats.Select(s => s.Id).ToList();
        Assert.Contains(app.Dana.Value, catanSeats);
        Assert.Contains(app.NameOnly["Harper"].Value, catanSeats);
        await app.Organiser.Post($"{N}/seating/tables/99/first-choices").Refused(HttpStatusCode.NotFound, "table-not-found");

        // Move someone, then unseat them.
        var pandemicTable = Table(firsts, "Pandemic").TableNo;
        var moved = await app.Organiser.Put($"{N}/seating/draft", new { personId = app.Dana.Value, tableNo = pandemicTable }).Ok<SeatingView>();
        Assert.Contains(Table(moved, "Pandemic").Seats, s => s.Id == app.Dana.Value);
        var unseated = await app.Organiser.Put($"{N}/seating/draft", new { personId = app.Dana.Value, tableNo = (int?)null }).Ok<SeatingView>();
        Assert.Contains(unseated.Unseated, p => p.Id == app.Dana.Value);

        // A latecomer who has not signed up is signed up as they are seated (T208).
        var jo = app.NameOnly["Jo"].Value;
        var late = await app.Organiser.Put($"{N}/seating/draft", new { personId = jo, tableNo = pandemicTable }).Ok<SeatingView>();
        Assert.Contains(Table(late, "Pandemic").Seats, s => s.Id == jo);

        // One table's host and player range; a range that makes no sense is refused.
        var set = await app.Organiser.Put($"{N}/seating/draft/tables/{catanTable}", new { hostId = app.Casey.Value, minPlayers = 3, maxPlayers = 4 }).Ok<SeatingView>();
        Assert.Equal((3, 4), (Table(set, "CATAN").MinPlayers, Table(set, "CATAN").MaxPlayers));
        await app.Organiser.Put($"{N}/seating/draft/tables/{catanTable}", new { hostId = app.Casey.Value, minPlayers = 5, maxPlayers = 2 })
            .Refused(HttpStatusCode.BadRequest, "players-invalid");

        // With no host given, the host stays.
        var kept = await app.Organiser.Put($"{N}/seating/draft/tables/{catanTable}", new { minPlayers = 2, maxPlayers = 5 }).Ok<SeatingView>();
        Assert.Equal((app.Casey.Value, 2, 5), (Table(kept, "CATAN").Host.Id, Table(kept, "CATAN").MinPlayers, Table(kept, "CATAN").MaxPlayers));
        Assert.Equal(Table(set, "CATAN").Seats.Select(s => s.Id), Table(kept, "CATAN").Seats.Select(s => s.Id));
        await app.Organiser.Put($"{N}/seating/draft/tables/99", new { minPlayers = 2, maxPlayers = 5 }).Refused(HttpStatusCode.NotFound, "table-not-found");
    }
}

/// <summary>Running strategies on a night with no tables yet: the first build is taken, later ones are proposals (T208, T254, T280).</summary>
public sealed class BuildTablesStrategiesTests(ApiApp app) : IClassFixture<ApiApp>
{
    private string N => $"/api/game-nights/{app.Night.Value}";

    [Fact]
    [Covers("POST", "/api/game-nights/{id:guid}/seating/build")]
    [Covers("POST", "/api/game-nights/{id:guid}/seating/proposals")]
    [Covers("POST", "/api/game-nights/{id:guid}/seating/proposals/{pid:guid}/adopt")]
    [Covers("POST", "/api/game-nights/{id:guid}/seating/builds/{bid:guid}/restore")]
    [Covers("PUT", "/api/game-nights/{id:guid}/seating/games-to-run")]
    [Covers("PUT", "/api/game-nights/{id:guid}/seating/points")]
    public async Task An_organiser_runs_strategies_keeps_proposals_and_restores_a_build()
    {
        // Points for this night only, then back to the club's (FR-021a).
        var points = await app.Organiser.Put($"{N}/seating/points", new { perRank = new[] { 5m, 3m, 1m }, ok = 0.5m }).Ok<SeatingView>();
        Assert.True(points.Build.NightPoints);
        Assert.Equal(5m, points.Build.Points.First);
        var back = await app.Organiser.Put($"{N}/seating/points", new { }).Ok<SeatingView>();
        Assert.False(back.Build.NightPoints);

        // How many games run: set, then cleared for the strategy to propose.
        var three = await app.Organiser.Put($"{N}/seating/games-to-run", new { count = 3 }).Ok<SeatingView>();
        Assert.Equal(3, three.Build.GamesToRun);
        await app.Organiser.Put($"{N}/seating/games-to-run", new { count = 0 }).Refused(HttpStatusCode.BadRequest, "games-to-run-invalid");
        var cleared = await app.Organiser.Put($"{N}/seating/games-to-run", new { count = (int?)null }).Ok<SeatingView>();
        Assert.Null(cleared.Build.GamesToRun);

        // Build with a strategy: its draft is taken (T208, T254).
        var built = await app.Organiser.Post($"{N}/seating/build", new { strategy = "Borda" }).Ok<SeatingView>();
        Assert.NotEmpty(built.Tables);
        Assert.Equal("Borda", built.Board!.Method);
        await app.Organiser.Post($"{N}/seating/build", new { strategy = "NoSuchMethod" }).Refused(HttpStatusCode.BadRequest, "strategy-unavailable");

        // A proposal from another strategy is kept beside the draft, then adopted.
        var proposed = await app.Organiser.Post($"{N}/seating/proposals", new { strategy = "Stv", gamesToRun = 2 }).Ok<SeatingView>();
        var proposal = Assert.Single(proposed.Build.Proposals!, p => p.Strategy == "STV");
        Assert.Equal(2, proposal.Tables.Count);
        var adopted = await app.Organiser.Post($"{N}/seating/proposals/{proposal.Id}/adopt").Ok<SeatingView>();
        Assert.Equal(proposal.Id, adopted.Board!.FromProposal);
        Assert.Equal(2, adopted.Tables.Count);
        await app.Organiser.Post($"{N}/seating/proposals/{Guid.NewGuid()}/adopt").Refused(HttpStatusCode.NotFound, "proposal-not-found");

        // History: every build, newest first; restoring the Borda one brings its tables back (T280).
        var builds = await app.Organiser.Get($"{N}/seating/builds").Ok<List<TablesBuildView>>();
        Assert.True(builds.Count >= 2);
        Assert.Equal(builds.OrderByDescending(b => b.At).Select(b => b.Id), builds.Select(b => b.Id));
        var borda = builds.Last();
        var restored = await app.Organiser.Post($"{N}/seating/builds/{borda.Id}/restore").Ok<SeatingView>();
        Assert.Equal(borda.Tables, restored.Tables.Count);
        await app.Organiser.Post($"{N}/seating/builds/{Guid.NewGuid()}/restore").Refused(HttpStatusCode.NotFound, "build-not-found");
    }
}

/// <summary>A second build never replaces the night's tables; it is kept as a proposal to compare (T208, row M55).</summary>
public sealed class RebuildTests(ApiApp app) : IClassFixture<ApiApp>
{
    private string N => $"/api/game-nights/{app.Night.Value}";

    [Fact]
    [Covers("POST", "/api/game-nights/{id:guid}/seating/build")]
    public async Task A_second_build_is_kept_as_a_proposal()
    {
        var first = await app.Organiser.Post($"{N}/seating/build", new { strategy = "Borda" }).Ok<SeatingView>();
        Assert.Equal("Borda", first.Board!.Method);
        var tables = first.Tables.Select(t => (t.TableNo, t.GameName, Seats: string.Join(",", t.Seats.Select(s => s.Id)))).ToList();

        var second = await app.Organiser.Post($"{N}/seating/build", new { strategy = "Stv", gamesToRun = 2 }).Ok<SeatingView>();
        Assert.Equal(tables, second.Tables.Select(t => (t.TableNo, t.GameName, Seats: string.Join(",", t.Seats.Select(s => s.Id)))).ToList());
        Assert.Single(second.Build.Proposals!, p => p.Strategy == "STV");
    }
}

/// <summary>A game with no weight on Build tables (FR-012d, T232): the weight policy doesn't apply to it, and Checks says so.</summary>
public sealed class NoWeightHintTests(ApiApp app) : IClassFixture<ApiApp>
{
    private string N => $"/api/game-nights/{app.Night.Value}";

    [Fact]
    [Covers("GET", "/api/game-nights/{id:guid}/seating/draft")]
    public async Task A_table_whose_game_has_no_weight_gets_a_no_weight_hint_while_the_weight_policy_is_on()
    {
        // A game not on BGG, given no weight, nominated for a member and run at a table.
        var frankie = app.NameOnly["Frankie"].Value;
        await app.Organiser.Post($"{N}/nominations/for/{frankie}", new { preferred = false, notOnBgg = new { name = "Kitchen Table Quest", minPlayers = 2, maxPlayers = 5, playingTimeMinutes = 60 } }).Ok();
        var offer = (await app.Organiser.Get($"{N}/seating/voters").Ok<BuildTablesView>()).Games.Single(g => g.GameName == "Kitchen Table Quest");
        await app.Organiser.Put($"{N}/seating/games-that-run", new { offerIds = new[] { offer.OfferId } }).Ok<SeatingView>();

        // No weight policy on: no hint.
        await app.Organiser.Put($"{N}/seating/placement-rules", new PlacementRulesInput([new("NewcomersOffHeavyGames", false)])).Ok();
        var off = await app.Organiser.Get($"{N}/seating/draft").Ok<SeatingView>();
        Assert.DoesNotContain(off.Board!.Suggestions, s => s.Kind == "NoWeight");

        // Newcomers off heavy games on for the night: the table is hinted, as a suggestion, not a problem.
        await app.Organiser.Put($"{N}/seating/placement-rules", new PlacementRulesInput([new("NewcomersOffHeavyGames", true)])).Ok();
        var on = await app.Organiser.Get($"{N}/seating/draft").Ok<SeatingView>();
        var table = on.Tables.Single(t => t.GameName.StartsWith("Kitchen Table Quest", StringComparison.Ordinal)).TableNo;
        var hint = Assert.Single(on.Board!.Suggestions, s => s.Kind == "NoWeight");
        Assert.Equal(table, hint.TableNo);
        Assert.Contains("no weight", hint.Text, StringComparison.Ordinal);
        Assert.Null(hint.FixPerson);
        Assert.DoesNotContain(on.Board.Problems, p => p.Kind == "NoWeight");
    }
}

/// <summary>Publishing a night's tables (FR-025): the review, then members see first names only.</summary>
public sealed class PublishTablesTests(ApiApp app) : IClassFixture<ApiApp>
{
    private string N => $"/api/game-nights/{app.Night.Value}";

    [Fact]
    [Covers("POST", "/api/game-nights/{id:guid}/seating/publish")]
    public async Task Publishing_tells_who_is_seated_and_again_is_not_the_first()
    {
        await app.Organiser.Post($"{N}/seating/build", new { strategy = "Borda" }).Ok<SeatingView>();

        var first = await app.Organiser.Post($"{N}/seating/publish").Ok<PublishView>();
        Assert.True(first.First);
        Assert.NotEmpty(first.Told);

        var draft = await app.Organiser.Get($"{N}/seating/draft").Ok<SeatingView>();
        Assert.True(draft.Published);
        Assert.False(draft.HasUnpublishedChanges);
        Assert.NotNull(draft.PublishedAt);
        // What members see: game, and each person by their "Your name" (rules.md, Your name; #42).
        Assert.All(draft.Preview, t => Assert.All(t.Names, n => Assert.False(string.IsNullOrWhiteSpace(n) || n == "?")));

        var again = await app.Organiser.Post($"{N}/seating/publish").Ok<PublishView>();
        Assert.False(again.First);
    }
}

/// <summary>The tables export (FR-030, T075) with each game's teaching choice and tutorial link (T151, T166).</summary>
public sealed class TablesExportTests(ApiApp app) : IClassFixture<ApiApp>
{
    private string N => $"/api/game-nights/{app.Night.Value}";

    [Fact]
    [Covers("GET", "/api/game-nights/{id:guid}/exports/tables.csv")]
    public async Task The_tables_export_gives_each_games_teaching_choice_and_tutorial_link()
    {
        // The host sets CATAN's teaching choice and tutorial link (FR-012a, FR-012b), then the tables are published.
        var mine = (await app.Host.Get($"{N}/host-call").Ok<HostCallView>()).Mine.Single(m => m.Game.Name.StartsWith("CATAN", StringComparison.OrdinalIgnoreCase));
        await app.Host.Put($"{N}/nominations/{mine.NominationId}/teaching", new { teaching = "WillingToTeach" }).Ok<HostCallView>();
        await app.Host.Put($"{N}/nominations/{mine.NominationId}/tutorial", new { tutorialLink = "https://example.test/catan" }).Ok<HostCallView>();
        await app.Organiser.Post($"{N}/seating/build", new { strategy = "Borda" }).Ok<SeatingView>();
        await app.Organiser.Post($"{N}/seating/publish").Ok<PublishView>();

        using var csv = await app.Organiser.Get($"/api/game-nights/{app.Night.Value}/exports/tables.csv");
        Assert.Equal(HttpStatusCode.OK, csv.StatusCode);
        var lines = (await csv.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).TrimStart('\uFEFF').Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal("Table,Game,Host,Player,Role,Teaching,Tutorial link", lines[0]);
        var catanHost = Assert.Single(lines, l => l.Contains(",CATAN", StringComparison.OrdinalIgnoreCase) && l.Contains(",Host,", StringComparison.Ordinal));
        Assert.EndsWith(",Willing to teach,https://example.test/catan", catanHost, StringComparison.Ordinal);
        Assert.All(lines.Skip(1).Where(l => !l.Contains("CATAN", StringComparison.OrdinalIgnoreCase)),
            l => Assert.Matches(",(Watch a video|Willing to teach|Must watch a video),[^,]*$", l));
    }
}

/// <summary>Organiser overrides (contracts "Proxy / override"): sign someone up or out, and set their ballot.</summary>
public sealed class OrganiserOverrideTests(ApiApp app) : IClassFixture<ApiApp>
{
    private string N => $"/api/game-nights/{app.Night.Value}";

    [Fact]
    [Covers("PUT", "/api/game-nights/{id:guid}/registrations/{personId:guid}")]
    [Covers("PUT", "/api/game-nights/{id:guid}/ballots/{personId:guid}")]
    public async Task An_organiser_signs_someone_up_and_sets_their_ballot()
    {
        var indy = app.NameOnly["Indy"].Value;
        await app.Organiser.Put($"{N}/registrations/{indy}", new { registered = true }).Ok();
        var catan = await app.GameAsync("CATAN");

        var ballot = await app.Organiser.Put($"{N}/ballots/{indy}", new BallotInput([catan], [], [])).Ok<BallotView>();
        Assert.Equal(indy, ballot.PersonId);
        Assert.Equal([catan], ballot.Ranks);

        await app.Organiser.Put($"{N}/registrations/{indy}", new { registered = false }).Ok();
        await app.Organiser.Put($"{N}/registrations/{Guid.NewGuid()}", new { registered = true }).Refused(HttpStatusCode.NotFound, "person-not-found");
    }
}
