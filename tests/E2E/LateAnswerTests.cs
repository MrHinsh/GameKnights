using GameKnights.GameNights.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.People.Contracts;
using GameKnights.People.Data;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// A live update and the viewer's own change each read the night again. The answers can arrive in either order, and the page
/// keeps the newer: a late answer never puts back what the viewer has just changed.
/// </summary>
public class LateAnswerTests(RunningApp app) : IClassFixture<RunningApp>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<PersonId> NameAsync(string name)
    {
        using var scope = app.Services.CreateScope();
        return (await scope.ServiceProvider.GetRequiredService<IAddNameOnlyMember>().AddAsync(name, null, Channel.OpenLink, Ct)).Value!.Id;
    }

    private async Task ComingAsync(PersonId person)
    {
        using var scope = app.Services.CreateScope();
        var r = await scope.ServiceProvider.GetRequiredService<IRegister>().RegisterAsync(app.CurrentNight, person, person, Channel.OpenLink, Ct);
        Assert.True(r.IsSuccess, r.Refusal?.Message);
    }

    [Theory]
    [InlineData("guided")]
    [InlineData("whole-night")]
    public async Task An_answer_that_arrives_late_does_not_put_back_what_the_viewer_changed(string view)
    {
        var sheet = view == "whole-night";
        var name = "Late " + view;
        var me = await NameAsync(name);
        await ComingAsync(me);
        var page = await (await app.Browser.NewContextAsync(new() { ViewportSize = new() { Width = 1280, Height = 800 } })).NewPageAsync();
        await page.GotoAsync($"{app.BaseUrl}/attend/remember?link={Uri.EscapeDataString(app.ClubLinkPath[3..])}&person={me.Value}");
        await page.GotoAsync($"{app.BaseUrl}{app.NightPath}?view={view}");
        await Assertions.Expect(page.Locator(sheet ? "[data-sheet-live=true]" : "[data-live=true]").First).ToBeAttachedAsync();
        var mine = sheet ? page.Locator("[data-card=participant].sv-mine") : page.Locator(".np-hero").GetByRole(AriaRole.Button, new() { Name = "Can't come?" });
        await Assertions.Expect(mine).ToBeVisibleAsync();

        // Someone else signs up: the page reads the night again, and that answer, with the viewer still coming, is slow.
        var path = sheet ? $"/api/nights/{app.CurrentNight.Value}/democracy" : $"/api/n/{app.ClubLinkPath[3..]}/nights/{app.CurrentNight.Value}";
        var late = app.Answers.Next(Uri.UnescapeDataString(path));
        var other = await NameAsync("Other " + view);
        await ComingAsync(other);
        await late.WorkedOut;

        if (sheet)
        {
            await mine.GetByRole(AriaRole.Button, new() { NameRegex = new("^Participant") }).ClickAsync();
        }
        else
        {
            await mine.ClickAsync();
        }

        await page.GetByRole(AriaRole.Dialog, new() { Name = "Can't come?" }).GetByRole(AriaRole.Button, new() { Name = "Withdraw from this night" }).ClickAsync();
        await Assertions.Expect(mine).ToHaveCountAsync(0);
        // Their own withdrawal is an update too; let it be read before the slow answer comes, so nothing after puts it right.
        await Task.Delay(3000, Ct);

        late.Deliver();
        await Task.Delay(1000, Ct);
        await Assertions.Expect(mine).ToHaveCountAsync(0);
        if (sheet)
        {
            // Sheet view draws its first cards and "Show more" for the rest.
            await page.GetByRole(AriaRole.Button, new() { Name = "Show more" }).ClickAsync();
        }

        await Assertions.Expect((sheet ? page.Locator("[data-card=participant]").Filter(new() { HasText = "Other " + view }) : page.GetByRole(AriaRole.Row).Filter(new() { HasText = "Other " + view }))).ToBeVisibleAsync();
    }

    /// <summary>
    /// The night stops being shown while Sheet view is open (here, the club link is reset): the next update takes Sheet view away and
    /// says why, and the page goes on working.
    /// </summary>
    [Fact]
    public async Task Sheet_view_whose_night_can_no_longer_be_shown_says_so_and_does_not_break()
    {
        // This browser remembers someone the club no longer has, so each update also asks again for their name: while that
        // answer is on its way the page has no night and Sheet view still stands.
        var gone = await NameAsync("Gone since");
        var page = await (await app.Browser.NewContextAsync(new() { ViewportSize = new() { Width = 1280, Height = 800 } })).NewPageAsync();
        var link = Uri.UnescapeDataString(app.ClubLinkPath[3..]);
        await page.GotoAsync($"{app.BaseUrl}/attend/remember?link={Uri.EscapeDataString(link)}&person={gone.Value}");
        using (var scope = app.Services.CreateScope())
        {
            Assert.Equal(1, await scope.ServiceProvider.GetRequiredService<PeopleDbContext>().People.Where(p => p.Id == gone).ExecuteDeleteAsync(Ct));
        }

        await page.GotoAsync($"{app.BaseUrl}{app.NightPath}?view=whole-night");
        await Assertions.Expect(page.Locator("[data-sheet-live=true]")).ToBeAttachedAsync();
        // Sheet view's own answer to an update from before the reset is slow; the page's comes after it, refused.
        var slow = app.Answers.Next($"/api/nights/{app.CurrentNight.Value}/democracy");
        await ComingAsync(await NameAsync("Before the reset"));
        await slow.WorkedOut;
        using (var scope = app.Services.CreateScope())
        {
            var organiser = (await scope.ServiceProvider.GetRequiredService<IMembershipQueries>().GetOrganisersAsync(Ct))[0];
            Assert.True((await scope.ServiceProvider.GetRequiredService<IClubLink>().ResetAsync(organiser, Ct)).IsSuccess);
        }

        var late = app.Answers.Next($"/api/n/{link}/my-name");
        await ComingAsync(await NameAsync("After the reset"));
        await late.WorkedOut;
        await Task.Delay(1000, Ct);
        slow.Deliver();
        await Task.Delay(1000, Ct);
        await Assertions.Expect(page.Locator("#blazor-error-ui")).ToBeHiddenAsync();
        late.Deliver();
        await Assertions.Expect(page.Locator("[data-sheet]")).ToHaveCountAsync(0);
        await Assertions.Expect(page.Locator(".problem[role=alert]").First).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("#blazor-error-ui")).ToBeHiddenAsync();
    }
}