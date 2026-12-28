using System.Net.Http.Json;
using System.Text.Json;
using GameKnights.GameNights.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.People.Contracts;
using GameKnights.Seating.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;
using GameKnights.Stats.Application;
using GameKnights.Stats.Contracts;
using GameKnights.Stats.Domain;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace GameKnights.Tests.E2E;

/// <summary>
/// The club import through POST /api/import into a club that already has an organiser account and
/// members: it adds only what is missing, leaves accounts, roles, the club link and settings alone, a dry
/// run changes nothing, and the same file a second time adds nothing.
/// </summary>
[Collection(AppCollection.Name)]
public class ClubImportTests(ImportApp app) : IClassFixture<ImportApp>
{
    private sealed record Snapshot(
        string Accounts, string Roles, bool LinkUnchanged, ClubSettingsDto Settings, string WelcomeLinks, int NameOnly, int Upcoming);

    private string? _firstLink;

    /// <summary>Each signing of the link differs, so the first one seen is checked for being still current.</summary>
    private async Task<bool> LinkUnchangedAsync(IClubLink link)
    {
        _firstLink ??= await link.GetTokenAsync(TestContext.Current.CancellationToken);
        return await link.IsCurrentAsync(_firstLink, TestContext.Current.CancellationToken);
    }

    private async Task<Snapshot> SnapshotAsync()
    {
        using var scope = app.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var accounts = await sp.GetRequiredService<IPeopleQueries>().GetAccountsAsync(TestContext.Current.CancellationToken);
        var membership = sp.GetRequiredService<IMembershipQueries>();
        var roles = new List<string>();
        foreach (var a in accounts.OrderBy(a => a.Id.Value))
        {
            roles.Add($"{a.Id}:{await membership.GetRoleAsync(a.Id, TestContext.Current.CancellationToken)}");
        }

        return new Snapshot(
            string.Join(";", accounts.OrderBy(a => a.Id.Value).Select(a => $"{a.Id}={a.DisplayName}:{a.Kind}")),
            string.Join(";", roles),
            await LinkUnchangedAsync(sp.GetRequiredService<IClubLink>()),
            // WelcomeLinks is a list, which records compare by reference: compare a copy without it, and its links by value.
            (await membership.GetClubSettingsAsync(TestContext.Current.CancellationToken)) is var settings
                ? settings with { WelcomeLinks = null } : null!,
            string.Join("|", settings.WelcomeLinks?.Select(l => l.ToString()) ?? []),
            (await sp.GetRequiredService<IPeopleQueries>().GetNameOnlyMembersAsync(TestContext.Current.CancellationToken)).Count,
            (await sp.GetRequiredService<IGameNightQueries>().GetUpcomingAsync(TestContext.Current.CancellationToken)).Count);
    }

    /// <summary>The import through the MCP tool, which calls POST /api/import as the signed-in organiser.</summary>
    private static async Task<CallToolResult> CallAsync(McpClient client, bool dryRun) =>
        await client.CallToolAsync("import_club_data", new Dictionary<string, object?>
        {
            ["fileJson"] = await File.ReadAllTextAsync(ImportApp.FilePath, TestContext.Current.CancellationToken),
            ["confirm"] = !dryRun,
        }, cancellationToken: TestContext.Current.CancellationToken);

    private static async Task<JsonElement> ImportAsync(McpClient client, bool dryRun)
    {
        var result = await CallAsync(client, dryRun);
        var text = string.Concat(result.Content.OfType<TextContentBlock>().Select(t => t.Text));
        Assert.True(result.IsError != true, text);
        return JsonDocument.Parse(text).RootElement;
    }
    private static (int Added, int Skipped) Count(JsonElement summary, string kind)
    {
        var c = summary.GetProperty("counts").EnumerateArray().FirstOrDefault(x => x.GetProperty("kind").GetString() == kind);
        return c.ValueKind == JsonValueKind.Undefined ? (0, 0) : (c.GetProperty("added").GetInt32(), c.GetProperty("skipped").GetInt32());
    }

    private async Task<PersonId> AccountIdAsync(string name)
    {
        using var scope = app.Services.CreateScope();
        return (await scope.ServiceProvider.GetRequiredService<IPeopleQueries>().GetAccountsAsync(TestContext.Current.CancellationToken)).First(a => a.DisplayName == name).Id;
    }

