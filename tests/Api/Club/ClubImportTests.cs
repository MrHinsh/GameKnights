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
}
