using GameKnights.GameNights.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.People.Contracts;
using GameKnights.Seating.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// Sheet view kept current while it is open (#113, FR-008, FR-018, FR-026): the Reserves List as people join and leave it, and
/// the Tables column, which matches the Night page's own tables once they are published. On its own sample club, as it fills
/// the night and publishes its tables.
/// </summary>
public class SheetKeepsUpTests(RunningApp app) : IClassFixture<RunningApp>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<T> UseAsync<T>(Func<IServiceProvider, PersonId, Task<T>> use)
    {
        using var scope = app.Services.CreateScope();
        var organiser = (await scope.ServiceProvider.GetRequiredService<IMembershipQueries>().GetOrganisersAsync(Ct))[0];
        return await use(scope.ServiceProvider, organiser);
    }

    private async Task<IPage> SheetAsync(int width, int height)
    {
        var page = await (await app.Browser.NewContextAsync(new() { ViewportSize = new() { Width = width, Height = height }, IsMobile = width < 768, HasTouch = width < 768 })).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + app.NightPath + "?view=whole-night");
        await Assertions.Expect(page.Locator("[data-sheet-live=true]")).ToBeAttachedAsync();
        return page;
    }

    [Fact]
    public async Task An_open_Sheet_view_shows_the_Reserves_List_and_the_published_tables_as_they_change()
    {
        // The night is full, so the Reserves List shows, empty.
        var night = app.CurrentNight;
        await UseAsync(async (sp, organiser) =>
        {
            var coming = (await sp.GetRequiredService<IGameNightQueries>().GetRegistrationsAsync(night, Ct)).Count;
            Assert.True((await sp.GetRequiredService<IScheduleNights>().ChangeAsync(night, new NightChange(Capacity: coming), organiser, Ct)).IsSuccess);
            return true;
        });
        var pages = new[] { await SheetAsync(1280, 800), await SheetAsync(390, 844) };

        static ILocator Reserve(IPage page) => page.Locator("[data-reserves] .sv-r").Nth(1).Locator("span").Last;
        foreach (var page in pages)
        {
            await Assertions.Expect(Reserve(page)).ToHaveTextAsync("");
        }

        // Someone joins the Reserves List, then leaves it.
        var waiting = await UseAsync(async (sp, organiser) =>
        {
            var person = (await sp.GetRequiredService<IAddNameOnlyMember>().AddAsync("Riley Waits", null, Channel.OpenLink, Ct)).Value!.Id;
            var waits = await sp.GetRequiredService<IRegister>().WaitForPlaceAsync(night, person, organiser, Channel.Proxy, Ct);
            Assert.True(waits.IsSuccess, waits.Refusal?.Message);
            return person;
        });
        foreach (var page in pages)
        {
            await Assertions.Expect(Reserve(page)).ToHaveTextAsync("Riley Waits");
        }

        await UseAsync(async (sp, organiser) => (await sp.GetRequiredService<IRegister>().WithdrawAsync(night, waiting, organiser, Channel.Proxy, Ct)).IsSuccess);
        foreach (var page in pages)
        {
            await Assertions.Expect(Reserve(page)).ToHaveTextAsync("");
        }

        // Before publishing the Tables column draws empty tables: no game and nobody seated.
        foreach (var page in pages)
        {
            var empty = page.Locator("[data-card=table] .sv-r span:last-child");
            Assert.True(await empty.CountAsync() > 0);
            Assert.All(await empty.AllTextContentsAsync(), t => Assert.Equal("", t.Trim()));
            await Assertions.Expect(page.Locator(".sv-tabl")).ToContainTextAsync("Tables appear here once they're published.");
        }

        await UseAsync(async (sp, organiser) =>
        {
            var built = await sp.GetRequiredService<IArrangeSeating>().BuildAsync(night, "Borda", null, organiser, Ct);
            Assert.True(built.IsSuccess, built.Refusal?.Message);
            return true;
        });
        await UseAsync(async (sp, organiser) =>
        {
            var published = await sp.GetRequiredService<IArrangeSeating>().PublishAsync(night, organiser, Ct);
            Assert.True(published.IsSuccess, published.Refusal?.Message);
            return true;
        });

        // The Night page's tables: each table's number, game and players, in order.
        var other = await (await app.Browser.NewContextAsync(new() { ViewportSize = new() { Width = 1280, Height = 900 } })).NewPageAsync();
        await other.GotoAsync(app.BaseUrl + app.NightPath + "/tables");
        var cards = other.GetByRole(AriaRole.List, new() { Name = "Tables", Exact = true }).Locator("section.bt-card");
        await Assertions.Expect(cards.First).ToBeVisibleAsync();
        var expected = await cards.EvaluateAllAsync<string[]>("""
            cs => cs.map(c => c.querySelector('h3').textContent.replace(/\s+/g, ' ').trim() + ' | ' + [...c.querySelectorAll('li.seat .name strong')].map(n => n.textContent.trim()).join(', '))
            """);
        Assert.True(expected.Length > 1 && expected.Any(t => t.Contains(',', StringComparison.Ordinal)), string.Join(Environment.NewLine, expected));

        foreach (var page in pages)
        {
            // Without a reload: the Sheet view that was open says the same.
            await Assertions.Expect(page.Locator("[data-card=table]").First.Locator(".sv-t span").Last).Not.ToHaveTextAsync("");
            var shown = await page.Locator("[data-card=table]").EvaluateAllAsync<string[]>("""
                cs => cs.map(c => {
                    const r = [...c.querySelectorAll('.sv-r')].map(x => [...x.querySelectorAll('span')].map(s => s.textContent.trim()));
                    return r[0][0].replace(/Table 0*/, 'Table ') + ' ' + r[0][1] + ' | ' + r.slice(1).map(x => x[1]).filter(x => x).join(', ');
                })
                """);
            Assert.Equal(expected, shown);
        }
    }

    /// <summary>As an organiser too, no one else's card opens anything, and nothing on Sheet view takes free text.</summary>
    [Theory]
    [InlineData(1280, 800)]
    [InlineData(390, 844)]
    public async Task An_organiser_opens_nothing_from_someone_elses_card(int width, int height)
    {
        var page = await (await app.Browser.NewContextAsync(new() { ViewportSize = new() { Width = width, Height = height }, IsMobile = width < 768, HasTouch = width < 768 })).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + "/organiser");
        await page.GetByRole(AriaRole.Button, new() { Name = "Alex Organiser" }).ClickAsync();
        await page.WaitForURLAsync(new System.Text.RegularExpressions.Regex("/organiser$"));
        await ClaimStep.AnswerNoneAsync(page, app.BaseUrl);
        await page.GotoAsync(app.BaseUrl + app.NightPath + "?view=whole-night");
        await Assertions.Expect(page.Locator("[data-sheet-live=true]")).ToBeAttachedAsync();
        await Assertions.Expect(page.Locator("[data-me-line]")).ToContainTextAsync("Alex Organiser");

        // Alex's own cards open sheets; no card of anyone else has anything to press.
        Assert.True(await page.Locator("[data-card].sv-mine button").CountAsync() > 0);
        foreach (var kind in new[] { "participant", "host" })
        {
            var others = page.Locator($"[data-card={kind}]:not(.sv-mine)");
            Assert.True(await others.CountAsync() > 0, kind);
            Assert.Equal(0, await others.Locator("button, a, input, textarea, select, [contenteditable], [tabindex]").CountAsync());
            foreach (var row in new[] { 0, 1 })
            {
                await others.First.Locator(".sv-r").Nth(row).ClickAsync();
                await Assertions.Expect(page.GetByRole(AriaRole.Dialog)).ToHaveCountAsync(0);
            }
        }

        Assert.Equal(0, await page.Locator("[data-sheet] input, [data-sheet] textarea, [data-sheet] [contenteditable]").CountAsync());
    }
}
