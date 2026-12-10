using System.Diagnostics;
using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// The club import with a real club's file (tests/assets/senario-democracy-01.json) through the page:
/// the preview and the import finish, the page is never left busy, and a reload shows the last result.
/// Runs on a club of its own (<see cref="ImportApp"/>).
/// </summary>
[Collection(AppCollection.Name)]
public class ImportRealFileJourneyTests(RunningApp shared, ImportApp app) : IClassFixture<ImportApp>
{
    private static string RealFile => Path.Combine(AppContext.BaseDirectory, "assets", "senario-democracy-01.json");

    [Fact]
    public async Task A_real_clubs_file_previews_imports_and_the_result_is_still_there_after_a_reload()
    {
        var page = await (await shared.Browser.NewContextAsync()).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + "/organiser/club");
        await page.GetByRole(AriaRole.Button, new() { Name = "Alex Organiser" }).ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Import club data" }).ClickAsync();
        await page.WaitForURLAsync(new Regex("/organiser/import$"));
        // The URL changes before the page does: wait for Import itself, then for it (not Club defaults) to be live.
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Bring in club data" })).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();

        var clock = Stopwatch.StartNew();
        await page.GetByLabel("Club data file").SetInputFilesAsync(RealFile);
        await Assertions.Expect(page.GetByRole(AriaRole.Table, new() { Name = "Import preview" })).ToBeVisibleAsync(new() { Timeout = 300_000 });
        var preview = clock.Elapsed;

        await page.GetByRole(AriaRole.Button, new() { Name = "Import", Exact = true }).ClickAsync();
        await Assertions.Expect(page.GetByLabel("Club data file")).ToBeDisabledAsync();
        var result = page.GetByRole(AriaRole.Table, new() { Name = "Import result" });
        await Assertions.Expect(result).ToBeVisibleAsync(new() { Timeout = 300_000 });
        TestContext.Current.SendDiagnosticMessage($"Preview took {preview}, the whole run {clock.Elapsed}.");

        // Never left busy: the file can be chosen again.
        await Assertions.Expect(page.GetByLabel("Club data file")).ToBeEnabledAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Alert)).ToHaveCountAsync(0);
        await Assertions.Expect(result.GetByRole(AriaRole.Row).Filter(new() { HasText = "Members" })).Not.ToContainTextAsync(new Regex(@"^\s*Members\s*0\s"));
        // The file's Monday series and its one-off night come in too.
        await Assertions.Expect(result.GetByRole(AriaRole.Row).Filter(new() { HasText = "Series" })).ToContainTextAsync(new Regex(@"^\s*Series\s*1\s*0\s*$"));
        await Assertions.Expect(result.GetByRole(AriaRole.Row).Filter(new() { HasText = "One-off nights" })).ToContainTextAsync(new Regex(@"^\s*One-off nights\s*1\s*0\s*$"));

        // A reload (say, after the connection dropped) shows the last import's result.
        await page.ReloadAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Table, new() { Name = "Import result" })).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByLabel("Club data file")).ToBeEnabledAsync();
    }
}
