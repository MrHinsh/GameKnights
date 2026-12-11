using System.Text.Json;
using GameKnights.Membership.Contracts;
using GameKnights.People.Contracts;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace GameKnights.Tests.E2E;

/// <summary>
/// Import and export are for system admins only (T193, NM-38): a system admin who is not an organiser imports
/// and exports through the API and the MCP tools; an organiser who is not a system admin is refused both.
/// </summary>
[Collection(AppCollection.Name)]
public class ImportExportAccessTests(ImportApp app) : IClassFixture<ImportApp>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_system_admin_who_is_not_an_organiser_imports_and_exports_and_an_organiser_who_is_not_one_is_refused()
    {
        await MakeDanaASystemAdminAsync(app.Services);

        await using var dana = await app.ConnectAsync("Dana Player");
        var imported = await CallAsync(dana, "import_club_data", new() { ["fileJson"] = await File.ReadAllTextAsync(ImportApp.FilePath, Ct), ["confirm"] = true });
        Assert.True(imported.IsError != true, Text(imported));
        var summary = JsonDocument.Parse(Text(imported)).RootElement;
        Assert.False(summary.GetProperty("dryRun").GetBoolean());
        Assert.Contains(summary.GetProperty("counts").EnumerateArray(), c => c.GetProperty("kind").GetString() == "Past nights" && c.GetProperty("added").GetInt32() == 2);

        var last = await CallAsync(dana, "get_last_club_import", []);
        Assert.True(last.IsError != true, Text(last));
        var exported = await CallAsync(dana, "export_club_data", []);
        Assert.True(exported.IsError != true, Text(exported));
        Assert.Contains("\"club\"", Text(exported));

        // Dana is still a member, not an organiser: the import's organiser rights lasted only for its run.
        using (var scope = app.Services.CreateScope())
        {
            var id = await IdAsync(scope.ServiceProvider, "Dana Player");
            Assert.Equal(RoleDto.Member, await scope.ServiceProvider.GetRequiredService<IMembershipQueries>().GetRoleAsync(id, Ct));
        }

        await using var blair = await app.ConnectAsync("Blair Organiser");
        Assert.True((await CallAsync(blair, "import_club_data", new() { ["fileJson"] = "{}", ["confirm"] = false })).IsError);
        Assert.True((await CallAsync(blair, "get_last_club_import", [])).IsError);
        Assert.True((await CallAsync(blair, "export_club_data", [])).IsError);
    }

    internal static async Task MakeDanaASystemAdminAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var sp = scope.ServiceProvider;
        var alex = await IdAsync(sp, "Alex Organiser");
        var dana = await IdAsync(sp, "Dana Player");
        if ((await sp.GetRequiredService<IMembershipQueries>().IsSystemAdminAsync(dana, Ct)) is false)
        {
            Assert.True((await sp.GetRequiredService<IManageSystemAdmins>().AddAsync(dana, alex, Ct)).IsSuccess);
        }
    }

    private static async Task<GameKnights.SharedKernel.PersonId> IdAsync(IServiceProvider sp, string name) =>
        (await sp.GetRequiredService<IPeopleQueries>().GetAccountsAsync(Ct)).Single(p => p.DisplayName == name).Id;

    private static async Task<CallToolResult> CallAsync(McpClient client, string tool, Dictionary<string, object?> args) =>
        await client.CallToolAsync(tool, args, cancellationToken: Ct);

    private static string Text(CallToolResult r) => string.Concat(r.Content.OfType<TextContentBlock>().Select(t => t.Text));
}

/// <summary>
/// The Import and Export pages for a system admin who is not an organiser (T193, NM-38), on a desktop and a
/// phone; an organiser who is not a system admin is refused them (AdminBoardsTests.Another_organiser_is_refused).
/// </summary>
public class ImportExportPagesTests(OwnClubApp app) : IClassFixture<OwnClubApp>
{
    [Theory]
    [InlineData(1280, 900)]
    [InlineData(375, 812)]
    public async Task A_system_admin_who_is_not_an_organiser_opens_Import_and_Export(int width, int height)
    {
        await ImportExportAccessTests.MakeDanaASystemAdminAsync(app.Services);
        var page = await (await app.Browser.NewContextAsync(new() { ViewportSize = new() { Width = width, Height = height } })).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + "/admin/import");
        await page.GetByRole(AriaRole.Button, new() { Name = "Dana Player" }).ClickAsync();
        await page.WaitForURLAsync(new System.Text.RegularExpressions.Regex("/admin/import$"));
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();

        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Import");
        await page.GetByLabel("Club data file").SetInputFilesAsync(ImportApp.FilePath);
        await Assertions.Expect(page.GetByRole(AriaRole.Table, new() { Name = "Import preview" })).ToBeVisibleAsync();

        await page.GotoAsync(app.BaseUrl + "/admin/export");
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Export");
        var download = await page.RunAndWaitForDownloadAsync(() =>
            page.GetByRole(AriaRole.Region, new() { Name = "Export the club's data" }).GetByRole(AriaRole.Link, new() { Name = "Download export" }).ClickAsync());
        Assert.EndsWith(".json", download.SuggestedFilename);
        Assert.True(await page.EvaluateAsync<bool>("document.documentElement.scrollWidth <= innerWidth"), "The page scrolls sideways.");
    }
}
