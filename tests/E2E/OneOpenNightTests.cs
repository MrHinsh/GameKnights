using GameKnights.GameNights.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;
using GameKnights.Workers.Dispatch;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// "With exactly one night open, Nights skips this list and opens that night's Night page" (NightsList.dc.html): the club
/// link and the Nights tab both go there; with a second night open, both show the list. Its own app, so no other test opens a night.
/// </summary>
public class OneOpenNightTests(RunningApp app) : IClassFixture<RunningApp>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_club_link_opens_the_one_open_night_and_the_list_when_there_are_two()
    {
        using (var scope = app.Services.CreateScope())
        {
            // The app starts with two nights open: only its current one stays.
            var organiser = (await scope.ServiceProvider.GetRequiredService<IMembershipQueries>().GetOrganisersAsync(Ct))[0];
            foreach (var other in (await scope.ServiceProvider.GetRequiredService<IGameNightQueries>().GetUpcomingAsync(Ct)).Where(n => n.Id != app.CurrentNight))
            {
                Assert.True((await scope.ServiceProvider.GetRequiredService<IScheduleNights>().CancelAsync(other.Id, organiser, Ct)).IsSuccess);
            }
        }

        foreach (var (width, height) in new[] { (375, 812), (1280, 800) })
        {
            var page = await (await app.Browser.NewContextAsync(new() { ViewportSize = new() { Width = width, Height = height } })).NewPageAsync();
            await page.GotoAsync(app.BaseUrl + app.ClubLinkPath);
            await Assertions.Expect(page).ToHaveURLAsync(new System.Text.RegularExpressions.Regex($"/nights/{app.CurrentNight.Value}$"));
            await Assertions.Expect(page.Locator("[data-live=true]").First).ToBeAttachedAsync();
        }

        using (var scope = app.Services.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var organiser = (await sp.GetRequiredService<IMembershipQueries>().GetOrganisersAsync(Ct))[0];
            var opened = await sp.GetRequiredService<IScheduleNights>().CreateOneOffAsync(
                new OneOffNightRequest(DateOnly.FromDateTime(DateTime.UtcNow).AddDays(200), new TimeOnly(19, 0), null, "Second open night", null, null), organiser, Ct);
            Assert.True(opened.IsSuccess, opened.Refusal?.Message);
            for (var i = 0; i < 50 && !(await sp.GetRequiredService<ISelectionQueries>().GetPhasesAsync(opened.Value!.Id, Ct)).Any(p => p.State == PhaseStateDto.Open); i++)
            {
                await sp.GetRequiredService<OutboxDispatcher>().DispatchPendingAsync(Ct);
                await Task.Delay(100, Ct);
            }
        }

        var both = await (await app.Browser.NewContextAsync()).NewPageAsync();
        await both.GotoAsync(app.BaseUrl + app.ClubLinkPath);
        await Assertions.Expect(both.GetByRole(AriaRole.Heading, new() { Name = "Open now" })).ToBeVisibleAsync();
        await Assertions.Expect(both.GetByRole(AriaRole.List, new() { Name = "Open now" }).GetByRole(AriaRole.Article)).ToHaveCountAsync(2);
        await Assertions.Expect(both).ToHaveURLAsync(app.BaseUrl + app.ClubLinkPath);

        // The old hosting address goes to the current night with Host games open, and to Nights when none is coming up.
        var hosting = await (await app.Browser.NewContextAsync()).NewPageAsync();
        await hosting.GotoAsync(app.BaseUrl + "/host-call");
        await hosting.GetByRole(AriaRole.Button, new() { Name = "Alex Organiser" }).ClickAsync();
        await Assertions.Expect(hosting).ToHaveURLAsync(new System.Text.RegularExpressions.Regex($@"/nights/{app.CurrentNight.Value}\?host=1$"));
        using (var scope = app.Services.CreateScope())
        {
            var organiser = (await scope.ServiceProvider.GetRequiredService<IMembershipQueries>().GetOrganisersAsync(Ct))[0];
            foreach (var night in await scope.ServiceProvider.GetRequiredService<IGameNightQueries>().GetUpcomingAsync(Ct))
            {
                Assert.True((await scope.ServiceProvider.GetRequiredService<IScheduleNights>().CancelAsync(night.Id, organiser, Ct)).IsSuccess);
            }
        }

        // The link is written differently each time it is given, so its address is known by its shape.
        await hosting.GotoAsync(app.BaseUrl + "/host-call");
        await Assertions.Expect(hosting).ToHaveURLAsync(new System.Text.RegularExpressions.Regex("/n/[^/?]+$"));
    }
}
