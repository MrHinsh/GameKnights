using GameKnights.GameNights.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.Seating.Contracts;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// FR-026, J29, T238: the published tables a member sees use Build tables' tables view (one TableCard for both),
/// in more than one column on a wider screen and one column on a phone, every table shown. Runs on its own
/// sample club, as it publishes the night's tables.
/// </summary>
public class SharedTablesViewTests(RunningApp app) : IClassFixture<RunningApp>
{
    [Fact]
    public async Task Published_tables_use_the_build_tables_cards_in_columns_on_a_desktop_and_one_column_on_a_phone()
    {
        var ct = TestContext.Current.CancellationToken;
        using (var scope = app.Services.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var organiser = (await sp.GetRequiredService<IMembershipQueries>().GetOrganisersAsync(ct))[0];
            var arrange = sp.GetRequiredService<IArrangeSeating>();
            Assert.True((await arrange.BuildAsync(app.CurrentNight, "ByHand", null, organiser, ct)).IsSuccess);
            var voters = await arrange.GetVotersAsync(app.CurrentNight, organiser, ct);
            Assert.True(voters.IsSuccess, voters.Refusal?.Message);
            var offers = voters.Value!.Offers
                .GroupBy(o => o.Host).Select(g => g.First()).Take(3).ToList();
            Assert.True(offers.Count >= 2, "The sample club needs two hosts.");
            Assert.True((await arrange.SetGamesThatRunAsync(app.CurrentNight, offers.Select(o => o.OfferId).ToList(), organiser, ct)).IsSuccess);
        }

        using (var publishing = app.Services.CreateScope())
        {
            var sp = publishing.ServiceProvider;
            var organiser = (await sp.GetRequiredService<IMembershipQueries>().GetOrganisersAsync(ct))[0];
            var published = await sp.GetRequiredService<IArrangeSeating>().PublishAsync(app.CurrentNight, organiser, ct);
            Assert.True(published.IsSuccess, published.Refusal?.Message);
        }

        var page = await (await app.Browser.NewContextAsync(new() { ViewportSize = new() { Width = 1280, Height = 900 } })).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + app.NightPath + "/tables");
        var tables = page.GetByRole(AriaRole.List, new() { Name = "Tables", Exact = true });
        var cards = tables.Locator("section.bt-card");
        await Assertions.Expect(cards.First).ToBeVisibleAsync();
        var count = await cards.CountAsync();
        Assert.True(count >= 2, $"{count} tables");
        await Assertions.Expect(cards.First).ToContainTextAsync("Hosted by");
        // Measured only once both are laid out: a card still rendering has no bounding box.
        await Assertions.Expect(cards.Nth(1)).ToBeVisibleAsync();
        var first = await BoxAsync(cards.Nth(0));
        var second = await BoxAsync(cards.Nth(1));
        Assert.Equal(first.Y, second.Y, 1); // side by side: more than one column
        Assert.True(second.X > first.X + first.Width - 1);

        await page.SetViewportSizeAsync(375, 812);
        for (var i = 0; i < count; i++)
        {
            await Assertions.Expect(cards.Nth(i)).ToBeVisibleAsync(); // every table, not one at a time as on Build tables
        }

        first = await BoxAsync(cards.Nth(0));
        second = await BoxAsync(cards.Nth(1));
        Assert.Equal(first.X, second.X, 1); // one column
        Assert.True(second.Y >= first.Y + first.Height - 1);
        Assert.True(first.Width <= 375);

        // The organiser's Build tables shows the same cards, one at a time on a phone.
        var organiserPage = await (await app.Browser.NewContextAsync(new() { ViewportSize = new() { Width = 1280, Height = 900 } })).NewPageAsync();
        await organiserPage.GotoAsync(app.BaseUrl + "/organiser/build-tables");
        await organiserPage.GetByRole(AriaRole.Button, new() { Name = "Alex Organiser" }).ClickAsync();
        await organiserPage.WaitForURLAsync(new System.Text.RegularExpressions.Regex("/organiser/build-tables$"));
        var organiserCards = organiserPage.Locator(".bt-cards:not(.public-tables) > section.bt-card");
        await Assertions.Expect(organiserCards).ToHaveCountAsync(count);
        await organiserPage.SetViewportSizeAsync(375, 812);
        await Assertions.Expect(organiserPage.Locator(".bt-cards:not(.public-tables) > section.bt-card:visible")).ToHaveCountAsync(1);
    }

    /// <summary>A card's box once it has one: the layout can still be settling after a resize.</summary>
    private static async Task<LocatorBoundingBoxResult> BoxAsync(ILocator card)
    {
        for (var i = 0; i < 50; i++)
        {
            if (await card.BoundingBoxAsync() is { } box)
            {
                return box;
            }
            await Task.Delay(100);
        }
        throw new Xunit.Sdk.XunitException("The table card was never laid out.");
    }
}
