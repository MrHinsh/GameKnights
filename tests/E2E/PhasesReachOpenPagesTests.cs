using GameKnights.GameNights.Contracts;
using GameKnights.Library.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.People.Contracts;
using GameKnights.Seating.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;
using GameKnights.Workers.Dispatch;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// Pages left open follow the night's phases without a reload (#113): Sheet view and the sheet open on it, the Night page and
/// Nights, when an organiser opens or closes a phase, when its scheduled time comes, and when the tables are published.
/// </summary>
[Collection(OwnNightsAppCollection.Name)]
public class PhasesReachOpenPagesTests(RunningApp app)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static int _nights;

    private async Task<T> UseAsync<T>(Func<IServiceProvider, PersonId, Task<T>> use)
    {
        using var scope = app.Services.CreateScope();
        var organiser = (await scope.ServiceProvider.GetRequiredService<IMembershipQueries>().GetOrganisersAsync(Ct))[0];
        return await use(scope.ServiceProvider, organiser);
    }

    private Task<bool> DoneAsync<T>(Func<IServiceProvider, PersonId, Task<Result<T>>> change) => UseAsync(async (sp, organiser) =>
    {
        var r = await change(sp, organiser);
        Assert.True(r.IsSuccess, r.Refusal?.Message);
        return true;
    });

    /// <summary>A Democracy night with its host call open, one participant and a host with two games.</summary>
    private Task<(GameNightId Night, PersonId Me, string Host, IReadOnlyList<GameDto> Games, Guid Second)> NightAsync() => UseAsync(async (sp, organiser) =>
    {
        var date = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(520 + Interlocked.Increment(ref _nights));
        var night = (await sp.GetRequiredService<IScheduleNights>().CreateOneOffAsync(new OneOffNightRequest(date, new TimeOnly(19, 0), null, "Phases", null, null), organiser, Ct)).Value!.Id;
        await sp.GetRequiredService<OutboxDispatcher>().DispatchPendingAsync(Ct);
        var selection = sp.GetRequiredService<ISelectionQueries>();
        Assert.NotEmpty(await selection.GetPhasesAsync(night, Ct));
        var games = (await sp.GetRequiredService<IGameQueries>().GetManyAsync((await selection.GetOfferedGamesAsync(app.CurrentNight, Ct)).Select(o => o.GameId), Ct))
            .Values.OrderBy(g => g.Name).Take(2).ToList();

        var add = sp.GetRequiredService<IAddNameOnlyMember>();
        var tag = Guid.NewGuid().ToString("N")[..6];
        var me = (await add.AddAsync("Open" + tag, null, Channel.OpenLink, Ct)).Value!.Id;
        var host = (await add.AddAsync("Host" + tag, null, Channel.OpenLink, Ct)).Value!.Id;
        Assert.True((await sp.GetRequiredService<IRegister>().RegisterAsync(night, me, organiser, Channel.Proxy, Ct)).IsSuccess);
        var second = Guid.Empty;
        foreach (var game in games)
        {
            var offered = await sp.GetRequiredService<INominate>().NominateForAsync(new NominateRequest(night, game.Id, false, null, null, null), host, organiser, Channel.SignedIn, Ct);
            Assert.True(offered.IsSuccess, offered.Refusal?.Message);
            second = offered.Value!.NominationId;
        }

        await sp.GetRequiredService<OutboxDispatcher>().DispatchPendingAsync(Ct);
        return (night, me, "Host" + tag, (IReadOnlyList<GameDto>)games, second);
    });

    private async Task<IPage> OpenAsync(string path, PersonId me)
    {
        var page = await (await app.Browser.NewContextAsync(new() { ViewportSize = new() { Width = 1280, Height = 900 } })).NewPageAsync();
        await page.GotoAsync($"{app.BaseUrl}/attend/remember?link={Uri.EscapeDataString(app.ClubLinkPath[3..])}&person={me.Value}&returnUrl=%2F");
        await page.GotoAsync(app.BaseUrl + app.ClubLinkPath + path);
        await Assertions.Expect(page.Locator("[data-sheet-live=true], [data-live=true]").First).ToBeAttachedAsync();
        return page;
    }

    [Fact]
    public async Task Open_pages_follow_a_phase_by_hand_on_its_schedule_and_when_tables_are_published()
    {
        var (night, me, _, games, _) = await NightAsync();
        var date = await UseAsync(async (sp, _) => (await sp.GetRequiredService<IGameNightQueries>().GetAsync(night, Ct))!.Date);
        var sheet = await OpenAsync($"/nights/{night.Value}?view=whole-night", me);
        var guided = await OpenAsync($"/nights/{night.Value}?view=guided", me);
        var list = await OpenAsync("", me);
        var pill = guided.Locator(".np-phase");
        var card = list.Locator("article.nl-card").Filter(new() { HasText = date.ToString("dddd d MMMM yyyy") });
        await Assertions.Expect(pill).ToContainTextAsync("Nominations open");
        await Assertions.Expect(card).ToContainTextAsync("Nominations open");
        // "Pick your games" is offered only while picking is open (NightsList.dc.html, NightPage.html).
        var pickOnNight = guided.Locator(".np-hero").GetByRole(AriaRole.Link, new() { Name = "Pick your games →" });
        var pickOnNights = card.GetByRole(AriaRole.Link, new() { NameRegex = new("^Pick your games: ") });
        var editMine = guided.GetByRole(AriaRole.Link, new() { Name = "Edit my picks" });
        async Task PickingIsAsync(bool open)
        {
            await Assertions.Expect(pickOnNight).ToHaveCountAsync(open ? 1 : 0);
            await Assertions.Expect(pickOnNights).ToHaveCountAsync(open ? 1 : 0);
            await Assertions.Expect(editMine).ToHaveCountAsync(open ? 1 : 0);
        }

        await PickingIsAsync(false);

        // The 1st Choice sheet, opened before picking is, says why nothing can be chosen.
        await sheet.Locator("[data-mine=true]").GetByRole(AriaRole.Button, new() { NameRegex = new("^1st Choice") }).ClickAsync();
        var dialog = sheet.GetByRole(AriaRole.Dialog, new() { Name = "Your 1st choice" });
        await Assertions.Expect(dialog.Locator("[data-read-only]")).ToBeVisibleAsync();
        var choose = dialog.GetByRole(AriaRole.Button, new() { Name = $"Choose {games[0].Name} as your 1st choice" });
        await Assertions.Expect(choose).ToBeDisabledAsync();

        // An organiser closes nominations, which opens voting.
        await DoneAsync((sp, organiser) => sp.GetRequiredService<IControlPhases>().CloseAsync(night, "HostCall", organiser, Ct));
        await Assertions.Expect(dialog.Locator("[data-read-only]")).ToHaveCountAsync(0);
        await Assertions.Expect(choose).ToBeEnabledAsync();
        await Assertions.Expect(pill).ToContainTextAsync("Voting open");
        await Assertions.Expect(card).ToContainTextAsync("Voting open");
        await PickingIsAsync(true);

        // Closed by hand.
        await DoneAsync((sp, organiser) => sp.GetRequiredService<IControlPhases>().CloseAsync(night, "Voting", organiser, Ct));
        await Assertions.Expect(dialog.Locator("[data-read-only]")).ToBeVisibleAsync();
        await Assertions.Expect(pill).ToContainTextAsync("Voting closed");
        await Assertions.Expect(card).Not.ToContainTextAsync("Voting open");
        await PickingIsAsync(false);
        await Assertions.Expect(card.Locator("[data-coming]")).ToBeVisibleAsync();

        // Reopened until a time: that close is announced to nobody, and still shows when it comes.
        var until = DateTimeOffset.UtcNow.AddSeconds(8);
        await DoneAsync((sp, organiser) => sp.GetRequiredService<IControlPhases>().ReopenAsync(night, "Voting", until, organiser, Ct));
        await Assertions.Expect(choose).ToBeEnabledAsync();
        await Assertions.Expect(pill).ToContainTextAsync("Voting open");
        await Assertions.Expect(card).ToContainTextAsync("Voting open");
        var left = until - DateTimeOffset.UtcNow;
        await Task.Delay(left > TimeSpan.Zero ? left : TimeSpan.Zero, Ct);
        await Assertions.Expect(dialog.Locator("[data-read-only]")).ToBeVisibleAsync();
        await Assertions.Expect(pill).ToContainTextAsync("Voting closed");
        await Assertions.Expect(card).Not.ToContainTextAsync("Voting open");

        // Publishing closes what is still open, everywhere.
        await DoneAsync((sp, organiser) => sp.GetRequiredService<IControlPhases>().ReopenAsync(night, "Voting", null, organiser, Ct));
        await Assertions.Expect(card).ToContainTextAsync("Voting open");
        await DoneAsync((sp, organiser) => sp.GetRequiredService<IRankOfferedGames>().CastAsync(night, me, [games[0].Id], [], [], organiser, Channel.SignedIn, Ct));
        await DoneAsync((sp, organiser) => sp.GetRequiredService<IArrangeSeating>().BuildAsync(night, "Borda", null, organiser, Ct));
        await DoneAsync((sp, organiser) => sp.GetRequiredService<IArrangeSeating>().PublishAsync(night, organiser, Ct));
        await Assertions.Expect(dialog.Locator("[data-read-only]")).ToHaveTextAsync("The tables are published, so picks are closed.");
        await Assertions.Expect(pill).ToHaveTextAsync("Tables published");
        await Assertions.Expect(card).Not.ToContainTextAsync("Voting open");

        // On the Tables page a host's name and "Host" stand apart.
        await guided.GotoAsync($"{app.BaseUrl}{app.ClubLinkPath}/nights/{night.Value}/tables");
        var tag = guided.Locator(".public-tables .seat .bt-rank").First;
        await Assertions.Expect(tag).ToHaveTextAsync("Host");
        Assert.InRange(await guided.EvaluateAsync<double>("() => { const e = document.querySelector('.public-tables .seat .bt-rank'); return e.getBoundingClientRect().left - e.previousElementSibling.getBoundingClientRect().right; }"), 4, 12);
    }

    /// <summary>My picks follows too: its buttons can be pressed only while voting is open, by hand, on its schedule and until the tables are published.</summary>
    [Fact]
    public async Task My_picks_open_follows_voting_closing_and_the_tables_being_published()
    {
        var (night, me, _, games, _) = await NightAsync();
        await DoneAsync((sp, organiser) => sp.GetRequiredService<IControlPhases>().CloseAsync(night, "HostCall", organiser, Ct));
        var page = await OpenAsync($"/nights/{night.Value}/picks/{me.Value}", me);
        var pick = page.GetByRole(AriaRole.Button, new() { Name = $"Pick: {games[0].Name}", Exact = true });
        var ok = page.GetByRole(AriaRole.Button, new() { Name = $"OK: {games[1].Name}", Exact = true });
        var why = page.GetByText("Voting isn't open right now, so picks can't be saved.");
        async Task IsAsync(bool open)
        {
            await Assertions.Expect(why).ToHaveCountAsync(open ? 0 : 1);
            await Assertions.Expect(pick).ToBeEnabledAsync(new() { Enabled = open });
            await Assertions.Expect(ok).ToBeEnabledAsync(new() { Enabled = open });
        }

        await IsAsync(true);
        await DoneAsync((sp, organiser) => sp.GetRequiredService<IControlPhases>().CloseAsync(night, "Voting", organiser, Ct));
        await IsAsync(false);

        // Reopened until a time, which is announced to nobody when it comes.
        await DoneAsync((sp, organiser) => sp.GetRequiredService<IControlPhases>().ReopenAsync(night, "Voting", DateTimeOffset.UtcNow.AddSeconds(8), organiser, Ct));
        await IsAsync(true);
        await Assertions.Expect(why).ToBeVisibleAsync(new() { Timeout = 15000 });
        await IsAsync(false);

        // A pick made here stays when the night is read again.
        await DoneAsync((sp, organiser) => sp.GetRequiredService<IControlPhases>().ReopenAsync(night, "Voting", null, organiser, Ct));
        await IsAsync(true);
        await pick.ClickAsync();
        var picked = page.GetByRole(AriaRole.Button, new() { Name = $"Picked 1st: {games[0].Name}", Exact = true });
        await Assertions.Expect(picked).ToBeEnabledAsync();
        await Assertions.Expect(page.Locator(".sr-status").First).ToHaveTextAsync("Saved");
        await DoneAsync((sp, organiser) => sp.GetRequiredService<IArrangeSeating>().BuildAsync(night, "Borda", null, organiser, Ct));
        await DoneAsync((sp, organiser) => sp.GetRequiredService<IArrangeSeating>().PublishAsync(night, organiser, Ct));
        await Assertions.Expect(why).ToBeVisibleAsync();
        await Assertions.Expect(picked).ToBeDisabledAsync();
        await Assertions.Expect(ok).ToBeDisabledAsync();
    }

    /// <summary>
    /// With the host call reopened after voting closed, a freed place goes to the first reserve again, so the Night page says so,
    /// to someone who can join the reserves and to one who has.
    /// </summary>
    [Fact]
    public async Task The_Night_page_with_the_host_call_reopened_says_a_reserve_gets_the_next_place()
    {
        var (night, _, _, _, _) = await NightAsync();
        var other = await UseAsync(async (sp, _) => (await sp.GetRequiredService<IAddNameOnlyMember>().AddAsync("Late" + Guid.NewGuid().ToString("N")[..6], null, Channel.OpenLink, Ct)).Value!.Id);
        await DoneAsync((sp, organiser) => sp.GetRequiredService<IControlPhases>().CloseAsync(night, "HostCall", organiser, Ct));
        await DoneAsync((sp, organiser) => sp.GetRequiredService<IControlPhases>().CloseAsync(night, "Voting", organiser, Ct));
        var coming = await UseAsync(async (sp, _) => (await sp.GetRequiredService<IGameNightQueries>().GetRegistrationsAsync(night, Ct)).Count);
        await DoneAsync((sp, organiser) => sp.GetRequiredService<IScheduleNights>().ChangeAsync(night, new NightChange(Capacity: coming), organiser, Ct));
        var page = await OpenAsync($"/nights/{night.Value}?view=guided", other);
        var line = page.Locator("[data-hero-line]");
        await Assertions.Expect(line).ToHaveTextAsync("Voting has closed. Join the reserves, and an organiser can give you a place if one frees up.");

        await DoneAsync((sp, organiser) => sp.GetRequiredService<IControlPhases>().ReopenAsync(night, "HostCall", null, organiser, Ct));
        await Assertions.Expect(line).ToHaveTextAsync("Join the reserves and you get the next place that frees up.");
        await page.GetByRole(AriaRole.Button, new() { Name = "+ Join the reserves" }).ClickAsync();
        await Assertions.Expect(page.Locator("[data-reserve]")).ToHaveTextAsync("You're on the Reserves List. A reserve gets the next place that frees up.");
        await Assertions.Expect(page.Locator(".sr-status").First).ToHaveTextAsync("You're on the Reserves List. A reserve gets the next place that frees up.");

        // Nights says the same to the next who joins there.
        var third = await UseAsync(async (sp, _) => (await sp.GetRequiredService<IAddNameOnlyMember>().AddAsync("Next" + Guid.NewGuid().ToString("N")[..6], null, Channel.OpenLink, Ct)).Value!.Id);
        var nights = await OpenAsync("", third);
        await nights.Locator("article").Filter(new() { Has = nights.Locator($"a[href$='{night.Value}']") }).First.GetByRole(AriaRole.Button, new() { NameRegex = new System.Text.RegularExpressions.Regex("Join the reserves") }).ClickAsync();
        await Assertions.Expect(nights.Locator(".sr-status").First).ToContainTextAsync("A reserve gets the next place that frees up.");
    }

    /// <summary>
    /// A name-only member an organiser merged into an account: their browser still knows them, so every view says they are coming,
    /// never offers to sign them up again, and says their picks need a sign-in.
    /// </summary>
    [Fact]
    public async Task A_merged_persons_browser_says_they_are_coming()
    {
        var (night, me, _, _, _) = await NightAsync();
        await DoneAsync((sp, organiser) => sp.GetRequiredService<IControlPhases>().CloseAsync(night, "HostCall", organiser, Ct));
        var (account, date) = await UseAsync(async (sp, _) => (
            (await sp.GetRequiredService<IPeopleQueries>().GetAccountsAsync(Ct)).Single(p => p.DisplayName == "Dana Player"),
            (await sp.GetRequiredService<IGameNightQueries>().GetAsync(night, Ct))!.Date));
        var guided = await OpenAsync($"/nights/{night.Value}?view=guided", me);
        await Assertions.Expect(guided.Locator(".np-hero").GetByText("You're coming ✓")).ToBeVisibleAsync();

        await DoneAsync((sp, organiser) => sp.GetRequiredService<IMergePeople>().MergeAsync(me, account.Id, organiser, Ct));
        await UseAsync(async (sp, _) =>
        {
            await sp.GetRequiredService<OutboxDispatcher>().DispatchPendingAsync(Ct);
            Assert.Contains((await sp.GetRequiredService<IGameNightQueries>().GetRegistrationsAsync(night, Ct)), r => r.PersonId == account.Id);
            return true;
        });

        // The browser that remembered them before the merge.
        async Task<IPage> AgainAsync(string path)
        {
            var page = await guided.Context.NewPageAsync();
            await page.GotoAsync(app.BaseUrl + app.ClubLinkPath + path);
            await Assertions.Expect(page.Locator("[data-sheet-live=true], [data-live=true]").First).ToBeAttachedAsync();
            return page;
        }

        guided = await AgainAsync($"/nights/{night.Value}?view=guided");
        await Assertions.Expect(guided.Locator(".np-hero").GetByText("You're coming ✓")).ToBeVisibleAsync();
        await Assertions.Expect(guided.GetByText("You're Dana Player on this device.")).ToBeVisibleAsync();
        await Assertions.Expect(guided.GetByRole(AriaRole.Button, new() { Name = "I'm coming", Exact = true })).ToHaveCountAsync(0);
        await guided.GetByRole(AriaRole.Link, new() { Name = "Pick your games →" }).ClickAsync();
        await Assertions.Expect(guided.GetByRole(AriaRole.Alert)).ToHaveTextAsync("Dana Player has an account, so only they can change their picks, signed in.");

        var sheet = await AgainAsync($"/nights/{night.Value}?view=whole-night");
        await Assertions.Expect(sheet.Locator("[data-card=participant][data-mine=true]")).ToContainTextAsync("Dana Player");
        await Assertions.Expect(sheet.GetByRole(AriaRole.Button, new() { Name = "+ Attending this week" })).ToHaveCountAsync(0);
        await sheet.Locator("[data-card=participant][data-mine=true]").GetByRole(AriaRole.Button, new() { NameRegex = new("^1st Choice") }).ClickAsync();
        await Assertions.Expect(sheet.GetByRole(AriaRole.Dialog).Locator("[data-read-only]")).ToContainTextAsync("Dana Player has an account, so only they can change their picks, signed in.");

        var list = await AgainAsync("");
        await Assertions.Expect(list.GetByText("You're Dana Player on this device.")).ToBeVisibleAsync();
        var card = list.Locator("article.nl-card").Filter(new() { HasText = date.ToString("dddd d MMMM yyyy") });
        await Assertions.Expect(card.Locator("[data-coming]")).ToBeVisibleAsync();
    }

    /// <summary>A night changed or moved shows on every page open on it, though nobody signed up, waited or picked.</summary>
    [Fact]
    public async Task Open_pages_follow_a_night_whose_limit_venue_or_date_changes()
    {
        var (night, me, _, _, _) = await NightAsync();
        var sheet = await OpenAsync($"/nights/{night.Value}?view=whole-night", me);
        var guided = await OpenAsync($"/nights/{night.Value}?view=guided", me);
        var list = await OpenAsync("", me);
        var date = await UseAsync(async (sp, _) => (await sp.GetRequiredService<IGameNightQueries>().GetAsync(night, Ct))!.Date);
        var coming = await UseAsync(async (sp, _) => (await sp.GetRequiredService<IGameNightQueries>().GetRegistrationsAsync(night, Ct)).Count);
        ILocator Card(DateOnly day) => list.Locator("article.nl-card").Filter(new() { HasText = day.ToString("dddd d MMMM yyyy") });
        await Assertions.Expect(Card(date)).ToBeVisibleAsync();

        // The limit is reached at once, with nobody waiting; and the night has another venue.
        await DoneAsync((sp, organiser) => sp.GetRequiredService<IScheduleNights>().ChangeAsync(night, new NightChange(Venue: "The Other Hall", Capacity: coming), organiser, Ct));
        foreach (var page in new[] { sheet.Locator("body"), guided.Locator("body"), Card(date) })
        {
            await Assertions.Expect(page).ToContainTextAsync($"Full · {coming} of {coming} places");
            await Assertions.Expect(page).ToContainTextAsync("The Other Hall");
        }

        var to = date.AddDays(3000);
        await DoneAsync((sp, organiser) => sp.GetRequiredService<IScheduleNights>().MoveAsync(night, to, organiser, Ct));
        foreach (var page in new[] { sheet, guided })
        {
            await Assertions.Expect(page.Locator("#night-title")).ToHaveTextAsync(to.ToString("dddd d MMMM yyyy"));
        }

        await Assertions.Expect(Card(to)).ToBeVisibleAsync();
        await Assertions.Expect(Card(date)).ToHaveCountAsync(0);
    }

    /// <summary>A host's own games stand in as their picks, the preferred one first: everyone's Sheet view shows it change.</summary>
    [Fact]
    public async Task Making_a_game_preferred_reaches_everyone_elses_Sheet_view()
    {
        var (night, me, host, games, second) = await NightAsync();
        var sheet = await OpenAsync($"/nights/{night.Value}?view=whole-night", me);
        var first = sheet.Locator("[data-card=participant]").Filter(new() { HasText = host }).Locator(".sv-r").Nth(1);
        await Assertions.Expect(first).ToContainTextAsync(games[0].Name);

        await DoneAsync(async (sp, organiser) =>
        {
            var hostId = (await sp.GetRequiredService<ISelectionQueries>().GetOfferedGamesAsync(night, Ct))[0].Hosts[0].Host;
            return await sp.GetRequiredService<INominate>().MarkPreferredAsync(night, second, hostId, organiser, Channel.SignedIn, Ct);
        });
        await Assertions.Expect(first).ToContainTextAsync(games[1].Name);
    }
}
