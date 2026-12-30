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

        // A pick is made while voting is open, and its save is still on its way when voting closes. The page hears of the
        // closing by itself, so a tap made after it could find the choices disabled already, and nothing would be refused.
        var link = Uri.UnescapeDataString(app.ClubLinkPath[3..]);
        var me = Guid.Parse(new Uri(page.Url).Segments[^1]);
        var save = app.Answers.NextSave($"/api/n/{link}/nights/{app.CurrentNight.Value}/ballots/{me}");
        var pick = page.GetByRole(AriaRole.Group, new() { Name = "Your choice for Pandemic" }).GetByRole(AriaRole.Button).First;
        await pick.ClickAsync();
        await save.WorkedOut;
        await Assertions.Expect(pick).ToHaveAttributeAsync("aria-pressed", "true");

        using (var scope = app.Services.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var organiser = (await sp.GetRequiredService<IMembershipQueries>().GetOrganisersAsync(ct))[0];
            var phases = sp.GetRequiredService<IControlPhases>();
            await phases.CloseAsync(app.CurrentNight, "HostCall", organiser, ct);
            await phases.CloseAsync(app.CurrentNight, "Voting", organiser, ct);
        }

        // The open page hears that voting has closed, and disables the choice without being read again.
        await Assertions.Expect(pick).ToBeDisabledAsync();

        // The save reaches the API with voting closed: refused, the change is taken back and the page says why.
        save.Deliver();
        await Assertions.Expect(page.GetByRole(AriaRole.Alert)).ToHaveTextAsync("Voting has closed for this game night.");
        await Assertions.Expect(pick).ToHaveAttributeAsync("aria-pressed", "false");
        await Assertions.Expect(page.GetByText("No picks yet.")).ToBeAttachedAsync();

        // Read again, the page still knows voting is closed: none of the choices can be pressed.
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
