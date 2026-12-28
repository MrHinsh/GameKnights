using GameKnights.Library.Contracts;
using GameKnights.People.Contracts;
using GameKnights.SharedKernel;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// Collection's Complexity, Owner and Mechanisms filters take several choices, as Game type does: within a filter
/// a game matches any choice, across filters it matches all. Links carry repeated values, and an old single-value link
/// still works. Desktop 1280×900 and phone 375×812.
/// </summary>
[Collection(AppCollection.Name)]
public class CollectionMultiFilterJourneyTests(RunningApp app)
{
    public static TheoryData<int, int> Sizes => new() { { 1280, 900 }, { 375, 812 } };

    private async Task<PersonId> PersonAsync(string name)
    {
        using var scope = app.Services.CreateScope();
        return (await scope.ServiceProvider.GetRequiredService<IPeopleQueries>().GetAccountsAsync(TestContext.Current.CancellationToken)).Single(p => p.DisplayName == name).Id;
    }

    /// <summary>
    /// Applies filters as Collection.dc.html draws them: on desktop each chip opens its own list; on a phone "Filters"
    /// opens the filter sheet (Mechanisms under More filters) and "Show n games" applies it.
    /// </summary>
    internal static async Task ApplyFiltersAsync(IPage page, bool phone, params (string Label, string Choice)[] picks)
    {
        if (phone)
        {
            await page.GetByRole(AriaRole.Button, new() { NameRegex = new System.Text.RegularExpressions.Regex("^Filters") }).ClickAsync();
            var sheet = page.GetByRole(AriaRole.Dialog, new() { Name = "Filters" });
            foreach (var (label, choice) in picks)
            {
                if (label == "Mechanisms")
                {
                    await sheet.Locator("summary", new() { HasText = "More filters" }).ClickAsync();
                }

                await sheet.GetByRole(AriaRole.Group, new() { Name = label, Exact = true }).GetByRole(AriaRole.Button, new() { Name = choice, Exact = true }).ClickAsync();
            }

            await sheet.GetByRole(AriaRole.Button, new() { NameRegex = new System.Text.RegularExpressions.Regex("^Show .*games$") }).ClickAsync();
            await Assertions.Expect(sheet).ToHaveCountAsync(0);
            return;
        }

        foreach (var (label, choice) in picks)
        {
            await page.Locator(".co-filters").GetByRole(AriaRole.Button, new() { NameRegex = new System.Text.RegularExpressions.Regex($"^{System.Text.RegularExpressions.Regex.Escape(label)}(:| ▾)") }).ClickAsync();
            var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = label, Exact = true });
            await dialog.GetByLabel(choice, new() { Exact = true }).ClickAsync(); // a tap turns a choice on, or off again
            await dialog.GetByRole(AriaRole.Button, new() { Name = "Close" }).ClickAsync();
            await Assertions.Expect(dialog).ToHaveCountAsync(0);
        }
    }
    [Theory]
    [MemberData(nameof(Sizes))]
    public async Task A_member_picks_two_owners_and_two_complexities_and_sees_games_matching_any_of_each(int width, int height)
    {
        var tag = $"Multipick {width}";
        var (alex, blair) = (await PersonAsync("Alex Organiser"), await PersonAsync("Blair Organiser"));
        using (var scope = app.Services.CreateScope())
        {
            var find = scope.ServiceProvider.GetRequiredService<IFindAGame>();
            var ct = TestContext.Current.CancellationToken;
            await find.AddNotOnBggAsync(new OwnGameInput($"{tag} Alex light", 2, 4, 30, Weight: 1.5m), alex, ct);
            await find.AddNotOnBggAsync(new OwnGameInput($"{tag} Alex heavy", 2, 4, 90, Weight: 3.5m), alex, ct);
            await find.AddNotOnBggAsync(new OwnGameInput($"{tag} Blair medium", 2, 4, 60, Weight: 2.5m), blair, ct);
            // Not Dana's: CollectionJourneyTests checks Dana's exact games, and this app is shared.
            await find.AddNotOnBggAsync(new OwnGameInput($"{tag} Blair light", 2, 4, 30, Weight: 1.2m), blair, ct);
        }

        var page = await (await app.Browser.NewContextAsync(MyPagesTests.Size(width < 768))).NewPageAsync();
        Assert.Equal(height, page.ViewportSize!.Height);
        await page.GotoAsync(app.BaseUrl + "/collection");
        await page.GetByRole(AriaRole.Button, new() { Name = "Dana Player" }).ClickAsync();
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        await ClaimStep.AnswerNoneAsync(page, app.BaseUrl);
        await page.GotoAsync(app.BaseUrl + "/collection");
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();

        var phone = width < 768;
        var list = page.GetByRole(AriaRole.List, new() { Name = "Games" });
        var mine = list.GetByRole(AriaRole.Heading).Filter(new() { HasText = tag });
        await page.Locator("#co-name").FillAsync(tag);
        await Assertions.Expect(mine).ToHaveCountAsync(4);

        await ApplyFiltersAsync(page, phone, ("Owner", "Alex Organiser"), ("Owner", "Blair Organiser"), ("Complexity", "Light"), ("Complexity", "Medium"));

        await Assertions.Expect(mine).ToHaveTextAsync([$"{tag} Alex light", $"{tag} Blair light", $"{tag} Blair medium"]);
        await Assertions.Expect(page.Locator(".sr-status")).ToContainTextAsync("Complexity: Light, Medium");
        await Assertions.Expect(page.Locator(".sr-status")).ToContainTextAsync("Owner: Alex Organiser, Blair Organiser");
        if (phone)
        {
            // The filters in use, each a chip that removes itself, and the count on the Filters button.
            await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Remove Medium" })).ToBeVisibleAsync();
            await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Filters · 4" })).ToBeVisibleAsync();
        }
        else
        {
            await Assertions.Expect(page.Locator(".co-filters").GetByRole(AriaRole.Button, new() { Name = "Complexity: Light, Medium ▾" })).ToBeVisibleAsync();
        }
        await MyPagesTests.NoSideScrollAsync(page);
        await MyPagesTests.Shot(page, $"collection-multifilter-{width}.png");

        // A link carries repeated values.
        await page.GotoAsync(app.BaseUrl + $"/collection?name={Uri.EscapeDataString(tag)}&complexity=Light&complexity=Heavy&owner={alex.Value}&owner={blair.Value}");
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        await Assertions.Expect(mine).ToHaveTextAsync([$"{tag} Alex heavy", $"{tag} Alex light", $"{tag} Blair light"]);

        // An old single-value link still works.
        await page.GotoAsync(app.BaseUrl + $"/collection?name={Uri.EscapeDataString(tag)}&complexity=Medium&owner={blair.Value}");
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        await Assertions.Expect(mine).ToHaveTextAsync([$"{tag} Blair medium"]);
    }

    /// <summary>#45: each tap in the Filters sheet asks for a count, and an answer that comes late never replaces a newer one.</summary>
    [Fact]
    public async Task A_count_that_comes_late_does_not_replace_the_count_of_the_filters_now_chosen()
    {
        const string tag = "Latecount";
        var alex = await PersonAsync("Alex Organiser");
        using (var scope = app.Services.CreateScope())
        {
            var find = scope.ServiceProvider.GetRequiredService<IFindAGame>();
            await find.AddNotOnBggAsync(new OwnGameInput($"{tag} light", 2, 4, 30, Weight: 1.5m), alex, TestContext.Current.CancellationToken);
            await find.AddNotOnBggAsync(new OwnGameInput($"{tag} heavy", 2, 4, 90, Weight: 3.5m), alex, TestContext.Current.CancellationToken);
        }

        var page = await (await app.Browser.NewContextAsync(MyPagesTests.Size(phone: true))).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + "/collection");
        await page.GetByRole(AriaRole.Button, new() { Name = "Dana Player" }).ClickAsync();
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        await ClaimStep.AnswerNoneAsync(page, app.BaseUrl);
        await page.GotoAsync(app.BaseUrl + $"/collection?name={tag}");
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();

        // The count asked for as the sheet opens, of both games, is held until the one for Light has been shown.
        var opening = app.Answers.Next("/api/collection/count");
        await page.GetByRole(AriaRole.Button, new() { NameRegex = new System.Text.RegularExpressions.Regex("^Filters") }).ClickAsync();
        await opening.WorkedOut;
        var sheet = page.GetByRole(AriaRole.Dialog, new() { Name = "Filters" });
        await sheet.GetByRole(AriaRole.Group, new() { Name = "Complexity", Exact = true }).GetByRole(AriaRole.Button, new() { Name = "Light", Exact = true }).ClickAsync();
        var show = sheet.GetByRole(AriaRole.Button, new() { NameRegex = new System.Text.RegularExpressions.Regex("^Show .*games?$") });
        await Assertions.Expect(show).ToHaveTextAsync("Show 1 game");

        opening.Deliver();
        await page.WaitForTimeoutAsync(1000);
        await Assertions.Expect(show).ToHaveTextAsync("Show 1 game");
    }
}
