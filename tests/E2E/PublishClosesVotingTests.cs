using GameKnights.Membership.Contracts;
using GameKnights.Seating.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.Workers.Dispatch;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// FR-010, FR-055c: publishing tables closes voting, so the night's page never shows "Voting open" beside
/// "Tables published", on a desktop or a phone. Runs on its own sample club, as it publishes the night's tables.
/// </summary>
public class PublishClosesVotingTests(RunningApp app) : IClassFixture<RunningApp>
{
    [Fact]
    public async Task After_publishing_the_night_page_shows_voting_closed_on_a_desktop_and_a_phone()
    {
        var ct = TestContext.Current.CancellationToken;
        using (var scope = app.Services.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var organiser = (await sp.GetRequiredService<IMembershipQueries>().GetOrganisersAsync(ct))[0];
            // Voting is open, with no close set: "until an organiser closes it".
            await sp.GetRequiredService<IControlPhases>().CloseAsync(app.CurrentNight, PhaseKindDto.HostCall, organiser, ct);
            var phases = await sp.GetRequiredService<ISelectionQueries>().GetPhasesAsync(app.CurrentNight, ct);
            Assert.Equal(PhaseStateDto.Open, phases.Single(p => p.Kind == PhaseKindDto.Voting).State);

            var arrange = sp.GetRequiredService<IArrangeSeating>();
            Assert.True((await arrange.BuildAsync(app.CurrentNight, "Borda", null, organiser, ct)).IsSuccess);
            var published = await arrange.PublishAsync(app.CurrentNight, organiser, ct);
            Assert.True(published.IsSuccess, published.Refusal?.Message);
        }

        await app.Services.GetRequiredService<OutboxDispatcher>().DispatchPendingAsync(ct);
        using (var scope = app.Services.CreateScope())
        {
            var phases = await scope.ServiceProvider.GetRequiredService<ISelectionQueries>().GetPhasesAsync(app.CurrentNight, ct);
            Assert.All(phases, p => Assert.Equal(PhaseStateDto.Closed, p.State));
        }

        foreach (var (width, height) in new[] { (1280, 900), (375, 812) })
        {
            var page = await (await app.Browser.NewContextAsync(new() { ViewportSize = new() { Width = width, Height = height } })).NewPageAsync();
            await page.GotoAsync(app.BaseUrl + app.NightPath);
            var pills = page.GetByRole(AriaRole.List, new() { Name = "Phases", Exact = true });
            await Assertions.Expect(pills).ToContainTextAsync("Tables published");
            await Assertions.Expect(pills.Locator("[data-phase=Voting]")).ToHaveTextAsync("Voting closed");
            await Assertions.Expect(pills).Not.ToContainTextAsync("open");
            await Assertions.Expect(pills).Not.ToContainTextAsync("until an organiser closes it");
            await page.Context.CloseAsync();
        }
    }
}