    [Fact]
    public async Task An_import_adds_only_what_is_missing_and_never_touches_accounts()
    {
        await using var http = await app.ConnectAsync("Alex Organiser");
        var before = await SnapshotAsync();

        // A dry run says what would happen and changes nothing.
        var preview = await ImportAsync(http, dryRun: true);
        Assert.True(preview.GetProperty("dryRun").GetBoolean());
        Assert.Equal((6, 2), Count(preview, "Members"));
        Assert.Equal((2, 0), Count(preview, "Past nights"));
        Assert.Equal((4, 0), Count(preview, "Past tables"));
        // 2 March: Imp One offered two games and Imp Three one; Imp Two and Frankie voted; Imp Four's only choice has no game.
        Assert.Equal((3, 0), Count(preview, "Past nominations"));
        Assert.Equal((2, 0), Count(preview, "Past ballots"));
        // This week: Imp One's two games; Imp One, Two and Three come (Three with an empty ballot: registered, no ballot);
        // the account holder Alex Organiser's nomination and ballot are theirs to make; an id not offered is ignored.
        Assert.Equal((2, 0), Count(preview, "Nominations"));
        Assert.Equal((3, 0), Count(preview, "Registrations"));
        // Imp One hosts and also cast a ballot: the host's default of their own nominations must not stop it landing.
        Assert.Equal((2, 0), Count(preview, "Ballots"));
        Assert.Equal(4, Count(preview, "Games").Added + Count(preview, "Games").Skipped);
        Assert.Equal(before, await SnapshotAsync());

        var result = await ImportAsync(http, dryRun: false);
        Assert.False(result.GetProperty("dryRun").GetBoolean());
        foreach (var kind in new[] { "Members", "Games", "Past nights", "Past tables", "Past nominations", "Past ballots", "Nominations", "Registrations", "Ballots" })
        {
            Assert.Equal(Count(preview, kind), Count(result, kind));
        }

        var warnings = string.Join("\n", result.GetProperty("warnings").EnumerateArray().Select(w => w.GetString()));
        Assert.Contains("1 past tables have no BGG game", warnings);
        Assert.Contains("1 past tables in the file have a game but no host and no players", warnings);
        Assert.Contains("Borda weights", warnings);
        Assert.Contains("Alex Organiser", warnings);

        // Accounts, roles, the club link and the club's settings are as they were; only name-only members were added.
        var after = await SnapshotAsync();
        Assert.Equal(before.Accounts, after.Accounts);
        Assert.Equal(before.Roles, after.Roles);
        Assert.True(after.LinkUnchanged);
        Assert.Equal(before.Settings, after.Settings);
        Assert.Equal(before.NameOnly + 6, after.NameOnly);

        using (var scope = app.Services.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var march = Assert.Single(await sp.GetRequiredService<IRecordPastNights>().GetOnDateAsync(new DateOnly(2026, 3, 2), TestContext.Current.CancellationToken));
            Assert.Equal(GameNightStatusDto.Closed, march.Status);
            Assert.Equal(8, (await sp.GetRequiredService<IGameNightQueries>().GetRegistrationsAsync(march.Id, TestContext.Current.CancellationToken)).Count);
            var tables = await sp.GetRequiredService<ISeatingQueries>().GetPublishedAsync(march.Id, TestContext.Current.CancellationToken);
            Assert.NotNull(tables);
            Assert.Equal(3, tables.Count);
            Assert.Equal(2, tables.Count(t => t.Seats.Count == 3));

            // 2025 recorded hosts only: the host sits alone at the table.
            var y2025 = Assert.Single(await sp.GetRequiredService<IRecordPastNights>().GetOnDateAsync(new DateOnly(2025, 3, 3), TestContext.Current.CancellationToken));
            var only = Assert.Single((await sp.GetRequiredService<ISeatingQueries>().GetPublishedAsync(y2025.Id, TestContext.Current.CancellationToken))!);
            Assert.Single(only.Seats);

            // The past night's offers and votes count in the stats as any night's do.
            var stats = StatsCalculator.Club(await sp.GetRequiredService<ReadClubHistory>().ReadAsync(TestContext.Current.CancellationToken), 2026);
            Assert.Equal(new NamedCount("Wingspan", 5), stats.MostWanted[0]);
            Assert.Equal(new NamedCount("Acquire", 3), stats.MostWanted[1]);
            Assert.Contains(stats.MostNominated, c => c.Name == "Wingspan" && c.Value == 2);
            Assert.Contains(stats.NeverRun, c => c.Name == "Acquire");
            Assert.Contains(stats.HiddenGems, g => g.Name == "Acquire" && g.Run == 0);
            // Both voters sat at Wingspan: Frankie's first choice, Imp Two's second.
            Assert.Equal(new PickShares(2, 1, 1, 0, 0), stats.Picks);
        }

        // The same file again adds nothing.
        var again = await ImportAsync(http, dryRun: false);
        Assert.All(again.GetProperty("counts").EnumerateArray(), c => Assert.Equal(0, c.GetProperty("added").GetInt32()));
        Assert.Equal(after, await SnapshotAsync());

        // Every addition is on the audit trail as an import by the organiser.
        var organiser = await AccountIdAsync("Alex Organiser");
        List<AuditEntryDto> imported = [];
        for (var i = 0; i < 40 && (imported.Count < 6 + 2 + 2 || imported.Count(a => a.Action == "Nominated") < 2); i++)
        {
            await Task.Delay(250, TestContext.Current.CancellationToken);
            using var scope = app.Services.CreateScope();
            imported = (await scope.ServiceProvider.GetRequiredService<IMembershipQueries>().GetAuditTrailAsync(500, TestContext.Current.CancellationToken))
                .Where(a => a.Channel == Channel.Import).ToList();
        }

        Assert.Equal(6, imported.Count(a => a.Action == "NameOnlyMemberAdded"));
        Assert.Equal(2, imported.Count(a => a.Action == "PastNightRecorded"));
        Assert.Equal(2, imported.Count(a => a.Action == "PastTablesRecorded"));
        Assert.Equal(1, imported.Count(a => a.Action == "PastSelectionRecorded"));
        // One row per nomination this week, by the organiser who ran the import (#54).
        Assert.Equal(2, imported.Count(a => a.Action == "Nominated"));
        Assert.All(imported, a => Assert.Equal(organiser, a.Actor));
    }

    [Fact]
    public async Task The_files_club_settings_are_never_applied_and_members_are_refused()
    {
        await using var member = await app.ConnectAsync("Dana Player");
        var refused = await CallAsync(member, dryRun: true);
        Assert.True(refused.IsError);
        await using var http = await app.ConnectAsync("Alex Organiser");
        // The summary has no club settings line: the file's settings are never applied (the full import's test checks they stay as they were).
        var preview = await ImportAsync(http, dryRun: true);
        Assert.DoesNotContain(preview.GetProperty("counts").EnumerateArray(), c => c.GetProperty("kind").GetString() == "Club settings");
        Assert.NotEqual("Imported Club", (await SnapshotAsync()).Settings.Name);
    }
}
