using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using GameKnights.Api.Client.Screens;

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
        Assert.Equal(2, (int)exported["formatVersion"]!);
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

    /// <summary>A small club file with only members, in the shape the import reads.</summary>
    private static JsonElement MembersFile(params string[] members) => JsonSerializer.Deserialize<JsonElement>(JsonSerializer.Serialize(new
    {
        club = new { name = "Club", venue = "Hall", close = "22:00:00", timeZone = "Europe/London", tables = 4 },
        members,
    }));

    private static int Added(ImportSummaryView summary, string kind) => summary.Counts.SingleOrDefault(c => c.Kind == kind)?.Added ?? 0;

    private static string Accented(string name) =>
        new([.. name.Select(c => c switch { 'a' => 'á', 'e' => 'é', 'i' => 'í', 'o' => 'ó', 'u' => 'ú', _ => c })]);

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
}
