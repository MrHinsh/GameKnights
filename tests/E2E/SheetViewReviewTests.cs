using System.Text.RegularExpressions;
using GameKnights.GameNights.Contracts;
using GameKnights.Host.Persistence;
using GameKnights.Membership.Contracts;
using GameKnights.People.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// Sheet view as its board draws it and as FR-005, FR-007, FR-008 and the spec's edge cases say (#113): the view
/// line keeps the view and says when it can't, a closed phase's cells open a read-only popup, a name given on the way in
/// is known on the sheet, and the columns, cards and hero match SheetView.dc.html.
/// </summary>
[Collection(AppCollection.Name)]
public class SheetViewReviewTests(RunningApp app)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public static TheoryData<int, int> Sizes => new() { { 390, 844 }, { 1280, 800 } };

    private async Task<T> UseAsync<T>(Func<IServiceProvider, Task<T>> use)
    {
        using var scope = app.Services.CreateScope();
        return await use(scope.ServiceProvider);
    }

    private Task<PersonId> OrganiserAsync() => UseAsync(async sp => (await sp.GetRequiredService<IMembershipQueries>().GetOrganisersAsync(Ct))[0]);

    private async Task<IPage> PageAsync(int width, int height) =>
        await (await app.Browser.NewContextAsync(new() { ViewportSize = new() { Width = width, Height = height }, IsMobile = width < 768, HasTouch = width < 768 })).NewPageAsync();

    private static Task SheetAsync(IPage page) => Assertions.Expect(page.Locator("[data-sheet-live=true]")).ToBeAttachedAsync();

    /// <summary>Dana, signed in; or a new name-only member this browser remembers. Coming to the current night or not.</summary>
    private async Task<(IPage Page, PersonId Person)> KnownAsync(int width, int height, bool signedIn, bool coming)
    {
        var page = await PageAsync(width, height);
        PersonId person;
        if (signedIn)
        {
            await page.GotoAsync(app.BaseUrl + "/me");
            await page.GetByRole(AriaRole.Button, new() { Name = "Dana Player" }).ClickAsync();
            await Assertions.Expect(page.Locator("[data-live=true]").First).ToBeAttachedAsync();
            await ClaimStep.AnswerNoneAsync(page, app.BaseUrl);
            person = await UseAsync(async sp => (await sp.GetRequiredService<IPeopleQueries>().GetAccountsAsync(Ct)).Single(p => p.DisplayName == "Dana Player").Id);
        }
        else
        {
            person = await UseAsync(async sp => (await sp.GetRequiredService<IAddNameOnlyMember>().AddAsync("Rev" + Guid.NewGuid().ToString("N")[..6], null, Channel.OpenLink, Ct)).Value!.Id);
            await page.GotoAsync($"{app.BaseUrl}/attend/remember?link={Uri.EscapeDataString(app.ClubLinkPath[3..])}&person={person.Value}&returnUrl=%2F");
        }

        if (coming)
        {
            var organiser = await OrganiserAsync();
            await UseAsync(async sp => await sp.GetRequiredService<IRegister>().RegisterAsync(app.CurrentNight, person, organiser, Channel.Proxy, Ct));
        }

        return (page, person);
    }

    private Task<bool> KeepAsync(PersonId person, NightPresentation view) => UseAsync(async sp => (await sp.GetRequiredService<INightPresentations>().SetAsync(person, view, Ct)).IsSuccess);

    private Task<NightPresentation?> KeptAsync(PersonId person) => UseAsync(sp => sp.GetRequiredService<INightPresentations>().GetAsync(person, Ct));

    [Theory]
    [InlineData(390, 844, true)]
    [InlineData(390, 844, false)]
    [InlineData(1280, 800, true)]
    [InlineData(1280, 800, false)]
    public async Task Choosing_Night_page_on_the_view_line_keeps_it_for_the_next_visit(int width, int height, bool signedIn)
    {
        var (page, person) = await KnownAsync(width, height, signedIn, coming: false);
        try
        {
            await KeepAsync(person, NightPresentation.WholeNight);
            await page.GotoAsync(app.BaseUrl + app.NightPath);
            await SheetAsync(page);

            await page.Locator("[data-view-line]").GetByRole(AriaRole.Button, new() { Name = "Night page" }).ClickAsync();
            await Assertions.Expect(page.Locator(".np-main")).ToBeVisibleAsync();
            Assert.Equal(NightPresentation.Guided, await KeptAsync(person));

            // A new visit, with no view in the address, opens in it; so does a reload.
            await page.GotoAsync(app.BaseUrl + app.NightPath);
            await Assertions.Expect(page.Locator("[data-live=true]").First).ToBeAttachedAsync();
            await page.ReloadAsync();
            await Assertions.Expect(page.Locator(".np-main")).ToBeVisibleAsync();
            await Assertions.Expect(page.Locator("[data-sheet]")).ToHaveCountAsync(0);
        }
        finally
        {
            await KeepAsync(person, NightPresentation.Guided);
        }
    }

    /// <summary>A view that can't be kept says why and the page stays, both ways; feedback sent before the view could be kept is not sent again on the next try.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_view_that_cant_be_kept_says_so_and_does_not_switch(bool signedIn)
    {
        var (page, person) = await KnownAsync(1280, 800, signedIn, coming: false);
        var maintenance = app.Services.GetRequiredService<Maintenance>();
        var answer = "Kept once " + Guid.NewGuid().ToString("N");
        async Task<int> SentAsync() => (await UseAsync(sp => sp.GetRequiredService<IAppFeedbackQueries>().ListAsync(null, null, Ct))).Count(f => f.Answer == answer);
        try
        {
            await page.GotoAsync(app.BaseUrl + app.NightPath + "?view=whole-night");
            await SheetAsync(page);
            await using (maintenance.Enter())
            {
                await page.Locator("[data-view-line]").GetByRole(AriaRole.Button, new() { Name = "Night page" }).ClickAsync();
                await Assertions.Expect(page.GetByRole(AriaRole.Alert)).ToBeVisibleAsync();
                await Assertions.Expect(page.Locator("[data-sheet]")).ToBeVisibleAsync();
            }

            await page.Locator("[data-view-line]").GetByRole(AriaRole.Button, new() { Name = "Night page" }).ClickAsync();
            await Assertions.Expect(page.Locator(".np-main")).ToBeVisibleAsync();

            await page.Locator("[data-view-line]").GetByRole(AriaRole.Button, new() { Name = "Sheet view" }).ClickAsync();
            var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "How can we make the app better?" });
            await using (maintenance.Enter())
            {
                await dialog.GetByRole(AriaRole.Button, new() { Name = "Just switch" }).ClickAsync();
                await Assertions.Expect(dialog.GetByRole(AriaRole.Alert)).ToBeVisibleAsync();
                await Assertions.Expect(page.Locator("[data-sheet]")).ToHaveCountAsync(0);
            }

            await dialog.GetByRole(AriaRole.Textbox).FillAsync(answer);
            if (!signedIn)
            {
                // The feedback goes and only the view fails (a name-only member's two calls are the browser's own): the next try keeps the view alone.
                await page.RouteAsync("**/api/me/night-presentation", r => r.AbortAsync());
                await dialog.GetByRole(AriaRole.Button, new() { Name = "Send and switch" }).ClickAsync();
                await Assertions.Expect(dialog.GetByRole(AriaRole.Alert)).ToHaveTextAsync("Couldn't change your view. Try again.");
                Assert.Equal(1, await SentAsync());
                await page.UnrouteAsync("**/api/me/night-presentation");
            }

            await dialog.GetByRole(AriaRole.Button, new() { Name = "Send and switch" }).ClickAsync();
            await Assertions.Expect(page.Locator("[data-sheet]")).ToBeVisibleAsync();
            Assert.Equal(1, await SentAsync());
        }
        finally
        {
            await KeepAsync(person, NightPresentation.Guided);
        }
    }

    [Fact]
    public async Task A_visitor_who_names_themself_to_send_feedback_is_known_on_the_sheet_and_can_pick()
    {
        var page = await PageAsync(390, 844);
        await page.GotoAsync(app.BaseUrl + app.NightPath + "?view=guided");
        await Assertions.Expect(page.Locator("[data-live=true]").First).ToBeAttachedAsync();
        await page.Locator("[data-view-line]").GetByRole(AriaRole.Button, new() { Name = "Sheet view" }).ClickAsync();
        var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "How can we make the app better?" });
        await dialog.GetByRole(AriaRole.Textbox).FillAsync("Named on the way");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Send and switch" }).ClickAsync();
        var name = "Way" + Guid.NewGuid().ToString("N")[..6];
        await JoinStep.NewAsync(page.GetByRole(AriaRole.Dialog, new() { Name = "Join name" }), name);

        await Assertions.Expect(page.Locator("[data-me-line]")).ToHaveTextAsync($"You're {name} on this device. Not you? Forget me on this device");
        await page.GetByRole(AriaRole.Button, new() { Name = "+ Attending this week" }).ClickAsync();
        var mine = page.Locator("[data-mine=true]");
        await Assertions.Expect(mine).ToContainTextAsync(name);

        // Their own save goes through: this session forwards the name it was given.
        await mine.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^1st Choice") }).ClickAsync();
        var choice = page.GetByRole(AriaRole.Dialog, new() { Name = "Your 1st choice" });
        await choice.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Choose ") }).First.ClickAsync();
        await Assertions.Expect(choice.GetByRole(AriaRole.Button, new() { Name = "1st ✓" })).ToBeVisibleAsync();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task The_Night_page_shows_a_name_only_reserve_as_one_after_a_reload(bool phone)
    {
        var organiser = await OrganiserAsync();
        var (page, person) = await KnownAsync(phone ? 390 : 1280, phone ? 844 : 800, signedIn: false, coming: false);
        try
        {
            await UseAsync(async sp =>
            {
                var limit = (await sp.GetRequiredService<IGameNightQueries>().GetAsync(app.CurrentNight, Ct))!.Registered;
                Assert.True((await sp.GetRequiredService<IScheduleNights>().ChangeAsync(app.CurrentNight, new NightChange(Capacity: limit), organiser, Ct)).IsSuccess);
                Assert.True((await sp.GetRequiredService<IRegister>().WaitForPlaceAsync(app.CurrentNight, person, organiser, Channel.Proxy, Ct)).IsSuccess);
                return true;
            });
            await page.GotoAsync(app.BaseUrl + app.NightPath + "?view=guided");
            await page.ReloadAsync();
            await Assertions.Expect(page.Locator("[data-reserve]")).ToContainTextAsync("You're on the Reserves List");
            await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Leave the Reserves List" })).ToBeVisibleAsync();
            await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "+ Join the reserves" })).ToHaveCountAsync(0);
        }
        finally
        {
            await UseAsync(async sp =>
            {
                await sp.GetRequiredService<IRegister>().WithdrawAsync(app.CurrentNight, person, organiser, Channel.Proxy, Ct);
                return (await sp.GetRequiredService<IScheduleNights>().ChangeAsync(app.CurrentNight, new NightChange(Capacity: 0), organiser, Ct)).IsSuccess;
            });
        }
    }

    [Theory]
    [MemberData(nameof(Sizes))]
    public async Task Once_voting_and_nominations_close_your_cells_open_read_only_popups_that_say_why(int width, int height)
    {
        var organiser = await OrganiserAsync();
        var page = await PageAsync(width, height);
        await page.GotoAsync(app.BaseUrl + "/me");
        await page.GetByRole(AriaRole.Button, new() { Name = "Casey Host" }).ClickAsync();
        await Assertions.Expect(page.Locator("[data-live=true]").First).ToBeAttachedAsync();
        await ClaimStep.AnswerNoneAsync(page, app.BaseUrl);
        await UseAsync(async sp => (await sp.GetRequiredService<IControlPhases>().CloseAsync(app.CurrentNight, "Voting", organiser, Ct)).IsSuccess);
        try
        {
            await page.GotoAsync(app.BaseUrl + app.NightPath + "?view=whole-night");
            await SheetAsync(page);
            var mine = page.Locator("[data-mine=true]");
            // The cells lose their ▾ (SheetView.dc.html, Picking).
            await Assertions.Expect(mine.Locator(".sv-ed:not(.sv-t)")).ToHaveCountAsync(0);
            // Your name keeps its own: you can still say you can't come.
            await Assertions.Expect(mine.Locator(".sv-ed.sv-t")).ToHaveCountAsync(1);

            foreach (var (cell, title) in new[] { ("^2nd Choice", "Your 2nd choice"), ("^Also happy to play", "Also happy to play") })
            {
                await mine.GetByRole(AriaRole.Button, new() { NameRegex = new Regex(cell) }).ClickAsync();
                var popup = page.GetByRole(AriaRole.Dialog, new() { Name = title });
                await Assertions.Expect(popup.Locator("[data-read-only]")).ToHaveTextAsync("Picking is closed until an organiser opens it.");
                foreach (var act in await popup.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^(Choose |Clear|OK)") }).AllAsync())
                {
                    await Assertions.Expect(act).ToBeDisabledAsync();
                }

                await popup.GetByRole(AriaRole.Button, new() { Name = "Close" }).ClickAsync();
            }

            await page.Locator("[data-card=host].sv-mine button").First.ClickAsync();
            var host = page.GetByRole(AriaRole.Dialog, new() { Name = "Game 1" });
            await Assertions.Expect(host.Locator("[data-read-only]")).ToHaveTextAsync("Offering has closed, so no game can be added or changed.");
            await Assertions.Expect(host.GetByLabel("Game name or BoardGameGeek link")).ToHaveCountAsync(0);
        }
        finally
        {
            await UseAsync(async sp => (await sp.GetRequiredService<IControlPhases>().ReopenAsync(app.CurrentNight, "Voting", null, organiser, Ct)).IsSuccess);
        }
    }

    [Theory]
    [MemberData(nameof(Sizes))]
    public async Task The_columns_cards_and_your_own_cells_are_laid_out_as_the_board_draws_them(int width, int height)
    {
        var (page, _) = await KnownAsync(width, height, signedIn: false, coming: true);
        await page.GotoAsync(app.BaseUrl + app.NightPath + "?view=whole-night");
        await SheetAsync(page);

        // The hero is the Night page's, facts only: no button or link in it.
        await Assertions.Expect(page.Locator(".np-hero[data-sheet-hero] .np-phase")).ToContainTextAsync("Voting open");
        Assert.Equal(0, await page.Locator("[data-sheet-hero] button, [data-sheet-hero] a").CountAsync());
        await Assertions.Expect(page.Locator(".sv-help summary")).ToHaveTextAsync("Help · Sheet view");

        // Each column is its theme role from top to bottom, and every card is on --bar.
        var colours = await page.EvaluateAsync<bool>("""
            () => {
              const role = n => { const e = document.createElement('i'); e.style.background = `var(${n})`; document.body.append(e); const c = getComputedStyle(e).backgroundColor; e.remove(); return c; };
              const bg = e => getComputedStyle(e).backgroundColor;
              return Object.entries({ host: '--accent', vote: '--accent-2', tabl: '--surface', links: '--bar' }).every(([k, r]) => bg(document.querySelector('.sv-' + k)) === role(r))
                && [...document.querySelectorAll('[data-card]')].every(c => bg(c) === role('--bar'));
            }
            """);
        Assert.True(colours, "A column or a card is not in its board's theme role.");

        // Card 02 is level across the first three columns, and every card is seven rows of one height.
        var tops = await page.EvaluateAsync<double[]>("() => ['host', 'participant', 'table'].map(k => document.querySelectorAll(`[data-card=${k}]`)[1].getBoundingClientRect().top)");
        Assert.All(tops, t => Assert.Equal(tops[0], t, 1.0));
        var row = width < 768 ? 34 : 38;
        var heights = await page.EvaluateAsync<double[]>("() => [...document.querySelectorAll('[data-card=host], [data-card=participant], [data-card=table]')].map(c => c.getBoundingClientRect().height)");
        Assert.All(heights, h => Assert.Equal(row * 7, h, 1.0));

        // Your own cells keep to their rows (they are buttons) and carry the ▾.
        var cells = await page.EvaluateAsync<double[]>("() => [...document.querySelectorAll('[data-mine=true] .sv-r')].map(c => c.getBoundingClientRect().height)");
        Assert.Equal(4, cells.Length);
        Assert.All(cells, h => Assert.Equal(row, h, 1.0));
        Assert.Contains("▾", await page.EvaluateAsync<string>("() => getComputedStyle(document.querySelector('[data-mine=true] .sv-ed.sv-r > span:last-child'), '::after').content"), StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(Sizes))]
    public async Task Once_you_give_your_name_the_sheet_scrolls_to_your_own_card(int width, int height)
    {
        var page = await PageAsync(width, height);
        await page.GotoAsync(app.BaseUrl + app.NightPath + "?view=whole-night");
        await SheetAsync(page);
        await page.GetByRole(AriaRole.Button, new() { Name = "+ Attending this week" }).ClickAsync();
        await JoinStep.NewAsync(page.GetByRole(AriaRole.Dialog, new() { Name = "Join name" }), "Scr" + Guid.NewGuid().ToString("N")[..6]);
        await Assertions.Expect(page.Locator("[data-mine=true]")).ToBeInViewportAsync(new() { Ratio = 0.9f });
        // The button that asked for the name has gone, so the keyboard goes on from the card it made.
        await Assertions.Expect(page.Locator("[data-mine=true] button").First).ToBeFocusedAsync();
        Assert.False(await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth > document.documentElement.clientWidth"));
    }

    /// <summary>On a phone the words sit beside their box, as drawn, not under it.</summary>
    [Fact]
    public async Task On_a_phone_the_Democracy_settings_words_sit_beside_their_boxes()
    {
        var page = await PageAsync(390, 844);
        await page.GotoAsync(app.BaseUrl + "/me");
        await page.GetByRole(AriaRole.Button, new() { Name = "Alex Organiser" }).ClickAsync();
        await Assertions.Expect(page.Locator("[data-live=true]").First).ToBeAttachedAsync();
        const string beside = "l => { const b = l.querySelector('input').getBoundingClientRect(), w = l.querySelector('span').getBoundingClientRect(); return w.left >= b.right && w.top < b.bottom; }";
        Assert.True(await page.Locator("[data-democracy] label").Filter(new() { HasText = "laid out like the sign-up sheet" }).EvaluateAsync<bool>(beside));
        await page.GotoAsync(app.BaseUrl + "/organiser/club");
        // Measured once live: the prerendered label is replaced then, and one that is gone measures nothing.
        await Assertions.Expect(page.Locator("[data-live=true]").First).ToBeAttachedAsync();
        await Assertions.Expect(page.Locator("#cswitch")).ToBeVisibleAsync();
        Assert.True(await page.Locator("label[for=cswitch]").EvaluateAsync<bool>(beside));
    }
}