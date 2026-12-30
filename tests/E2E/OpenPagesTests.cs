using GameKnights.GameNights.Contracts;
using GameKnights.People.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// What the pages left open on a night cost everyone else. Each reads the whole night again at every update, so a page that
/// reads once for each of several updates together, times everyone looking, keeps the server from answering anyone, and a page
/// just opened waits seconds before its buttons work.
/// </summary>
public class OpenPagesTests(RunningApp app) : IClassFixture<RunningApp>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>
    /// Updates that come while the page is still reading for an earlier one are read together, once, after it. Each on a night
    /// of its own: a page closed with its browser stays with the server for a while, still reading the night it was on.
    /// </summary>
    [Theory]
    [InlineData("guided")]
    [InlineData("whole-night")]
    public async Task Updates_that_come_while_the_night_is_being_read_are_read_together(string view)
    {
        var sheet = view == "whole-night";
        var night = await NightAsync(sheet ? 311 : 310);
        for (var i = 1; i <= 8; i++)
        {
            await SignUpAsync(night, $"Here {i} {view}");
        }

        await DeliveredAsync();
        var page = await (await app.Browser.NewContextAsync(new() { ViewportSize = new() { Width = 1280, Height = 800 } })).NewPageAsync();
        await page.GotoAsync($"{app.BaseUrl}{app.ClubLinkPath}/nights/{night.Value}?view={view}");
        await Assertions.Expect(page.Locator(sheet ? "[data-sheet-live=true]" : "[data-live=true]").First).ToBeAttachedAsync();
        await Assertions.Expect(sheet ? page.Locator("[data-card=participant]").First : page.Locator(".np-hero")).ToBeVisibleAsync();

        var path = sheet ? $"/api/nights/{night.Value}/democracy" : $"/api/n/{Uri.UnescapeDataString(app.ClubLinkPath[3..])}/nights/{night.Value}";
        var first = app.Answers.Next(path);
        await SignUpAsync(night, "First " + view);
        await first.WorkedOut;

        var before = app.Answers.Asked(path);
        for (var i = 1; i <= 5; i++)
        {
            await SignUpAsync(night, $"Then {i} {view}");
        }

        await DeliveredAsync();
        await Task.Delay(1000, Ct);
        Assert.Equal(before, app.Answers.Asked(path));

        // Then once for all five, and the page shows the last of them.
        first.Deliver();
        if (sheet)
        {
            // Six cards at a time: open them all, once the count says Sheet view has read all five.
            int coming;
            using (var scope = app.Services.CreateScope())
            {
                coming = (await scope.ServiceProvider.GetRequiredService<IGameNightQueries>().GetRegistrationsAsync(night, Ct)).Count;
            }

            await Assertions.Expect(page.Locator(".sv-more-note")).ToContainTextAsync($"of {coming}");
            for (var shown = 6; shown < coming; shown += 6)
            {
                await page.GetByRole(AriaRole.Button, new() { Name = "Show more" }).ClickAsync();
                await Assertions.Expect(page.Locator("[data-card=participant]")).ToHaveCountAsync(Math.Min(shown + 6, coming));
            }
        }

        await Assertions.Expect(sheet
            ? page.Locator("[data-card=participant]").Filter(new() { HasText = "Then 5 " + view })
            : page.GetByRole(AriaRole.Row).Filter(new() { HasText = "Then 5 " + view })).ToBeVisibleAsync();
        await Task.Delay(1000, Ct);
        Assert.Equal(before + 1, app.Answers.Asked(path));
    }

    /// <summary>
    /// A finished test leaves no page open in the browser it shares: whichever case runs second would find the first's. Each
    /// ends on the thread that reads the browser's answers, where waiting for a page to close would wait for ever.
    /// </summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task A_finished_test_leaves_no_page_open(int run)
    {
        for (var waited = 0; app.Browser.Contexts.Count > 0 && waited < 5000; waited += 50)
        {
            await Task.Delay(50, Ct); // the last test's pages are closing
        }

        Assert.Empty(app.Browser.Contexts);
        var page = await (await app.Browser.NewContextAsync()).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + app.NightPath);
        var said = new TaskCompletionSource(); // goes on where the browser's answer is read
        page.Console += (_, m) => { if (m.Text == $"run {run}") { said.TrySetResult(); } };
        await page.EvaluateAsync("run => { setTimeout(() => console.log('run ' + run), 200); }", run);
        await said.Task;
    }

    private async Task<GameNightId> NightAsync(int daysAhead)
    {
        GameNightId night;
        using (var scope = app.Services.CreateScope())
        {
            var organiser = (await scope.ServiceProvider.GetRequiredService<GameKnights.Membership.Contracts.IMembershipQueries>().GetOrganisersAsync(Ct))[0];
            var opened = await scope.ServiceProvider.GetRequiredService<IScheduleNights>().CreateOneOffAsync(
                new OneOffNightRequest(DateOnly.FromDateTime(DateTime.UtcNow).AddDays(daysAhead), new TimeOnly(19, 0), null, "Open pages", null, null), organiser, Ct);
            Assert.True(opened.IsSuccess, opened.Refusal?.Message);
            night = opened.Value!.Id;
        }

        await DeliveredAsync(); // its phases are set up
        return night;
    }

    private async Task SignUpAsync(GameNightId night, string name)
    {
        using var scope = app.Services.CreateScope();
        var person = (await scope.ServiceProvider.GetRequiredService<IAddNameOnlyMember>().AddAsync(name, null, Channel.OpenLink, Ct)).Value!.Id;
        var r = await scope.ServiceProvider.GetRequiredService<IRegister>().RegisterAsync(night, person, person, Channel.OpenLink, Ct);
        Assert.True(r.IsSuccess, r.Refusal?.Message);
    }

    /// <summary>Every event so far has reached the open pages.</summary>
    private Task<int> DeliveredAsync() => app.Services.GetRequiredService<GameKnights.Workers.Dispatch.OutboxDispatcher>().DispatchPendingAsync(Ct);
}