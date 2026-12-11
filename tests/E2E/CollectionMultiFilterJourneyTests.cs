using GameKnights.Library.Contracts;
using GameKnights.People.Contracts;
using GameKnights.SharedKernel;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// Collection's Complexity, Host (owner) and Mechanism filters take several choices, as Game type does: within a filter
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

    private static ILocator Filter(IPage page, string label) =>
        GameTypeJourneyTests.Field(page.Locator("body"), label).Locator("details.filter");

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

        // All four filters are the same multi-select.
        foreach (var label in new[] { "Complexity", "Game type", "Host (owner)", "Mechanism" })
        {
            await Assertions.Expect(Filter(page, label).Locator("summary")).ToHaveCountAsync(1);
        }

        var list = page.GetByRole(AriaRole.List, new() { Name = "Games" });
        var mine = list.GetByRole(AriaRole.Heading).Filter(new() { HasText = tag });
        await page.Locator("#co-name").FillAsync(tag);
        await page.GetByRole(AriaRole.Button, new() { Name = "Show games" }).ClickAsync();
        await Assertions.Expect(mine).ToHaveCountAsync(4);

        await GameTypeJourneyTests.ChooseIn(Filter(page, "Host (owner)"), "Alex Organiser");
        await GameTypeJourneyTests.ChooseIn(Filter(page, "Host (owner)"), "Blair Organiser");
        await GameTypeJourneyTests.ChooseIn(Filter(page, "Complexity"), "Light");
        await GameTypeJourneyTests.ChooseIn(Filter(page, "Complexity"), "Medium");
        await page.GetByRole(AriaRole.Button, new() { Name = "Show games" }).ClickAsync();

        await Assertions.Expect(mine).ToHaveTextAsync([$"{tag} Alex light", $"{tag} Blair light", $"{tag} Blair medium"]);
        await Assertions.Expect(page.Locator(".sr-status")).ToContainTextAsync("Light or Medium");
        await Assertions.Expect(page.Locator(".sr-status")).ToContainTextAsync("Alex Organiser or Blair Organiser");
        await Assertions.Expect(Filter(page, "Complexity").Locator("summary")).ToContainTextAsync("Light, Medium");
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
}
