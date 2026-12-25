using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// Sheet view (#113) to the board SheetView.dc.html, on a phone (390x844) and a desktop (1280x800):
/// four columns in order, seven-row cards, "Participant" on screen, a popup only from your own cells, no free text on
/// the sheet, and no sideways scroll of the page: only the sheet scrolls.
/// </summary>
[Collection(AppCollection.Name)]
public class SheetViewJourneyTests(RunningApp app)
{
    public static TheoryData<int, int> Sizes => new() { { 390, 844 }, { 1280, 800 } };

    private async Task<IPage> PageAsync(int width, int height) =>
        await (await app.Browser.NewContextAsync(width < 768
            ? new BrowserNewContextOptions { ViewportSize = new() { Width = width, Height = height }, IsMobile = true, HasTouch = true }
            : new BrowserNewContextOptions { ViewportSize = new() { Width = width, Height = height } })).NewPageAsync();

    /// <summary>Counts the taps a person makes on the page (typing, and Enter to search, are not taps).</summary>
    private static async Task CountTapsAsync(IPage page) => await page.EvaluateAsync(
        "() => { window.gkTaps = 0; document.addEventListener('click', e => { if (e.isTrusted && e.detail > 0) window.gkTaps++; }, true); }");

    /// <summary>SC-002: one tap on the cell and one choice in its popup. The count goes into the test's output.</summary>
    private static async Task TwoTapsAsync(IPage page, string action, int width)
    {
        var taps = await page.EvaluateAsync<int>("() => { const n = window.gkTaps; window.gkTaps = 0; return n; }");
        TestContext.Current.TestOutputHelper?.WriteLine($"SC-002, {width} wide: {action} took {taps} taps.");
        Assert.Equal(2, taps);
    }

    private string SheetPath => app.NightPath + "?view=whole-night";

