using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// Story 7 (FR-030): the night runs without the app. From Build tables the organiser downloads the
/// registrations and tables as CSV and opens the print view, which prints without the app's top bar.
/// Members are refused.
/// </summary>
[Collection(AppCollection.Name)]
public class ExportJourneyTests(RunningApp app)
{
    [Fact]
    public async Task An_organiser_downloads_the_CSV_exports_and_prints_the_night()
    {
        var page = await (await app.Browser.NewContextAsync(new() { AcceptDownloads = true })).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + "/organiser/build-tables");
        await page.GetByRole(AriaRole.Button, new() { Name = "Alex Organiser" }).ClickAsync();
        await page.WaitForURLAsync(new Regex("/organiser/build-tables$"));
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        // On paper sits in Games by points (T280).
        await (await BuildTablesPage.ToolAsync(page, "☰ Games by points")).ClickAsync();
        await page.Locator("details.bw-more summary").Filter(new() { HasText = "On paper" }).ClickAsync();

        // Registrations with votes: UTF-8 with a byte order mark, everyone registered and their picks.
        var download = await page.RunAndWaitForDownloadAsync(() => page.GetByRole(AriaRole.Link, new() { Name = "Registrations CSV" }).ClickAsync());
        Assert.Matches(@"^registrations-\d{4}-\d{2}-\d{2}\.csv$", download.SuggestedFilename);
        var bytes = await File.ReadAllBytesAsync((await download.PathAsync())!, TestContext.Current.CancellationToken);
        Assert.Equal(Encoding.UTF8.GetPreamble(), bytes.Take(3).ToArray());
        var csv = Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
        Assert.StartsWith("Name,Registered at,Through,1st,2nd,3rd", csv, StringComparison.Ordinal);
        Assert.Contains(csv.Split("\r\n"), line => line.StartsWith("Harper", StringComparison.Ordinal) && line.Contains(",CATAN", StringComparison.Ordinal));

        // Tables: one row per player once published (other journeys publish this night; the header is always there).
        download = await page.RunAndWaitForDownloadAsync(() => page.GetByRole(AriaRole.Link, new() { Name = "Tables CSV" }).ClickAsync());
        Assert.Matches(@"^tables-\d{4}-\d{2}-\d{2}\.csv$", download.SuggestedFilename);
        var tables = (await File.ReadAllTextAsync((await download.PathAsync())!, TestContext.Current.CancellationToken)).TrimStart('﻿');
        Assert.StartsWith("Table,Game,Host,Player,Role,Teaching,Tutorial link\r\n", tables, StringComparison.Ordinal);

        // The print view: tables and everyone's picks, without the top bar or buttons when printed.
        await page.GetByRole(AriaRole.Link, new() { Name = "Print the night" }).ClickAsync();
        await page.WaitForURLAsync(new Regex("/organiser/nights/[0-9a-f-]+/print$"));
        await Assertions.Expect(page.GetByRole(AriaRole.Note)).ToContainTextAsync("run it from this page on paper");
        var picks = page.GetByRole(AriaRole.Table, new() { Name = "Registrations and picks" });
        await Assertions.Expect(picks.GetByRole(AriaRole.Row).Filter(new() { HasText = "Harper" })).ToContainTextAsync("1. CATAN");
        await Assertions.Expect(picks.GetByRole(AriaRole.Row).Filter(new() { HasText = "Gus" })).ToContainTextAsync("Didn't vote");
        // The paper sheet has no sign-up details (when or how each person registered); the CSV keeps them.
        await Assertions.Expect(picks.GetByRole(AriaRole.Columnheader)).ToHaveTextAsync(["Name", "Picks, in order", "OK", "Not for me"]);
        await page.EmulateMediaAsync(new() { Media = Media.Print });
        await Assertions.Expect(page.Locator("header.topbar")).ToBeHiddenAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Print" })).ToBeHiddenAsync();
        await Assertions.Expect(picks).ToBeVisibleAsync();
    }

    [Fact]
    public async Task A_member_cannot_export_a_night()
    {
        var page = await (await app.Browser.NewContextAsync()).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + "/organiser/nights/" + app.CurrentNight.Value + "/print");
        await page.GetByRole(AriaRole.Button, new() { Name = "Dana Player" }).ClickAsync();
        await Assertions.Expect(page.Locator("[data-refused=role]")).ToContainTextAsync("organisers only");

        var csv = await page.APIRequest.GetAsync(app.BaseUrl + "/api/game-nights/" + app.CurrentNight.Value + "/exports/registrations.csv");
        Assert.Equal(403, csv.Status);
    }
}
