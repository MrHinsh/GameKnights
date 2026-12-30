using GameKnights.GameNights.Contracts;
using GameKnights.People.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// #45: a page listens before it first reads, so an update can be read, and fail, while the page's own first answer is still on
/// its way. That answer is then all the page has, and shows when it comes.
/// </summary>
public class FailedUpdateWhileOpeningTests(RunningApp app) : IClassFixture<RunningApp>
{
    private const string Busy = "Too busy just now.";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>Each page reads an address of its own, so no page of another case takes its answers.</summary>
    [Theory]
    [InlineData("night")]
    [InlineData("nights")]
    [InlineData("control")]
    public async Task A_failed_update_does_not_take_the_place_of_the_first_answer(string which)
    {
        var night = app.CurrentNight.Value;
        var nights = $"/api/n/{Uri.UnescapeDataString(app.ClubLinkPath[3..])}/nights";
        var (address, read, content) = which switch
        {
            "night" => (app.NightPath + "?view=guided", $"{nights}/{night}", ".np-hero"),
            "nights" => (app.ClubLinkPath, nights, ".nl-card"),
            _ => ("/organiser/nights?night=" + night, "/api/night-control", ".night-grid"),
        };

        var page = await (await app.Browser.NewContextAsync(new() { ViewportSize = new() { Width = 1280, Height = 800 } })).NewPageAsync();
        if (which == "control")
        {
            await page.GotoAsync(app.BaseUrl + "/organiser/nights");
            await page.GetByRole(AriaRole.Button, new() { Name = "Alex Organiser" }).ClickAsync();
            await Assertions.Expect(page.Locator("[data-live=true]").First).ToBeAttachedAsync();
            await ClaimStep.AnswerNoneAsync(page, app.BaseUrl);
        }

        await page.GotoAsync(app.BaseUrl + address);
        await Assertions.Expect(page.Locator("[data-live=true]").First).ToBeAttachedAsync();
        await Assertions.Expect(page.Locator(content).First).ToBeVisibleAsync();
        await Task.Delay(1000, Ct);

        // The first draw on the server reads it too, and is let through.
        app.Answers.Next(read).Deliver();
        var first = app.Answers.Next(read);
        await page.ReloadAsync();
        await first.WorkedOut;
        app.Answers.RefuseNext(read, Busy);
        using (var scope = app.Services.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var person = (await sp.GetRequiredService<IAddNameOnlyMember>().AddAsync("Signs up for " + which, null, Channel.OpenLink, Ct)).Value!.Id;
            Assert.True((await sp.GetRequiredService<IRegister>().RegisterAsync(app.CurrentNight, person, person, Channel.OpenLink, Ct)).IsSuccess);
        }

        var problem = page.Locator(".problem").Filter(new() { HasText = Busy });
        await Assertions.Expect(problem).ToBeVisibleAsync(new() { Timeout = 15000 });
        first.Deliver();
        await Assertions.Expect(page.Locator(content).First).ToBeVisibleAsync();
        await Assertions.Expect(problem).ToHaveCountAsync(0);
    }
}
