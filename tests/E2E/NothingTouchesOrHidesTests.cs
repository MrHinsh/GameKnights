using System.Globalization;
using GameKnights.GameNights.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.People.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;
using GameKnights.Workers.Dispatch;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// What the hand check of #113 found cut off, touching, out of view or out of date: each is measured on the page, at the
/// width it was found.
/// </summary>
[Collection(OwnNightsAppCollection.Name)]
public class NothingTouchesOrHidesTests(RunningApp app)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static int _nights;

    private async Task<IPage> OrganiserAsync(string path, int width, int height)
    {
        var page = await (await app.Browser.NewContextAsync(new() { ViewportSize = new() { Width = width, Height = height }, Locale = "en-GB" })).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + "/organiser/audit");
        await page.GetByRole(AriaRole.Button, new() { Name = "Alex Organiser" }).ClickAsync();
        await page.WaitForURLAsync(new System.Text.RegularExpressions.Regex("/organiser/audit$"));
        await page.GotoAsync(app.BaseUrl + path);
        await Assertions.Expect(page.Locator("[data-sheet-live=true], [data-live=true]").First).ToBeAttachedAsync();
        return page;
    }

    private static Task<double> NumberAsync(IPage page, string script) => page.EvaluateAsync<double>(script);

    /// <summary>A Democracy night of its own, its Host call open and one participant coming.</summary>
    private async Task<(GameNightId Night, PersonId Organiser, PersonId Coming)> NightAsync()
    {
        using var scope = app.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var organiser = (await sp.GetRequiredService<IMembershipQueries>().GetOrganisersAsync(Ct))[0];
        var date = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(700 + Interlocked.Increment(ref _nights));
        var opened = await sp.GetRequiredService<IScheduleNights>().CreateOneOffAsync(new OneOffNightRequest(date, new TimeOnly(19, 0), null, "Look", null, null), organiser, Ct);
        Assert.True(opened.IsSuccess, opened.Refusal?.Message);
        await sp.GetRequiredService<OutboxDispatcher>().DispatchPendingAsync(Ct);
        return (opened.Value!.Id, organiser, await SignUpAsync(opened.Value.Id, organiser));
    }

    private async Task<PersonId> SignUpAsync(GameNightId night, PersonId organiser)
    {
        using var scope = app.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var person = (await sp.GetRequiredService<IAddNameOnlyMember>().AddAsync("Look" + Guid.NewGuid().ToString("N")[..6], null, Channel.OpenLink, Ct)).Value!.Id;
        Assert.True((await sp.GetRequiredService<IRegister>().RegisterAsync(night, person, organiser, Channel.Proxy, Ct)).IsSuccess);
        await sp.GetRequiredService<OutboxDispatcher>().DispatchPendingAsync(Ct);
        return person;
    }

    [Fact]
    public async Task The_filters_in_Host_games_stand_apart_as_the_board_draws_them()
    {
        var (night, _, _) = await NightAsync();
        var page = await OrganiserAsync($"{app.ClubLinkPath}/nights/{night.Value}?view=whole-night&host=1", 1280, 800);
        await Assertions.Expect(page.GetByRole(AriaRole.Group, new() { Name = "Filters" }).GetByRole(AriaRole.Button).First).ToBeVisibleAsync();
        Assert.Equal(6, await NumberAsync(page, "() => { const [a, b] = document.querySelectorAll('[aria-label=Filters] .hg-chip'); return b.getBoundingClientRect().left - a.getBoundingClientRect().right; }"));
    }

    [Theory]
    [InlineData(375, 812)]
    [InlineData(1280, 800)]
    public async Task The_Nights_heading_stands_clear_of_its_Help(int width, int height)
    {
        // Two nights: the club link opens a single open night directly, not the list.
        await NightAsync();
        await NightAsync();
        var page = await OrganiserAsync(app.ClubLinkPath, width, height);
        // The page is live while the nights are still being read ("Loading…"): the heading and Help come with them.
        await Assertions.Expect(page.Locator(".nl-help")).ToBeVisibleAsync();
        // NightsList.dc.html draws the Help card closed.
        await Assertions.Expect(page.Locator(".nl-help .help")).ToBeHiddenAsync();
        Assert.InRange(await NumberAsync(page, "() => document.querySelector('.nl-help').getBoundingClientRect().top - document.querySelector('h1').getBoundingClientRect().bottom"), 12, 24);
    }

    [Fact]
    public async Task The_end_of_Games_by_points_scrolls_clear_of_Not_seated()
    {
        var (night, organiser, _) = await NightAsync();
        for (var i = 0; i < 40; i++)
        {
            await SignUpAsync(night, organiser);
        }

        var page = await OrganiserAsync($"/organiser/build-tables?night={night.Value}", 1280, 720);
        await (await BuildTablesPage.ToolAsync(page, "☰ Games by points")).ClickAsync();
        await Assertions.Expect(page.Locator("#games-drawer summary").Filter(new() { HasText = "On paper" })).ToBeVisibleAsync();
        // Its other parts open, the panel is as tall as it gets; both it and the page are then scrolled to their ends.
        await page.Locator("#games-drawer summary").Filter(new() { HasText = "Games to run and points" }).ClickAsync();
        await page.Locator("#games-drawer summary").Filter(new() { HasText = "This night's policies" }).ClickAsync();
        Assert.True(await page.EvaluateAsync<bool>("() => { scrollTo(0, document.documentElement.scrollHeight); const d = document.querySelector('#games-drawer .bw-in'); d.scrollTop = d.scrollHeight; return d.querySelector('.bw-more:last-of-type').getBoundingClientRect().bottom <= document.querySelector('.bw-tray').getBoundingClientRect().top; }"),
            "\"On paper\" is behind Not seated");
    }

    /// <summary>Games by points shows each game's points and first choices whole: nothing runs past its edge, and none of the page's own code shows.</summary>
    [Theory]
    [InlineData(375, 812)]
    [InlineData(1280, 800)]
    public async Task Games_by_points_shows_its_rows_whole(int width, int height)
    {
        var page = await OrganiserAsync("/organiser/build-tables", width, height);
        await (await BuildTablesPage.ToolAsync(page, "☰ Games by points")).ClickAsync();
        var row = page.Locator("#games-drawer .bw-gitem .bw-indent").First;
        await Assertions.Expect(row).ToHaveTextAsync(new System.Text.RegularExpressions.Regex(@"^.+ · \d+ first choices( · Not available: limit of \d+ tables reached)?$"));
        Assert.InRange(await NumberAsync(page, "() => { const d = document.getElementById('games-drawer'), r = d.getBoundingClientRect().left + d.clientWidth; return Math.max(...[...d.querySelectorAll('.bw-pts, .bw-row > :last-child')].map(e => e.getBoundingClientRect().right)) - r; }"), -400, 0);
    }

    [Theory]
    [InlineData(375, 812)]
    [InlineData(1280, 800)]
    public async Task Not_seated_stands_on_the_bottom_with_nothing_showing_under_it(int width, int height)
    {
        var page = await OrganiserAsync("/organiser/build-tables", width, height);
        await Assertions.Expect(page.Locator(".bw-tray")).ToBeVisibleAsync();
        Assert.InRange(await NumberAsync(page, "() => { const bar = document.querySelector('.tabbar'); const top = bar && bar.getClientRects().length ? bar.getBoundingClientRect().top : innerHeight; return top - document.querySelector('.bw-tray').getBoundingClientRect().bottom; }"), -4, 0.5);
    }

    [Fact]
    public async Task Club_settings_shows_the_whole_of_its_times_on_a_phone()
    {
        var page = await OrganiserAsync("/organiser/club", 375, 812);
        foreach (var id in new[] { "cstart", "cend" })
        {
            // As wide as the field would make itself for its own time.
            var short_ = await NumberAsync(page, $"() => {{ const i = document.getElementById('{id}'), c = i.cloneNode(); c.removeAttribute('id'); c.value = i.value; c.style.cssText = 'width:max-content !important;position:absolute'; i.after(c); const d = c.getBoundingClientRect().width - i.getBoundingClientRect().width; c.remove(); return d; }}");
            Assert.True(short_ <= 0.5, $"{id} is {short_.ToString(CultureInfo.InvariantCulture)}px too narrow for its time.");
        }
    }

    [Theory]
    [InlineData(375, 812)]
    [InlineData(1280, 800)]
    public async Task Merging_a_member_asks_where_the_organiser_is_looking(int width, int height)
    {
        using (var scope = app.Services.CreateScope())
        {
            for (var i = 0; i < 12; i++)
            {
                Assert.True((await scope.ServiceProvider.GetRequiredService<IAddNameOnlyMember>().AddAsync($"Aa Merge {width} {i:00}", null, Channel.OpenLink, Ct)).IsSuccess);
            }
        }

        var page = await OrganiserAsync("/organiser/members", width, height);
        var name = $"Aa Merge {width} 00";
        await page.GetByLabel($"Account to merge {name} into").SelectOptionAsync(new SelectOptionValue { Index = 1 });
        var merge = page.GetByRole(AriaRole.Button, new() { Name = $"Merge {name}" });
        await merge.ClickAsync();
        var asks = page.GetByRole(AriaRole.Dialog, new() { NameRegex = new($"^Merge {name} into .+\\?$") });
        await Assertions.Expect(asks).ToContainTextAsync("This can't be undone.");
        await Assertions.Expect(asks.GetByRole(AriaRole.Button, new() { Name = "Yes, merge" })).ToBeInViewportAsync(new() { Ratio = 1 });
        // Focus moves in once the sheet is open and listening for Escape.
        await Assertions.Expect(asks).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Escape");
        await Assertions.Expect(asks).ToHaveCountAsync(0);
        await Assertions.Expect(merge).ToBeFocusedAsync();
    }

    [Fact]
    public async Task Night_control_counts_who_has_picked_as_people_come()
    {
        var (night, organiser, _) = await NightAsync();
        var page = await OrganiserAsync($"/organiser/nights?night={night.Value}", 1280, 800);
        await Assertions.Expect(page.GetByText("0 of 1 have picked")).ToBeVisibleAsync();
        await SignUpAsync(night, organiser);
        await Assertions.Expect(page.GetByText("0 of 2 have picked")).ToBeVisibleAsync();
    }
}