    private async Task OpenAsync(IPage page)
    {
        await page.GotoAsync(app.BaseUrl + SheetPath);
        await Assertions.Expect(page.Locator("[data-sheet]")).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("[data-sheet-live=true]")).ToBeAttachedAsync();
    }

    [Theory]
    [MemberData(nameof(Sizes))]
    public async Task The_sheet_has_four_columns_in_order_seven_row_cards_and_no_sideways_page_scroll(int width, int height)
    {
        var page = await PageAsync(width, height);
        await OpenAsync(page);

        var headings = await page.Locator("[data-sheet] h2.sv-hd").EvaluateAllAsync<string[]>("hs => hs.map(h => h.firstChild.textContent.trim())");
        Assert.Equal(["Nominations", "Voting", "Tables", "Useful links"], headings);

        // Every card is seven rows, in every column.
        var rows = await page.Locator("[data-card]").EvaluateAllAsync<int[]>(
            "cs => cs.map(c => getComputedStyle(c).gridTemplateRows.split(' ').length)");
        Assert.NotEmpty(rows);
        Assert.All(rows, r => Assert.Equal(7, r));

        // "Participant" is the screen's word; the help note is there; the Useful links are text only.
        await Assertions.Expect(page.Locator("[data-card=participant]").First).ToContainTextAsync("Participant 01");
        await Assertions.Expect(page.Locator("p.help[role=note]")).ToContainTextAsync("sign-up sheet");
        Assert.Equal(["Nominated Games Info", "YouTube Tutorials", "I'd Like to Play", "Club link - Copy Here"], await page.Locator(".sv-links .sv-lk b").AllInnerTextsAsync());
        Assert.DoesNotContain("http", await page.Locator(".sv-links").InnerTextAsync(), StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0, await page.Locator(".sv-links a").CountAsync());

        // The page never scrolls sideways; the sheet does.
        var pageWider = await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth > document.documentElement.clientWidth");
        Assert.False(pageWider);
        var sheetScrolls = await page.Locator("[data-sheet]").EvaluateAsync<bool>("s => s.scrollWidth > s.clientWidth");
        Assert.True(sheetScrolls);

        // No free-text input on the sheet itself.
        Assert.Equal(0, await page.Locator("[data-sheet] input, [data-sheet] textarea").CountAsync());
    }

    [Theory]
    [MemberData(nameof(Sizes))]
    public async Task A_visitor_opens_no_popup_from_other_peoples_cards(int width, int height)
    {
        var page = await PageAsync(width, height);
        await OpenAsync(page);

        // With no name on this browser no card is yours: nothing on a card is a button.
        Assert.Equal(0, await page.Locator("[data-card] button").CountAsync());
        Assert.Equal(0, await page.Locator("[data-mine=true]").CountAsync());
        await page.Locator("[data-card=participant]").First.ClickAsync();
        Assert.Equal(0, await page.Locator("[role=dialog]").CountAsync());
    }

    [Theory]
    [MemberData(nameof(Sizes))]
    public async Task A_host_nominates_from_the_game_finder_in_Host_games_and_their_card_shows_the_game(int width, int height)
    {
        // The second night has its host call open (sample club).
        GameKnights.SharedKernel.GameNightId next;
        using (var scope = Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.CreateScope(app.Services))
        {
            var nights = Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetRequiredService<GameKnights.GameNights.Contracts.IGameNightQueries>(scope.ServiceProvider);
            next = (await nights.GetUpcomingAsync(TestContext.Current.CancellationToken)).Select(n => n.Id).First(id => id != app.CurrentNight);
        }

        var page = await PageAsync(width, height);
        await page.GotoAsync(app.BaseUrl + app.ClubLinkPath + "/nights/" + next.Value + "?view=whole-night");
        await Assertions.Expect(page.Locator("[data-sheet-live=true]")).ToBeAttachedAsync();

        await HostFromSheetAsync(page);

        // The next game, from its own cell: one tap on the cell, one on the game (SC-002).
        await CountTapsAsync(page);
        await page.Locator(".sv-host .sv-mine").GetByRole(AriaRole.Button, new() { NameRegex = new System.Text.RegularExpressions.Regex("^Game 2") }).ClickAsync();
        var second = page.GetByRole(AriaRole.Dialog, new() { Name = "Game 2" });
        await second.GetByLabel("Game name or BoardGameGeek link").FillAsync("CATAN");
        await second.GetByLabel("Game name or BoardGameGeek link").PressAsync("Enter");
        await second.GetByRole(AriaRole.Button, new() { Name = "Nominate CATAN", Exact = true }).ClickAsync();
        await Assertions.Expect(second.Locator(".np-game")).ToContainTextAsync("CATAN");
        await TwoTapsAsync(page, "a nomination", width);
    }

    /// <summary>
    /// US1 scenario 4 on a full night with reserves waiting (FR-008): hosts count towards the limit, so a visitor can't offer
    /// a game. They are told so before their name is asked for, and can join the reserves instead; nothing else is saved.
    /// </summary>
    [Theory]
    [MemberData(nameof(Sizes))]
    public async Task A_visitor_cant_host_on_a_full_night_with_reserves_and_joins_them_instead(int width, int height)
    {
        // The second night has its host call open (sample club); it is made full, with a reserve waiting, for this test.
        var ct = TestContext.Current.CancellationToken;
        using var scope = Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.CreateScope(app.Services);
        var sp = scope.ServiceProvider;
        T Get<T>() where T : notnull => Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetRequiredService<T>(sp);
        var nights = Get<GameKnights.GameNights.Contracts.IGameNightQueries>();
        var night = (await nights.GetUpcomingAsync(ct)).Select(n => n.Id).First(id => id != app.CurrentNight);
        var organiser = (await Get<GameKnights.Membership.Contracts.IMembershipQueries>().GetOrganisersAsync(ct))[0];
        var schedule = Get<GameKnights.GameNights.Contracts.IScheduleNights>();
        var register = Get<GameKnights.GameNights.Contracts.IRegister>();
        var reserve = (await Get<GameKnights.People.Contracts.IAddNameOnlyMember>().AddAsync("Wait" + Guid.NewGuid().ToString("N")[..6], null, GameKnights.SharedKernel.Events.Channel.OpenLink, ct)).Value!.Id;
        try
        {
            var full = await schedule.ChangeAsync(night, new GameKnights.GameNights.Contracts.NightChange(Capacity: (await nights.GetAsync(night, ct))!.Registered), organiser, ct);
            Assert.True(full.IsSuccess, full.Refusal?.Message);
            Assert.True((await register.WaitForPlaceAsync(night, reserve, organiser, GameKnights.SharedKernel.Events.Channel.Proxy, ct)).IsSuccess);

            var coming = (await nights.GetRegistrationsAsync(night, ct)).Count;
            var page = await PageAsync(width, height);
            await page.GotoAsync(app.BaseUrl + app.ClubLinkPath + "/nights/" + night.Value + "?view=whole-night");
            await Assertions.Expect(page.Locator("[data-sheet-live=true]")).ToBeAttachedAsync();
            await Assertions.Expect(page.Locator("[data-sheet-hero]")).ToContainTextAsync("Full · ");

            await page.GetByRole(AriaRole.Button, new() { Name = "Host games" }).ClickAsync();
            var host = page.GetByRole(AriaRole.Dialog, new() { Name = "Host games" });
            await Assertions.Expect(host.Locator("[data-no-place]")).ToContainTextAsync("This night is full. Join the reserves, and once you have a place you can offer a game.");
            await Assertions.Expect(host.GetByLabel("Game name or BoardGameGeek link")).ToHaveCountAsync(0);
            await host.GetByRole(AriaRole.Button, new() { Name = "+ Join the reserves" }).ClickAsync();

            var name = "Full" + Guid.NewGuid().ToString("N")[..6];
            await JoinStep.NewAsync(page.GetByRole(AriaRole.Dialog, new() { Name = "Join name" }), name);
            await Assertions.Expect(page.Locator("[data-reserves]")).ToContainTextAsync("Reserve 2:" + name);

            // Still no games to offer: they are told to wait for a place.
            await page.GetByRole(AriaRole.Button, new() { Name = "Host games" }).ClickAsync();
            await Assertions.Expect(page.Locator("[data-no-place]")).ToContainTextAsync("You're on the Reserves List.");
            Assert.Equal(coming, (await nights.GetRegistrationsAsync(night, ct)).Count);
        }
        finally
        {
            foreach (var r in await nights.GetWaitingListAsync(night, ct))
            {
                await register.WithdrawAsync(night, r.PersonId, organiser, GameKnights.SharedKernel.Events.Channel.Proxy, ct);
            }

            await schedule.ChangeAsync(night, new GameKnights.GameNights.Contracts.NightChange(Capacity: 0), organiser, ct);
        }
    }

    /// <summary>
    /// No name yet: Host games asks for it (the name is only remembered), then opens Host games at once; nominating a
    /// game signs them up as host, and their card shows it.
    /// </summary>
    private static async Task HostFromSheetAsync(IPage page)
    {
        await page.GetByRole(AriaRole.Button, new() { Name = "Host games" }).ClickAsync();
        var join = page.GetByRole(AriaRole.Dialog, new() { Name = "Join name" });
        var name = "Host" + Guid.NewGuid().ToString("N")[..6];
        await JoinStep.NewAsync(join, name);

        var host = page.GetByRole(AriaRole.Dialog, new() { Name = "Host games" });
        await Assertions.Expect(host).ToBeVisibleAsync();
        await host.GetByLabel("Game name or BoardGameGeek link").FillAsync("Carcassonne");
        await host.GetByLabel("Game name or BoardGameGeek link").PressAsync("Enter");
        // The facts give BGG's rating, as drawn ("BGG 7.9"), never the game's BGG id.
        await Assertions.Expect(host.Locator(".hg-card").Filter(new() { Has = host.Page.GetByRole(AriaRole.Button, new() { Name = "Nominate Carcassonne" }) }).Last)
            .ToContainTextAsync(new System.Text.RegularExpressions.Regex(@"BGG \d\.\d(?!\d)"));
        await host.GetByRole(AriaRole.Button, new() { Name = "Nominate Carcassonne" }).ClickAsync();
        // The game goes into Game 1, and its own cell is open from then on, with the game in it.
        host = page.GetByRole(AriaRole.Dialog, new() { Name = "Game 1" });
        await Assertions.Expect(host.Locator(".np-game")).ToContainTextAsync("Carcassonne");
        await host.GetByRole(AriaRole.Button, new() { Name = "Close" }).ClickAsync();

        var mine = page.Locator(".sv-host .sv-mine");
        await Assertions.Expect(mine).ToContainTextAsync(name);
        await Assertions.Expect(mine).ToContainTextAsync("Carcassonne");
        // Nominating signed them up (GameNights handles HostNominated): after a reload their Participant card is on the sheet.
        var card = page.Locator("[data-card=participant][data-mine=true]");
        for (var i = 0; i < 10 && !(await card.CountAsync() > 0 && (await card.InnerTextAsync()).Contains(name, StringComparison.Ordinal)); i++)
        {
            await Task.Delay(500);
            await page.ReloadAsync();
            await Assertions.Expect(page.Locator("[data-sheet-live=true]")).ToBeAttachedAsync();
        }

        await Assertions.Expect(card).ToContainTextAsync(name);
    }

    [Theory]
    [MemberData(nameof(Sizes))]
    public async Task Joining_by_name_makes_your_card_and_one_tap_plus_one_choice_saves_a_pick(int width, int height)
    {
        var page = await PageAsync(width, height);
        await OpenAsync(page);
        await CountTapsAsync(page);

        await page.GetByRole(AriaRole.Button, new() { Name = "+ Attending this week" }).ClickAsync();
        var join = page.GetByRole(AriaRole.Dialog, new() { Name = "Join name" });
        await Assertions.Expect(join).ToBeVisibleAsync();
        var name = "Sheet" + Guid.NewGuid().ToString("N")[..6];
        await JoinStep.NewAsync(join, name);

        var mine = page.Locator("[data-mine=true]");
        await Assertions.Expect(mine).ToContainTextAsync(name);
        await TwoTapsAsync(page, "signing up", width);

        // One tap on your own 1st Choice, one tap on a game: saved.
        await mine.GetByRole(AriaRole.Button, new() { NameRegex = new System.Text.RegularExpressions.Regex("^1st Choice") }).ClickAsync();
        var choice = page.GetByRole(AriaRole.Dialog, new() { Name = "Your 1st choice" });
        await Assertions.Expect(choice).ToBeVisibleAsync();
        await choice.GetByRole(AriaRole.Button, new() { NameRegex = new System.Text.RegularExpressions.Regex("^Choose .+ as your 1st choice$") }).First.ClickAsync();
        await Assertions.Expect(choice.GetByRole(AriaRole.Button, new() { Name = "1st ✓" })).ToBeVisibleAsync();
        await TwoTapsAsync(page, "a pick", width);
        await choice.GetByRole(AriaRole.Button, new() { Name = "Close" }).ClickAsync();
        await Assertions.Expect(mine.Locator(".sv-r").Nth(1)).Not.ToContainTextAsync("Choose…");
    }

    /// <summary>A night not open for sign-up yet (its Host call has not started) offers no sign-up, as the Night page.</summary>
    [Theory]
    [MemberData(nameof(Sizes))]
    public async Task A_night_not_open_yet_offers_no_Attending_this_week_and_no_Join_the_reserves(int width, int height)
    {
        var ct = TestContext.Current.CancellationToken;
        var night = await NotOpenYetNightAsync(width, ct);
        var page = await PageAsync(width, height);
        await page.GotoAsync(app.BaseUrl + app.ClubLinkPath + "/nights/" + night.Value + "?view=whole-night");
        await Assertions.Expect(page.Locator("[data-sheet]")).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("[data-sheet-live=true]")).ToBeAttachedAsync();

        Assert.Equal(0, await page.GetByRole(AriaRole.Button, new() { Name = "+ Attending this week" }).CountAsync());
        Assert.Equal(0, await page.GetByRole(AriaRole.Button, new() { Name = "+ Join the reserves" }).CountAsync());

        // A hosting link to it (/host-call goes to the soonest night, open or not) never says nominations have closed.
        await JoinedAsync(page);
        await page.GotoAsync(app.BaseUrl + app.ClubLinkPath + "/nights/" + night.Value + "?view=whole-night&host=1");
        await Assertions.Expect(page.GetByRole(AriaRole.Dialog, new() { Name = "Host games" }).Locator("[data-read-only]")).ToHaveTextAsync("Offering isn't open yet, so no game can be added.");

        // The open night still offers it.
        await OpenAsync(page);
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "+ Attending this week" })).ToBeVisibleAsync();
    }

    /// <summary>This browser remembers a new name-only member.</summary>
    private async Task JoinedAsync(IPage page)
    {
        using var scope = Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.CreateScope(app.Services);
        var person = (await Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetRequiredService<GameKnights.People.Contracts.IAddNameOnlyMember>(scope.ServiceProvider)
            .AddAsync("Early" + Guid.NewGuid().ToString("N")[..6], null, GameKnights.SharedKernel.Events.Channel.OpenLink, TestContext.Current.CancellationToken)).Value!.Id;
        await page.GotoAsync($"{app.BaseUrl}/attend/remember?link={Uri.EscapeDataString(app.ClubLinkPath[3..])}&person={person.Value}&returnUrl=%2F");
    }

    /// <summary>A one-off night of its own whose Host call opens in ten days: no phase has started.</summary>
    private async Task<GameKnights.SharedKernel.GameNightId> NotOpenYetNightAsync(int width, CancellationToken ct)
    {
        using var scope = Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.CreateScope(app.Services);
        var sp = scope.ServiceProvider;
        var organiser = (await Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetRequiredService<GameKnights.Membership.Contracts.IMembershipQueries>(sp).GetOrganisersAsync(ct))[0];
        var opened = await Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetRequiredService<GameKnights.GameNights.Contracts.IScheduleNights>(sp).CreateOneOffAsync(
            new GameKnights.GameNights.Contracts.OneOffNightRequest(DateOnly.FromDateTime(DateTime.UtcNow).AddDays(width < 768 ? 171 : 172), new TimeOnly(19, 0), null, "Not open yet", null, null), organiser, ct);
        Assert.True(opened.IsSuccess, opened.Refusal?.Message);
        var night = opened.Value!.Id;

        var db = Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetRequiredService<GameKnights.Selection.Data.SelectionDbContext>(sp);
        List<GameKnights.Selection.Domain.Phases.Phase> phases = [];
        for (var i = 0; i < 50 && phases.Count == 0; i++)
        {
            await Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetRequiredService<GameKnights.Workers.Dispatch.OutboxDispatcher>(sp).DispatchPendingAsync(ct);
            phases = await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.ToListAsync(
                db.Set<GameKnights.Selection.Domain.Phases.Phase>().Where(p => p.GameNightId == night), ct);
            if (phases.Count == 0)
            {
                await Task.Delay(100, ct);
            }
        }

        Assert.NotEmpty(phases);
        foreach (var phase in phases)
        {
            db.Entry(phase).Property(p => p.OpensAt).CurrentValue = phase.Kind == "HostCall" ? DateTimeOffset.UtcNow.AddDays(10) : null;
            db.Entry(phase).Property(p => p.ClosesAt).CurrentValue = null;
        }

        await db.SaveChangesAsync(ct);
        return night;
    }
}
