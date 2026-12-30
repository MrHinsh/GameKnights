using System.Globalization;
using System.Net;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using GameKnights.Api.Client.Screens;
using GameKnights.Api.Screens;
using GameKnights.GameNights.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.Tests.Api.Club;

/// <summary>
/// Export and import with a format version (FR-052a, FR-053a, T257): the export is a versioned file stamped in UTC and
/// named to the second; it imports into another club as it is, a file from before versions (no formatVersion) still
/// imports, and a newer format than the site reads is refused before anything is added.
/// </summary>
public sealed class ClubImportTests(ApiApp app) : IClassFixture<ApiApp>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    [Covers("POST", "/api/import")]
    public async Task An_export_imports_into_another_club_and_an_older_file_still_imports()
    {
        string json;
        using (var file = await app.SystemAdmin.Get("/api/admin/export/club.json"))
        {
            Assert.Equal(HttpStatusCode.OK, file.StatusCode);
            Assert.Matches(@"^sample-board-game-club-\d{4}-\d{2}-\d{2}-\d{6}Z\.json$", file.Content.Headers.ContentDisposition?.FileNameStar ?? file.Content.Headers.ContentDisposition?.FileName?.Trim('"'));
            json = await file.Content.ReadAsStringAsync(Ct);
        }

        var exported = JsonNode.Parse(json)!.AsObject();
        Assert.Equal(4, (int)exported["formatVersion"]!);
        Assert.True(DateTimeOffset.TryParse((string)exported["exportedAt"]!, out var at) && at.Offset == TimeSpan.Zero);

        // Another club (its own sample club) takes the export: a dry run first, then the import.
        await using var target = new ApiApp();
        await target.InitializeAsync();
        var body = JsonSerializer.Deserialize<JsonElement>(json);
        var checkedFirst = await target.SystemAdmin.Post("/api/import?dryRun=true", body).Ok<ImportSummaryView>();
        var imported = await target.SystemAdmin.Post("/api/import", body).Ok<ImportSummaryView>();
        Assert.NotNull(checkedFirst);
        Assert.NotNull(imported);
        await target.SystemAdmin.Get("/api/import/last").Ok();

        // A file written before formats were (no formatVersion, no exportedAt) is read as format 1.
        var older = exported.DeepClone().AsObject();
        older.Remove("formatVersion");
        older.Remove("exportedAt");
        await target.SystemAdmin.Post("/api/import?dryRun=true", JsonSerializer.Deserialize<JsonElement>(older.ToJsonString())).Ok<ImportSummaryView>();

        // A newer format than this site reads is refused, and nothing is added.
        var newer = exported.DeepClone().AsObject();
        newer["formatVersion"] = 99;
        await target.SystemAdmin.Post("/api/import", JsonSerializer.Deserialize<JsonElement>(newer.ToJsonString()))
            .Refused(HttpStatusCode.BadRequest, "file-format-unsupported");
    }

    /// <summary>The file carries how the club presents its nights and whether people may choose (#113); an import changes no club setting, these two included.</summary>
    [Fact]
    [Covers("POST", "/api/import")]
    public async Task The_clubs_night_presentation_is_in_the_file_and_an_import_leaves_the_clubs_own()
    {
        await using var source = new ApiApp();
        await source.InitializeAsync();
        var changed = JsonNode.Parse((await source.Organiser.Get("/api/club/defaults").Ok()).GetRawText())!.AsObject();
        changed["nightPresentation"] = "guided";
        changed["offerNightPresentationChoice"] = false;
        await source.Organiser.Put("/api/club/defaults", JsonSerializer.Deserialize<JsonElement>(changed.ToJsonString())).Ok();

        using var file = await source.SystemAdmin.Get("/api/admin/export/club.json");
        var exported = JsonSerializer.Deserialize<JsonElement>(await file.Content.ReadAsStringAsync(Ct));
        Assert.Equal("guided", exported.GetProperty("club").GetProperty("nightPresentation").GetString());
        Assert.False(exported.GetProperty("club").GetProperty("offerNightPresentationChoice").GetBoolean());

        await using var target = new ApiApp();
        await target.InitializeAsync();
        await target.SystemAdmin.Post("/api/import", exported).Ok<ImportSummaryView>();
        var kept = await target.Organiser.Get("/api/club/defaults").Ok();
        Assert.Equal("whole-night", kept.GetProperty("nightPresentation").GetString());
        Assert.True(kept.GetProperty("offerNightPresentationChoice").GetBoolean());
    }

    /// <summary>A system admin who is no organiser can import the club's series, and importing them again finds the ones already there.</summary>
    [Fact]
    [Covers("GET", "/api/admin/export/club.json")]
    [Covers("POST", "/api/import")]
    public async Task A_system_admin_who_is_no_organiser_imports_each_series_once()
    {
        await using var source = new ApiApp();
        await source.InitializeAsync();
        var thursday = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(21);
        while (thursday.DayOfWeek != DayOfWeek.Thursday)
        {
            thursday = thursday.AddDays(1);
        }

        await source.Organiser.Post("/api/series", new
        {
            name = "Thursday Strategy", weekday = (int)DayOfWeek.Thursday, everyWeeks = 1, startTime = "18:30", closingTime = "22:30", venue = "The Back Room", firstNight = thursday,
        }).Ok();

        using var file = await source.SystemAdmin.Get("/api/admin/export/club.json");
        var exported = JsonSerializer.Deserialize<JsonElement>(await file.Content.ReadAsStringAsync(Ct));
        Assert.Equal(["Thursday Strategy"], exported.GetProperty("series").EnumerateArray().Select(s => s.GetProperty("name").GetString()!));

        await using var target = new ApiApp();
        await target.InitializeAsync();
        await target.SystemAdmin.Put($"/api/admin/system-admins/{target.Dana.Value}").Ok();
        Assert.Equal(1, Added(await target.Member.Post("/api/import", exported).Ok<ImportSummaryView>(), "Series"));
        Assert.Equal(1, (await target.Member.Post("/api/import", exported).Ok<ImportSummaryView>()).Counts.Single(c => c.Kind == "Series").Skipped);
    }

    /// <summary>
    /// Every running series and no ended one, for a system admin who is no organiser, with the counts to match; a night of an
    /// ended series that someone is still coming to goes with it on its own, and nothing imported brings the series back.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Covers("GET", "/api/admin/export/")]
    [Covers("GET", "/api/admin/export/club.json")]
    [Covers("POST", "/api/import")]
    public async Task The_export_holds_every_running_series_and_no_ended_one(bool itIsTheCurrentNight)
    {
        await using var source = new ApiApp();
        await source.InitializeAsync();
        // Four days in a row clear of the sample club's own nights, which the other club has too.
        int from;
        using (var scope = source.Services.CreateScope())
        {
            var taken = (await scope.ServiceProvider.GetRequiredService<IGameNightQueries>().GetUpcomingAsync(Ct)).Select(n => n.Date).ToHashSet();
            from = Enumerable.Range(10, 30).First(d => Enumerable.Range(d, 4).All(on => !taken.Contains(DateOnly.FromDateTime(DateTime.UtcNow).AddDays(on))));
        }

        if (itIsTheCurrentNight)
        {
            foreach (var night in new[] { source.Night, source.NextNight })
            {
                await source.Organiser.Post($"/api/game-nights/{night.Value}/cancel", new { }).Ok();
            }
        }

        await SeriesAsync("Running One", from);
        await SeriesAsync("Running Two", from + 1);
        var ended = await SeriesAsync("Ended", from + 2);
        var kept = await SeriesAsync("Ended With A Guest", from + 3);
        DateOnly keptOn;
        using (var scope = source.Services.CreateScope())
        {
            var night = (await scope.ServiceProvider.GetRequiredService<IGameNightQueries>().GetUpcomingAsync(Ct)).First(n => n.SeriesId == kept);
            keptOn = night.Date;
            Assert.True((await scope.ServiceProvider.GetRequiredService<IRegister>().RegisterAsync(night.Id, source.Dana, source.Alex, Channel.Proxy, Ct)).IsSuccess);
        }

        await source.Organiser.Post($"/api/series/{ended}/end", new { }).Ok();
        await source.Organiser.Post($"/api/series/{kept}/end", new { }).Ok();
        await source.SystemAdmin.Put($"/api/admin/system-admins/{source.Dana.Value}").Ok();

        var summary = await source.Member.Get("/api/admin/export").Ok<ClubExportSummaryView>();
        using var file = await source.Member.Get("/api/admin/export/club.json");
        var exported = JsonSerializer.Deserialize<JsonElement>(await file.Content.ReadAsStringAsync(Ct));
        JsonElement[] Held(string part) => exported.TryGetProperty(part, out var list) ? [.. list.EnumerateArray()] : [];
        Assert.Equal(["Running One", "Running Two"], Held("series").Select(s => s.GetProperty("name").GetString()!).Order());
        Assert.Contains(Held("oneOffs"), n => n.GetProperty("date").GetString() == keptOn.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        Assert.Equal(itIsTheCurrentNight, exported.GetProperty("current").GetProperty("date").GetString() == keptOn.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        Assert.Equal((Held("series").Length, Held("history").Length + Held("oneOffs").Length), (summary.Series, summary.Nights));

        await using var target = new ApiApp();
        await target.InitializeAsync();
        var said = await target.SystemAdmin.Post("/api/import?dryRun=true", exported).Ok<ImportSummaryView>();
        var done = await target.SystemAdmin.Post("/api/import", exported).Ok<ImportSummaryView>();
        foreach (var kind in new[] { "Series", "This week's night", "One-off nights" })
        {
            Assert.Equal(done.Counts.SingleOrDefault(c => c.Kind == kind), said.Counts.SingleOrDefault(c => c.Kind == kind));
        }

        using var there = target.Services.CreateScope();
        var nights = there.ServiceProvider.GetRequiredService<IGameNightQueries>();
        Assert.Equal(["Running One", "Running Two"], (await nights.GetAllSeriesAsync(Ct)).Select(s => s.Name).Where(n => n.StartsWith("Running", StringComparison.Ordinal) || n.StartsWith("Ended", StringComparison.Ordinal)).Order());
        // Made once, and as it was, whichever part of the file brought it.
        var made = Assert.Single(await nights.GetUpcomingAsync(Ct), n => n.Date == keptOn);
        Assert.Equal((null, "Ended With A Guest", "The Back Room", new TimeOnly(18, 30), new TimeOnly(22, 30)), (made.SeriesId, made.Name, made.Venue, made.StartTime, made.ClosingTime));

        async Task<Guid> SeriesAsync(string name, int inDays)
        {
            var first = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(inDays);
            return (await source.Organiser.Post("/api/series", new
            {
                name, weekday = (int)first.DayOfWeek, everyWeeks = 1, startTime = "18:30", closingTime = "22:30", venue = "The Back Room", firstNight = first,
            }).Ok()).GetProperty("id").GetGuid();
        }
    }

    /// <summary>With entries on two nights to come, the file holds the sooner one's, and nothing of the later one's is read for it (#45).</summary>
    [Fact]
    [Covers("GET", "/api/admin/export/club.json")]
    public async Task Only_the_night_the_file_holds_has_its_offered_games_and_ballots_read()
    {
        await using var source = new ApiApp();
        await source.InitializeAsync();
        using var scope = source.Services.CreateScope();
        Assert.True((await scope.ServiceProvider.GetRequiredService<IRegister>().RegisterAsync(source.NextNight, source.Dana, source.Alex, Channel.Proxy, Ct)).IsSuccess);
        var nights = scope.ServiceProvider.GetRequiredService<IGameNightQueries>();
        Assert.All((await nights.GetRegistrationsAsync([source.Night, source.NextNight], Ct)).Values, Assert.NotEmpty);
        var read = new List<GameNightId>();
        var selection = NightsAskedFor.Wrap(scope.ServiceProvider.GetRequiredService<ISelectionQueries>(), read);
        var (file, _) = await ActivatorUtilities.CreateInstance<ClubExportScreen>(scope.ServiceProvider, selection).BuildAsync(Ct);

        var night = (await nights.GetAsync(source.Night, Ct))!;
        Assert.Equal(night.Date, file.Current!.Date);
        Assert.NotEmpty(file.Current.Hosts!);
        Assert.Contains(source.Night, read);
        Assert.DoesNotContain(source.NextNight, read);
    }

    /// <summary>Notes the nights whose offered games or ballots are asked for.</summary>
    public class NightsAskedFor : DispatchProxy
    {
        private ISelectionQueries _inner = null!;
        private List<GameNightId> _nights = null!;

        public static ISelectionQueries Wrap(ISelectionQueries inner, List<GameNightId> nights)
        {
            var proxy = Create<ISelectionQueries, NightsAskedFor>();
            ((NightsAskedFor)(object)proxy)._inner = inner;
            ((NightsAskedFor)(object)proxy)._nights = nights;
            return proxy;
        }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            if (targetMethod!.Name is nameof(ISelectionQueries.GetOfferedGamesAsync) or nameof(ISelectionQueries.GetBallotsAsync))
            {
                _nights.AddRange(args![0] is GameNightId one ? [one] : (IEnumerable<GameNightId>)args[0]!);
            }

            return targetMethod.Invoke(_inner, args);
        }
    }

    /// <summary>A small club file with only members, in the shape the import reads.</summary>
    private static JsonElement MembersFile(params string[] members) => JsonSerializer.Deserialize<JsonElement>(JsonSerializer.Serialize(new
    {
        club = new { name = "Club", venue = "Hall", close = "22:00:00", timeZone = "Europe/London", tables = 4 },
        members,
    }));

    private static int Added(ImportSummaryView summary, string kind) => summary.Counts.SingleOrDefault(c => c.Kind == kind)?.Added ?? 0;

    private static string Accented(string name) =>
        new([.. name.Select(c => c switch { 'a' => 'á', 'e' => 'é', 'i' => 'í', 'o' => 'ó', 'u' => 'ú', _ => c })]);

    /// <summary>A second file sent while the first is still going has its own result, never the first one's.</summary>
    [Fact]
    [Covers("POST", "/api/import")]
    public async Task Two_different_imports_sent_together_each_answer_for_their_own_file()
    {
        var one = app.SystemAdmin.Post("/api/import", MembersFile("Import Together One")).Ok<ImportSummaryView>();
        var two = app.SystemAdmin.Post("/api/import", MembersFile("Import Together Two", "Import Together Three")).Ok<ImportSummaryView>();

        Assert.Equal((1, 2), (Added(await one, "Members"), Added(await two, "Members")));
    }

    [Fact]
    [Covers("POST", "/api/import")]
    public async Task A_member_who_differs_only_by_case_spacing_or_accents_is_not_added_again()
    {
        var before = await app.SystemAdmin.Get("/api/members").Ok<MembersView>();
        var account = before.Accounts[0].Name;
        var nameOnly = before.NameOnly[0].Name;
        var file = MembersFile(account.ToUpperInvariant(), "  " + Accented(nameOnly.ToLowerInvariant()).Replace(" ", "   ", StringComparison.Ordinal) + " ");

        var dry = await app.SystemAdmin.Post("/api/import?dryRun=true", file).Ok<ImportSummaryView>();
        var imported = await app.SystemAdmin.Post("/api/import", file).Ok<ImportSummaryView>();

        Assert.Equal(0, Added(dry, "Members"));
        Assert.Equal(0, Added(imported, "Members"));
        var after = await app.SystemAdmin.Get("/api/members").Ok<MembersView>();
        Assert.Equal(before.Accounts.Count + before.NameOnly.Count, after.Accounts.Count + after.NameOnly.Count);
    }

    [Fact]
    [Covers("POST", "/api/import")]
    public async Task Two_entries_that_normalise_alike_are_one_person_and_a_merged_name_is_not_added_again()
    {
        // A name-only member merged into an account keeps the name in the database: the import must not add it again.
        var (_, kim) = await app.NewAccountAsync("kim.import@example.test", "Kim Importer");
        var frankie = app.NameOnly["Frankie"].Value;
        await app.Organiser.Post($"/api/people/{frankie}/merge", new { accountId = kim }).Ok<MembersView>();

        var file = MembersFile("Frankie", "Rowan Testperson", "rowan  TESTPERSON", "Rówan Testperson");
        var dry = await app.SystemAdmin.Post("/api/import?dryRun=true", file).Ok<ImportSummaryView>();
        var imported = await app.SystemAdmin.Post("/api/import", file).Ok<ImportSummaryView>();
        var again = await app.SystemAdmin.Post("/api/import", file).Ok<ImportSummaryView>();

        Assert.Equal(1, Added(dry, "Members"));
        Assert.Equal(1, Added(imported, "Members"));
        Assert.Equal(0, Added(again, "Members"));
        Assert.Contains(imported.Warnings, w => w.Contains("more than one spelling", StringComparison.Ordinal));
        var after = await app.SystemAdmin.Get("/api/members").Ok<MembersView>();
        Assert.Single(after.NameOnly, m => PersonNamesKey(m.Name) == "rowan testperson");
        Assert.DoesNotContain(after.NameOnly, m => m.Name == "Frankie");
    }

    private static string PersonNamesKey(string name) => GameKnights.People.Contracts.PersonNames.MatchKey(name);

    /// <summary>
    /// #113, FR-018, FR-019, FR-021: a game's number, each choice's place and any game survive an export and an import, on a
    /// past night and on the active one; a ballot holding both any game and picks is reported, on a dry run too, and left out.
    /// </summary>
    [Fact]
    [Covers("POST", "/api/import")]
    public async Task Numbers_places_and_any_game_survive_a_round_trip_and_a_ballot_with_both_is_reported()
    {
        var past = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-45);
        var coming = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(2); // before the sample club's own nights, so it is the active one exported
        static object Game(int id) => new { bggId = id, name = $"Round trip {id}", minPlayers = 2, maxPlayers = 4, playingTimeMinutes = 60, weight = 2.0, bggRating = 7.0 };
        object Night(DateOnly date) => new
        {
            date, start = "19:00:00",
            hosts = new[] { new { name = "Rt Host", games = new object[] { new { bggId = 990002, number = 3 }, new { bggId = 990001, number = 1 }, 990003 } } },
            nominations = new[] { new { host = "Rt Host", games = new object[] { new { bggId = 990002, number = 3 }, new { bggId = 990001, number = 1 }, 990003 } } },
            ballots = new object[]
            {
                new { voter = "Rt Third", top = new int?[] { null, null, 990001 }, happy = new[] { 990002 } },
                new { voter = "Rt Gap", top = new int?[] { null, 990003 } },
                new { voter = "Rt Any", anyGame = true },
                new { voter = "Rt Light", anyGame = true, preferredComplexity = "Light" },
                new { voter = "Rt Odd", anyGame = true, preferredComplexity = "Chunky" },
                new { voter = "Rt Alone", top = new int?[] { 990001 }, preferredComplexity = "Heavy" },
                new { voter = "Rt Both", top = new int?[] { 990001 }, anyGame = true },
                new { voter = "Rt Both Ok", happy = new[] { 990001 }, anyGame = true },
            },
        };
        var file = JsonSerializer.Deserialize<JsonElement>(JsonSerializer.Serialize(new
        {
            formatVersion = 4,
            club = new { name = "Club", venue = "Hall", start = "19:00:00", close = "22:00:00", timeZone = "Europe/London", tables = 4 },
            games = new[] { Game(990001), Game(990002), Game(990003) },
            history = new[] { Night(past) },
            current = Night(coming),
        }));

        // Each club has the active night already, its host call open: an import adds to it.
        async Task OpenAsync(ApiApp club)
        {
            await club.InitializeAsync();
            await club.Organiser.Post("/api/game-nights", new { date = coming, startTime = "19:00:00", name = "Round trip" }).Ok();
        }

        await using var first = new ApiApp();
        await OpenAsync(first);
        var dry = await first.SystemAdmin.Post("/api/import?dryRun=true", file).Ok<ImportSummaryView>();
        var imported = await first.SystemAdmin.Post("/api/import", file).Ok<ImportSummaryView>();
        foreach (var summary in new[] { dry, imported })
        {
            Assert.Equal(4, summary.Warnings.Count(w => w.Contains("both any game and picks", StringComparison.Ordinal)));
            Assert.Contains(summary.Warnings, w => w.Contains("Rt Both Ok", StringComparison.Ordinal));
            // How heavy, as another word or without any game: that alone is left out, and said so.
            Assert.Equal(2, summary.Warnings.Count(w => w.Contains("Rt Odd", StringComparison.Ordinal) && w.Contains("not Light, Medium or Heavy", StringComparison.Ordinal)));
            Assert.Equal(2, summary.Warnings.Count(w => w.Contains("Rt Alone", StringComparison.Ordinal) && w.Contains("not any game", StringComparison.Ordinal)));
            Assert.Equal((6, 6), (Added(summary, "Past ballots"), Added(summary, "Ballots")));
        }

        async Task<string> ExportedAsync(ApiApp from)
        {
            using var response = await from.SystemAdmin.Get("/api/admin/export/club.json");
            return await response.Content.ReadAsStringAsync(Ct);
        }

        void Holds(JsonNode night, string hosts)
        {
            var games = night[hosts]!.AsArray().Single(h => (string?)(h!["name"] ?? h["host"]) == "Rt Host")!["games"]!.AsArray();
            // The preferred game first; the one given no number took the lowest free one.
            Assert.Equal([(990002, 3), (990001, 1), (990003, 2)], games.Select(g => ((int)g!["bggId"]!, (int)g["number"]!)).ToArray());
            JsonNode Ballot(string voter) => night["ballots"]!.AsArray().Single(b => (string)b!["voter"]! == voter)!;
            Assert.Equal([null, null, 990001], Ballot("Rt Third")["top"]!.AsArray().Select(g => (int?)g).ToArray());
            Assert.Equal([null, 990003], Ballot("Rt Gap")["top"]!.AsArray().Select(g => (int?)g).ToArray());
            Assert.True((bool)Ballot("Rt Any")["anyGame"]!);
            Assert.Null(Ballot("Rt Third")["anyGame"]);
            Assert.Equal("Light", (string?)Ballot("Rt Light")["preferredComplexity"]);
            Assert.All(new[] { "Rt Any", "Rt Odd", "Rt Alone" }, v => Assert.Null(Ballot(v)["preferredComplexity"]));
            Assert.True((bool)Ballot("Rt Odd")["anyGame"]!);
            Assert.Equal([990001], Ballot("Rt Alone")["top"]!.AsArray().Select(g => (int?)g).ToArray());
            Assert.DoesNotContain(night["ballots"]!.AsArray(), b => ((string)b!["voter"]!).StartsWith("Rt Both", StringComparison.Ordinal));
        }

        var json = await ExportedAsync(first);
        // Into another club, and out again: the same.
        await using var second = new ApiApp();
        await OpenAsync(second);
        await second.SystemAdmin.Post("/api/import", JsonSerializer.Deserialize<JsonElement>(json)).Ok<ImportSummaryView>();
        foreach (var export in new[] { json, await ExportedAsync(second) })
        {
            var all = JsonNode.Parse(export)!;
            Holds(all["history"]!.AsArray().Single(n => (string)n!["date"]! == past.ToString("yyyy-MM-dd"))!, "nominations");
            Assert.Equal(coming.ToString("yyyy-MM-dd"), (string)all["current"]!["date"]!);
            Holds(all["current"]!, "hosts");
        }
    }

    /// <summary>
    /// #113: a format 2 file, as the released site exports it, still imports: its games are BGG ids with no number, so they are
    /// numbered in the file's order, and its choices have no gaps, so they are the 1st, 2nd and so on. Nobody is on any game.
    /// </summary>
    [Fact]
    [Covers("POST", "/api/import")]
    public async Task A_format_2_file_still_imports_with_its_games_numbered_and_its_choices_in_order()
    {
        var past = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-52);
        var coming = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(2);
        static object Game(int id) => new { bggId = id, name = $"Format two {id}", minPlayers = 2, maxPlayers = 4, playingTimeMinutes = 60, weight = 2.0, bggRating = 7.0 };
        var ballots = new[] { new { voter = "F2 Voter", top = new[] { 980002, 980001 }, happy = new[] { 980003 } } };
        var file = JsonSerializer.Deserialize<JsonElement>(JsonSerializer.Serialize(new
        {
            formatVersion = 2,
            exportedAt = "2026-12-01T10:00:00Z",
            club = new { name = "Club", venue = "Hall", start = "19:00:00", close = "22:00:00", timeZone = "Europe/London", tables = 4 },
            members = new[] { "F2 Host", "F2 Voter" },
            games = new[] { Game(980001), Game(980002), Game(980003) },
            history = new[] { new { date = past, start = "19:00:00", close = "22:00:00", venue = "Hall", nominations = new[] { new { host = "F2 Host", games = new[] { 980002, 980001, 980003 } } }, ballots } },
            current = new { date = coming, start = "19:00:00", hosts = new[] { new { name = "F2 Host", games = new[] { 980002, 980001, 980003 } } }, ballots, registered = new[] { "F2 Host", "F2 Voter" } },
        }));
        await using var club = new ApiApp();
        await club.InitializeAsync();
        await club.Organiser.Post("/api/game-nights", new { date = coming, startTime = "19:00:00", name = "Format two" }).Ok();

        var imported = await club.SystemAdmin.Post("/api/import", file).Ok<ImportSummaryView>();

        Assert.Equal((3, 1, 3, 1), (Added(imported, "Past nominations"), Added(imported, "Past ballots"), Added(imported, "Nominations"), Added(imported, "Ballots")));
        using var response = await club.SystemAdmin.Get("/api/admin/export/club.json");
        var all = JsonNode.Parse(await response.Content.ReadAsStringAsync(Ct))!;
        var night = all["history"]!.AsArray().Single(n => (string)n!["date"]! == past.ToString("yyyy-MM-dd"))!;
        foreach (var (held, hosts) in new[] { (night, "nominations"), (all["current"]!, "hosts") })
        {
            var games = held[hosts]!.AsArray().Single(h => (string?)(h!["name"] ?? h["host"]) == "F2 Host")!["games"]!.AsArray();
            Assert.Equal([(980002, 1), (980001, 2), (980003, 3)], games.Select(g => ((int)g!["bggId"]!, (int)g["number"]!)).ToArray());
            var ballot = held["ballots"]!.AsArray().Single(b => (string)b!["voter"]! == "F2 Voter")!;
            Assert.Equal([980002, 980001], ballot["top"]!.AsArray().Select(g => (int?)g).ToArray());
            Assert.Equal([980003], ballot["happy"]!.AsArray().Select(g => (int)g!).ToArray());
            Assert.Null(ballot["anyGame"]);
            Assert.Null(ballot["preferredComplexity"]);
        }
    }
}
