using GameKnights.People.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;
using GameKnights.GameNights.Contracts;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// My picks saves a tap on the ballot as it is now. When that can't be read there is nothing to make the change on: the tap is
/// taken back and the page says why, as Sheet view does, and what was chosen elsewhere is not written over (#113).
/// </summary>
public class PicksThatCannotBeReadTests(RunningApp app) : IClassFixture<RunningApp>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_tap_on_picks_that_cannot_be_read_is_taken_back_and_saves_nothing()
    {
        PersonId me;
        GameId elsewhere;
        using (var scope = app.Services.CreateScope())
        {
            var sp = scope.ServiceProvider;
            me = (await sp.GetRequiredService<IAddNameOnlyMember>().AddAsync("Two tabs", null, Channel.OpenLink, Ct)).Value!.Id;
            Assert.True((await sp.GetRequiredService<IRegister>().RegisterAsync(app.CurrentNight, me, me, Channel.OpenLink, Ct)).IsSuccess);
        }

        var link = Uri.UnescapeDataString(app.ClubLinkPath[3..]);
        var page = await (await app.Browser.NewContextAsync(new() { ViewportSize = new() { Width = 375, Height = 812 } })).NewPageAsync();
        await page.GotoAsync($"{app.BaseUrl}/attend/remember?link={Uri.EscapeDataString(link)}&person={me.Value}");
        await page.GotoAsync($"{app.BaseUrl}{app.NightPath}/picks/{me.Value}");
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        var pick = page.GetByRole(AriaRole.Group, new() { Name = "Your choice for Pandemic" }).GetByRole(AriaRole.Button).First;
        await Assertions.Expect(pick).ToHaveAttributeAsync("aria-pressed", "false");

        // Another tab picks a different game, which this page has not read.
        using (var scope = app.Services.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var games = await sp.GetRequiredService<ISelectionQueries>().GetOfferedGamesAsync(app.CurrentNight, Ct);
            var pandemic = await page.GetByRole(AriaRole.Group, new() { Name = "Your choice for Pandemic" }).CountAsync();
            Assert.Equal(1, pandemic);
            var library = sp.GetRequiredService<GameKnights.Library.Contracts.IGameQueries>();
            elsewhere = default;
            foreach (var g in games)
            {
                if ((await library.GetAsync(g.GameId, Ct))!.Name != "Pandemic")
                {
                    elsewhere = g.GameId;
                    break;
                }
            }

            Assert.True((await sp.GetRequiredService<IRankOfferedGames>().CastAsync(app.CurrentNight, me, [elsewhere], [], [], me, Channel.OpenLink, Ct)).IsSuccess);
        }

        app.Answers.RefuseNext($"/api/n/{link}/nights/{app.CurrentNight.Value}/ballots/{me.Value}", "Your picks could not be read just now.");
        await pick.ClickAsync();

        await Assertions.Expect(page.GetByRole(AriaRole.Alert)).ToHaveTextAsync("Your picks could not be read just now.");
        await Assertions.Expect(pick).ToHaveAttributeAsync("aria-pressed", "false");
        Assert.Equal([elsewhere], await StoredAsync(me));

        // Tapped again it is read and saved: the other tab's pick stays and this one is added after it.
        await pick.ClickAsync();
        await Assertions.Expect(pick).ToHaveAttributeAsync("aria-pressed", "true");
        await Assertions.Expect(page.GetByRole(AriaRole.Alert)).ToHaveCountAsync(0);
        var stored = await StoredAsync(me);
        Assert.Equal(2, stored.Count);
        Assert.Equal(elsewhere, stored[0]);
    }

    private async Task<IReadOnlyList<GameId>> StoredAsync(PersonId person)
    {
        using var scope = app.Services.CreateScope();
        return (await scope.ServiceProvider.GetRequiredService<ISelectionQueries>().GetBallotAsync(app.CurrentNight, person, Ct))!.Ranks;
    }
}
