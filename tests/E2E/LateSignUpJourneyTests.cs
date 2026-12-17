using GameKnights.Membership.Contracts;
using GameKnights.Selection.Contracts;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// Sign-up does not close when Voting closes (FR-001; NM-8): a newcomer adds their name through the club
/// link after Voting has closed, comes with no picks, and is on the list for table building. Runs on its
/// own sample club, as it closes voting.
/// </summary>
public class LateSignUpJourneyTests(RunningApp app) : IClassFixture<RunningApp>
{
    [Fact]
    public async Task A_newcomer_signs_up_after_voting_closes_with_no_picks()
    {
        var ct = TestContext.Current.CancellationToken;
        using (var scope = app.Services.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var organiser = (await sp.GetRequiredService<IMembershipQueries>().GetOrganisersAsync(ct))[0];
            var phases = sp.GetRequiredService<IControlPhases>();
            await phases.CloseAsync(app.CurrentNight, PhaseKindDto.HostCall, organiser, ct);
            await phases.CloseAsync(app.CurrentNight, PhaseKindDto.Voting, organiser, ct);
        }

        var page = await (await app.Browser.NewContextAsync(new() { ViewportSize = new() { Width = 390, Height = 844 } })).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + app.NightPath);
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        await JoinStep.AddNameAsync(page, "Robin");

        await Assertions.Expect(page.GetByText("Robin added. Voting has closed, so you come with no picks")).ToBeAttachedAsync();
        await JoinStep.ShowPeopleAsync(page);
        // Board 1c: on a phone each person coming is one row of the list, name and picks.
        var robin = page.Locator(".gn-people > li").Filter(new() { HasText = "Robin" });
        await Assertions.Expect(robin).ToContainTextAsync("no picks yet");
    }
}
