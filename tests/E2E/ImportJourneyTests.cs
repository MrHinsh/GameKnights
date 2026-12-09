using System.Text.RegularExpressions;
using GameKnights.GameNights.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.SharedKernel;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// The club import on the screens: an organiser opens Import club data (at the foot of Club settings),
/// chooses a club data file, sees what it would add, imports it, and this week's night from the file is on
/// the club link. Runs against a club of its own (<see cref="ImportApp"/>) so no other journey sees the data.
/// </summary>
[Collection(AppCollection.Name)]
public class ImportJourneyTests(RunningApp shared, ImportApp app) : IClassFixture<ImportApp>
{
    private async Task<HashSet<GameNightId>> UpcomingAsync()
    {
        using var scope = app.Services.CreateScope();
        return [.. (await scope.ServiceProvider.GetRequiredService<IGameNightQueries>().GetUpcomingAsync(TestContext.Current.CancellationToken)).Select(n => n.Id)];
    }

    [Fact]
    public async Task An_organiser_previews_and_imports_a_club_data_file_and_the_night_is_on_the_club_link()
    {
        var before = await UpcomingAsync();
        var page = await (await shared.Browser.NewContextAsync()).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + "/organiser/club");
        await page.GetByRole(AriaRole.Button, new() { Name = "Alex Organiser" }).ClickAsync();
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Navigation, new() { Name = "Organiser" }).GetByRole(AriaRole.Link, new() { Name = "Import" })).ToHaveCountAsync(0);
        // The club link is copied on Members only; Club defaults has no copy of it.
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Copy link" })).ToHaveCountAsync(0);
        await page.GetByRole(AriaRole.Link, new() { Name = "Import club data" }).ClickAsync();
        await page.WaitForURLAsync(new Regex("/organiser/import$"));
        // The URL changes before the page does: wait for Import itself, then for it (not Club defaults) to be live.
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Bring in club data" })).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Note)).ToContainTextAsync("only adds what is missing");
        await Assertions.Expect(page.GetByLabel("Also apply the file's club settings")).ToHaveCountAsync(0);

        // The preview changes nothing.
        await page.GetByLabel("Club data file").SetInputFilesAsync(ImportApp.FilePath);
        var preview = page.GetByRole(AriaRole.Table, new() { Name = "Import preview" });
        await Assertions.Expect(preview).ToBeVisibleAsync();
        await Assertions.Expect(preview.GetByRole(AriaRole.Row).Filter(new() { HasText = "Past nights" })).ToContainTextAsync("2");
        await Assertions.Expect(page.GetByRole(AriaRole.List, new() { Name = "Warnings" })).ToContainTextAsync("no BGG game");
        Assert.Equal(before, await UpcomingAsync());

        await page.GetByRole(AriaRole.Button, new() { Name = "Import", Exact = true }).ClickAsync();
        var result = page.GetByRole(AriaRole.Table, new() { Name = "Import result" });
        await Assertions.Expect(result).ToBeVisibleAsync(new() { Timeout = 60_000 });
        await Assertions.Expect(result.GetByRole(AriaRole.Row).Filter(new() { HasText = "Members" })).ToContainTextAsync("6");

        // This week's night from the file is on the club link.
        var added = Assert.Single((await UpcomingAsync()).Except(before));
        string link;
        using (var scope = app.Services.CreateScope())
        {
            link = await scope.ServiceProvider.GetRequiredService<IClubLink>().GetTokenAsync(TestContext.Current.CancellationToken);
        }

        var guest = await (await shared.Browser.NewContextAsync()).NewPageAsync();
        await guest.GotoAsync(app.BaseUrl + "/n/" + Uri.EscapeDataString(link));
        await Assertions.Expect(guest.Locator($"a[href$='/nights/{added}']").First).ToBeVisibleAsync();
    }
}
