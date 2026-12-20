using System.Text.RegularExpressions;
using GameKnights.Membership.Contracts;
using GameKnights.Selection.Contracts;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// My picks when voting closes while the page is open (#101 blind review): a save that fails takes the change back and
/// shows why; once the page knows voting is closed, Pick, OK and Not for me cannot be pressed. On its own sample club,
/// as it closes voting.
/// </summary>
public class PicksWhenVotingClosesTests(RunningApp app) : IClassFixture<RunningApp>
{
    [Fact]
    public async Task A_failed_save_takes_the_change_back_and_closed_voting_disables_the_choices()
    {
        var ct = TestContext.Current.CancellationToken;
        var page = await (await app.Browser.NewContextAsync(new() { ViewportSize = new() { Width = 375, Height = 812 } })).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + app.NightPath);
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        await JoinStep.AddNameAndPickAsync(page, "Latecomer");
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1, NameRegex = new Regex("^My picks") })).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();

        // Voting closes while the page is open.
        using (var scope = app.Services.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var organiser = (await sp.GetRequiredService<IMembershipQueries>().GetOrganisersAsync(ct))[0];
            var phases = sp.GetRequiredService<IControlPhases>();
            await phases.CloseAsync(app.CurrentNight, "HostCall", organiser, ct);
            await phases.CloseAsync(app.CurrentNight, "Voting", organiser, ct);
        }

        var pick = page.GetByRole(AriaRole.Group, new() { Name = "Your choice for Pandemic" }).GetByRole(AriaRole.Button).First;
        await pick.ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Alert)).ToBeVisibleAsync();
        await Assertions.Expect(pick).ToHaveAttributeAsync("aria-pressed", "false");
        await Assertions.Expect(page.GetByText("No picks yet.")).ToBeAttachedAsync();

        // Read again, the page knows voting is closed: the choices cannot be pressed.
        await page.ReloadAsync();
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        var choices = page.GetByRole(AriaRole.Group, new() { Name = "Your choice for Pandemic" });
        await Assertions.Expect(choices).ToBeVisibleAsync();
        await Assertions.Expect(choices.GetByRole(AriaRole.Button).First).ToBeVisibleAsync();
        foreach (var button in await choices.GetByRole(AriaRole.Button).AllAsync())
        {
            if (!(await button.InnerTextAsync()).StartsWith("who", StringComparison.Ordinal))
            {
                await Assertions.Expect(button).ToBeDisabledAsync();
            }
        }
    }
}
