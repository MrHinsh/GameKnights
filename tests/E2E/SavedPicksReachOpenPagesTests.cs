using System.Text.RegularExpressions;
using GameKnights.GameNights.Contracts;
using GameKnights.People.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.Selection.Data;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Data;
using GameKnights.SharedKernel.Events;
using GameKnights.Workers.Dispatch;
using Microsoft.AspNetCore.Components.Server;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// #45: a saved ballot reaches every page open on the night whole, so nobody looking reads the night again for it, however many
/// are looking. Everything else that changes a night still has them read it again.
/// </summary>
public class SavedPicksReachOpenPagesTests(RunningApp app) : IClassFixture<RunningApp>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private string Night => $"/api/n/{Uri.UnescapeDataString(app.ClubLinkPath[3..])}/nights/{app.CurrentNight.Value}";
    private string Sheet => $"/api/nights/{app.CurrentNight.Value}/democracy";

    private const string Control = "/api/night-control";

    /// <summary>
    /// Set before each test, so the app lets go of a page as soon as its connection ends. By default it keeps one for three
    /// minutes in case it comes back, and a page of the test before went on reading the night: this test then counted its reads.
    /// </summary>
    private readonly CircuitOptions _kept = KeepingNoClosedPage(app);

    private static CircuitOptions KeepingNoClosedPage(RunningApp app)
    {
        var kept = app.Services.GetRequiredService<IOptions<CircuitOptions>>().Value;
        kept.DisconnectedCircuitRetentionPeriod = TimeSpan.FromMilliseconds(1);
        return kept;
    }

    /// <summary>The games My picks lists as the person's own.</summary>
    private static ILocator Mine(IPage page) => page.Locator(".mp-ranks .mp-rank-name");

    /// <summary>Night control's "7 of 8 have picked".</summary>
    private static ILocator HavePicked(IPage page) => page.Locator(".phase-name").Filter(new() { HasText = "have picked" });

    private static ILocator Live(IPage page) => page.Locator("[data-sheet-live=true], [data-live=true]").First;

    /// <summary>A person's row on the Night page, and their card on Sheet view.</summary>
    private static ILocator On(IPage page, string name) => page.Locator("tr, [data-card=participant]").Filter(new() { HasText = name });

    [Theory]
    [InlineData(2)]
    [InlineData(6)]
    public async Task However_many_are_looking_no_page_reads_anything_for_a_pick(int looking)
    {
        var name = "Voter " + looking;
        var voter = await ComingAsync(name);
        var me = await ComingAsync("Looking " + looking);
        await DeliveredAsync();
        List<(string Kind, IPage Page)> pages = [];
        for (var i = 0; i < looking; i++)
        {
            pages.Add(("night", await OpenAsync(app.NightPath + "?view=guided")));
            pages.Add(("sheet", await OpenAsync(app.NightPath + "?view=whole-night")));
            pages.Add(("picks", await OpenAsync($"{app.NightPath}/picks/{me.Value}", me)));
            pages.Add(("nights", await OpenAsync(app.ClubLinkPath)));
            pages.Add(("control", await OpenAsync("/organiser/nights?night=" + app.CurrentNight.Value, organiser: true)));
        }

        foreach (var (_, page) in pages.Where(p => p.Kind == "sheet"))
        {
            await ShowEveryoneAsync(page);
        }

        await SettledAsync();
        var asked = app.Answers.AskedOfEach;
        var game = await PickAsync(voter);
        await DeliveredAsync();

        var picked = await PickedAsync();
        foreach (var (kind, page) in pages)
        {
            if (kind is "night" or "sheet")
            {
                await Assertions.Expect(On(page, name)).ToContainTextAsync(game);
            }
            else if (kind == "control")
            {
                await Assertions.Expect(HavePicked(page)).ToContainTextAsync($"{picked} of ");
            }
        }

        await Task.Delay(1000, Ct);
        Assert.Equal([], app.Answers.AskedOfEach.Where(a => a.Value != asked.GetValueOrDefault(a.Key)).Select(a => a.Key));
    }

    /// <summary>The answer on its way was worked out before the pick: the pick, heard meanwhile, goes into it.</summary>
    [Theory]
    [InlineData("guided")]
    [InlineData("whole-night")]
    public async Task A_pick_saved_while_the_page_reads_the_night_is_on_it_when_the_answer_comes(string view)
    {
        var name = "During " + view;
        var voter = await ComingAsync(name);
        await DeliveredAsync();
        var page = await OpenAsync($"{app.NightPath}?view={view}");
        await ShowEveryoneAsync(page);
        await SettledAsync();

        var path = view == "guided" ? Night : Sheet;
        var reading = app.Answers.Next(path);
        await ComingAsync("Joins " + view);
        await DeliveredAsync();
        await reading.WorkedOut;
        var game = await PickAsync(voter);
        await DeliveredAsync();
        var asked = app.Answers.Asked(path);
        reading.Deliver();

        await ShowAsync(page, "Joins " + view);
        await Assertions.Expect(On(page, name)).ToContainTextAsync(game);
        Assert.Equal(asked, app.Answers.Asked(path));
    }

    /// <summary>Two saves for the same person, both told of late: every page ends on the last of them.</summary>
    [Fact]
    public async Task Of_two_saves_for_the_same_person_every_page_ends_on_the_last()
    {
        var voter = await ComingAsync("Twice");
        await DeliveredAsync();
        IPage[] pages = [await OpenAsync(app.NightPath + "?view=guided"), await OpenAsync(app.NightPath + "?view=whole-night")];
        await ShowEveryoneAsync(pages[1]);
        var theirs = await OpenAsync($"{app.NightPath}/picks/{voter.Value}", voter);
        await Assertions.Expect(Mine(theirs)).ToHaveCountAsync(0);

        var first = await PickAsync(voter, 0);
        var last = await PickAsync(voter, 1);
        await DeliveredAsync();

        // Their own My picks too: it would otherwise show, and hide by its filter, what another tab has since changed.
        await Assertions.Expect(Mine(theirs)).ToHaveTextAsync([last]);

        foreach (var page in pages)
        {
            await Assertions.Expect(On(page, "Twice")).ToContainTextAsync(last);
            await Assertions.Expect(On(page, "Twice")).Not.ToContainTextAsync(first);
        }
    }

    /// <summary>Someone who signed up with the page never told: it has nowhere to put their picks, so it reads the night again.</summary>
    [Theory]
    [InlineData("guided")]
    [InlineData("whole-night")]
    public async Task A_page_without_the_person_who_picked_reads_the_night_again(string view)
    {
        await DeliveredAsync();
        var page = await OpenAsync($"{app.NightPath}?view={view}");
        var name = "Unheard " + view;
        var voter = await ComingAsync(name, unheard: true);
        await SettledAsync();
        await Assertions.Expect(On(page, name)).ToHaveCountAsync(0);

        var path = view == "guided" ? Night : Sheet;
        var asked = app.Answers.Asked(path);
        var game = await PickAsync(voter);
        await DeliveredAsync();

        await ShowAsync(page, name);
        await Assertions.Expect(On(page, name)).ToContainTextAsync(game);
        Assert.True(app.Answers.Asked(path) > asked);
    }

    /// <summary>The same on My picks, opened by someone not coming yet: they signed up and picked elsewhere, and the page was never told of the first.</summary>
    [Fact]
    public async Task My_picks_opened_before_signing_up_reads_the_night_again_for_a_pick_made_elsewhere()
    {
        await DeliveredAsync();
        PersonId me;
        using (var scope = app.Services.CreateScope())
        {
            me = (await scope.ServiceProvider.GetRequiredService<IAddNameOnlyMember>().AddAsync("Signs up elsewhere", null, Channel.OpenLink, Ct)).Value!.Id;
        }

        var page = await OpenAsync($"{app.NightPath}/picks/{me.Value}", me);
        await Assertions.Expect(page.Locator("#mp-offered")).ToBeVisibleAsync();
        await ComingAsync("Signs up elsewhere", unheard: true, who: me);
        await SettledAsync();
        var asked = app.Answers.Asked(Night);
        var game = await PickAsync(me);
        await DeliveredAsync();

        await Assertions.Expect(Mine(page)).ToHaveTextAsync([game]);
        Assert.True(app.Answers.Asked(Night) > asked);
    }

    /// <summary>
    /// One person has My picks open twice. Picks and a teach answer made on one show on the other from the message alone, which
    /// has no teach answer and reads no ballot for it; a tap on the other then keeps them all, the answer included.
    /// </summary>
    [Fact]
    public async Task Picks_saved_on_one_My_picks_show_on_the_persons_other_without_a_read_and_a_tap_there_keeps_them()
    {
        var me = await ComingAsync("Has two pages open");
        await DeliveredAsync();
        var (one, other) = (await OpenAsync($"{app.NightPath}/picks/{me.Value}", me), await OpenAsync($"{app.NightPath}/picks/{me.Value}", me));
        await SettledAsync();
        var read = BallotReads();

        await one.Locator("button[aria-label^='Pick: ']").First.ClickAsync();
        await Assertions.Expect(Mine(one)).ToHaveCountAsync(1);
        await SettledAsync();
        await one.GetByRole(AriaRole.Button, new() { Name = "I need a teach" }).ClickAsync();
        await SettledAsync();
        await DeliveredAsync();
        await SettledAsync();

        var game = await Mine(one).InnerTextAsync();
        await Assertions.Expect(Mine(other)).ToHaveTextAsync([game]);
        // Each of the two taps read the ballot it was made on, and nothing else read one.
        Assert.Equal(read + 2, BallotReads());

        await other.Locator("button[aria-label^='Pick: ']").First.ClickAsync();
        await Assertions.Expect(Mine(other)).ToHaveCountAsync(2);
        await SettledAsync();
        await DeliveredAsync();
        await SettledAsync();
        Assert.Equal(read + 3, BallotReads());
        await Assertions.Expect(Mine(one)).ToHaveTextAsync(await Mine(other).AllInnerTextsAsync());
        using var scope = app.Services.CreateScope();
        var ballot = (await scope.ServiceProvider.GetRequiredService<ISelectionQueries>().GetBallotsAsync(app.CurrentNight, Ct)).Single(b => b.PersonId == me);
        Assert.Equal(2, ballot.Ranks.Count);
        Assert.Equal((ballot.Ranks[0], TeachAnswer.NeedsTeach), ballot.Teach!.Select(t => (t.Key, t.Value)).Single());
    }

    /// <summary>
    /// Picks saved elsewhere while a tap here is on its way: before that tap is saved, the tap's own ballot is the last one and
    /// stays; after it, theirs is. The times say which, whichever message comes first, and no ballot is read again.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Picks_saved_elsewhere_while_a_tap_on_My_picks_is_saved_leave_the_last_one_saved(bool beforeTheTap)
    {
        var me = await ComingAsync("Taps meanwhile " + beforeTheTap);
        await DeliveredAsync();
        var page = await OpenAsync($"{app.NightPath}/picks/{me.Value}", me);
        await SettledAsync();
        var path = $"{Night}/ballots/{me.Value}";
        // The tap has read the ballot, and its save is held on its way in.
        var tap = app.Answers.NextSave(path);
        await page.Locator("button[aria-label^='Pick: ']").Nth(2).ClickAsync();
        await tap.WorkedOut;
        var read = BallotReads();
        if (beforeTheTap)
        {
            await PickAsync(me);
            await DeliveredAsync();
            await Task.Delay(500, Ct);
        }

        tap.Deliver();
        await SettledAsync();
        if (!beforeTheTap)
        {
            await PickAsync(me);
        }

        await DeliveredAsync();
        await SettledAsync();

        using var scope = app.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var stored = (await sp.GetRequiredService<ISelectionQueries>().GetBallotsAsync(app.CurrentNight, Ct)).Single(b => b.PersonId == me).Ranks;
        var name = (await sp.GetRequiredService<GameKnights.Library.Contracts.IGameQueries>().GetManyAsync(stored, Ct)).Values.Single().Name;
        await Assertions.Expect(Mine(page)).ToHaveTextAsync([name]);
        Assert.Equal(read, BallotReads());
    }

    /// <summary>How many times anyone's ballot has been read.</summary>
    private int BallotReads() => app.Answers.AskedOfEach.Where(a => a.Key.Contains("/ballot", StringComparison.Ordinal)).Sum(a => a.Value);

    /// <summary>My picks' own first read comes after a later one: the later one stays, and the page still says whose picks they are.</summary>
    [Fact]
    public async Task My_picks_whose_first_read_is_overtaken_still_opens()
    {
        var me = await ComingAsync("Overtaken");
        await DeliveredAsync();
        var game = await PickAsync(me);
        await DeliveredAsync();
        var page = await OpenAsync($"{app.NightPath}/picks/{me.Value}", me);
        await SettledAsync();

        // The first draw on the server reads the night too, and is let through.
        app.Answers.Next(Night).Deliver();
        var first = app.Answers.Next(Night);
        await page.ReloadAsync();
        await first.WorkedOut;
        await ComingAsync("Overtakes");
        await DeliveredAsync();
        await SettledAsync();
        first.Deliver();

        await Assertions.Expect(page.Locator("#mp-offered")).ToBeVisibleAsync();
        await Assertions.Expect(Mine(page)).ToHaveTextAsync([game]);
    }

    /// <summary>A pick saved while Night control reads for the first time counts, though its address names no night.</summary>
    [Fact]
    public async Task Night_control_opened_with_no_night_named_misses_no_pick_made_as_it_opens()
    {
        var voter = await ComingAsync("As it opens");
        await DeliveredAsync();
        var page = await OpenAsync("/organiser/nights", organiser: true);
        await SettledAsync();

        app.Answers.Next(Control).Deliver();
        var first = app.Answers.Next(Control);
        await page.ReloadAsync();
        await first.WorkedOut;
        await PickAsync(voter);
        await DeliveredAsync();
        await Task.Delay(500, Ct);
        first.Deliver();

        await Assertions.Expect(HavePicked(page)).ToContainTextAsync($"{await PickedAsync()} of ");
    }

    /// <summary>The same on the list of nights: someone signs up while it reads for the first time.</summary>
    [Fact]
    public async Task The_nights_list_misses_nobody_who_signs_up_as_it_opens()
    {
        await DeliveredAsync();
        var list = Night[..Night.LastIndexOf('/')];
        // Read by a browser that has the page open already, so the list is what it opens.
        var page = await OpenAsync(app.ClubLinkPath);
        await SettledAsync();

        app.Answers.Next(list).Deliver();
        var first = app.Answers.Next(list);
        await page.ReloadAsync();
        await first.WorkedOut;
        await ComingAsync("As the list opens");
        await DeliveredAsync();
        await Task.Delay(500, Ct);
        first.Deliver();

        int coming;
        using (var scope = app.Services.CreateScope())
        {
            coming = await scope.ServiceProvider.GetRequiredService<IGameNightQueries>().CountRegistrationsAsync(app.CurrentNight, Ct);
        }

        await Assertions.Expect(page.Locator(".nl-card").Filter(new() { Has = page.Locator($"a[href*='{app.CurrentNight.Value}']") }).Locator(".nl-count")).ToHaveTextAsync($"{coming} coming");
    }

    /// <summary>Another night is chosen while the one on show is being read: its late answer changes nothing, and the one chosen is followed.</summary>
    [Fact]
    public async Task Night_control_stays_on_the_night_chosen_last_whichever_answer_comes_first()
    {
        var voter = await ComingAsync("On the one chosen");
        GameNightDto other;
        PersonId organiser;
        using (var scope = app.Services.CreateScope())
        {
            organiser = (await scope.ServiceProvider.GetRequiredService<GameKnights.Membership.Contracts.IMembershipQueries>().GetOrganisersAsync(Ct))[0];
            var on = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(45);
            var made = await scope.ServiceProvider.GetRequiredService<IScheduleGameNight>().ScheduleAsync(
                new ScheduleGameNight(on, new TimeOnly(19, 0), new TimeOnly(23, 0), "Hall", null, null), organiser, Ct);
            Assert.True(made.IsSuccess, made.Refusal?.Message);
            other = made.Value!;
        }

        await DeliveredAsync();
        var page = await OpenAsync("/organiser/nights?night=" + other.Id.Value, organiser: true);
        var heading = page.Locator("h1");
        await Assertions.Expect(heading).ToContainTextAsync(other.Date.ToString("d MMMM", System.Globalization.CultureInfo.GetCultureInfo("en-GB")));
        // Longer than the one more read a new night's phases are given.
        await Task.Delay(1500, Ct);
        await SettledAsync();

        var left = app.Answers.Next(Control);
        // The page's own read, and those of the server drawing the new address: all are held, whichever comes first.
        HeldAnswers.Held[] chosen = [app.Answers.Next(Control), app.Answers.Next(Control), app.Answers.Next(Control)];
        using (var scope = app.Services.CreateScope())
        {
            Assert.True((await scope.ServiceProvider.GetRequiredService<IRegister>().RegisterAsync(other.Id, voter, voter, Channel.OpenLink, Ct)).IsSuccess);
        }

        await DeliveredAsync();
        await left.WorkedOut;
        await page.Locator($".night-list a[href$='{app.CurrentNight.Value}']").ClickAsync();
        await Task.WhenAll(chosen.Select(c => c.WorkedOut));
        left.Deliver();
        await Task.Delay(500, Ct);
        await PickAsync(voter);
        await DeliveredAsync();
        await Task.Delay(500, Ct);
        foreach (var answer in chosen)
        {
            answer.Deliver();
        }

        await Assertions.Expect(page.Locator(".night-list a[aria-current=page]")).ToHaveAttributeAsync("href", "/organiser/nights?night=" + app.CurrentNight.Value);
        await Assertions.Expect(HavePicked(page)).ToContainTextAsync($"{await PickedAsync()} of ");

        using (var scope = app.Services.CreateScope())
        {
            Assert.True((await scope.ServiceProvider.GetRequiredService<IScheduleNights>().CancelAsync(other.Id, organiser, Ct)).IsSuccess);
        }

        await DeliveredAsync();
    }

    /// <summary>A pick changes the points a host sees on their own games: those are read again, and the night is not.</summary>
    [Fact]
    public async Task While_Host_games_is_open_a_pick_reads_the_hosts_games_again_and_not_the_night()
    {
        var voter = await ComingAsync("Points");
        await DeliveredAsync();
        var page = await OpenAsync(app.NightPath + "?view=guided&host=1", organiser: true);
        await Assertions.Expect(page.Locator("[data-points]").First).ToBeVisibleAsync();
        await SettledAsync();

        var hostCall = $"{Night}/host-call";
        var (night, all) = (app.Answers.Asked(Night), app.Answers.AskedInAll);
        await PickAsync(voter);
        await DeliveredAsync();
        await SettledAsync();

        Assert.Equal(night, app.Answers.Asked(Night));
        Assert.True(app.Answers.AskedInAll == all + 1, $"Asked {app.Answers.AskedInAll - all} times; {hostCall} once is right.");
    }

    /// <summary>The Night page draws Sheet view again whenever it changes itself: the sheet has its own night, and does not read it for that.</summary>
    [Fact]
    public async Task Sheet_view_reads_its_night_as_it_opens_and_not_as_the_page_around_it_is_drawn()
    {
        await DeliveredAsync();
        await SettledAsync();
        var asked = app.Answers.Asked(Sheet);
        var page = await OpenAsync(app.NightPath + "?view=whole-night");
        await SettledAsync();
        // Once as the page is first drawn on the server, and once as it comes alive.
        Assert.Equal(asked + 2, app.Answers.Asked(Sheet));

        // The heading alone is read again: its page draws the sheet with it.
        var reading = app.Answers.Next(Night);
        await ComingAsync("Heading");
        await DeliveredAsync();
        await reading.WorkedOut;
        await SettledAsync();
        Assert.Equal(asked + 3, app.Answers.Asked(Sheet));
        reading.Deliver();
        await SettledAsync();
        Assert.Equal(asked + 3, app.Answers.Asked(Sheet));
        await Assertions.Expect(Live(page)).ToBeAttachedAsync();
    }

    [Fact]
    public async Task The_Night_page_asks_the_browser_once_for_all_it_holds()
    {
        var context = await app.Browser.NewContextAsync();
        await context.AddInitScriptAsync("""
            window.asked = [];
            let real;
            Object.defineProperty(window, 'gkNightPageHolds', { set(v) { real = v; }, get() { return (...a) => { window.asked.push('holds'); return real(...a); }; } });
            const evaluate = window.eval;
            window.eval = code => { if (code.includes('matchMedia')) window.asked.push(code); return evaluate(code); };
            const read = Storage.prototype.getItem;
            window.reads = [];
            Storage.prototype.getItem = function (key) { window.reads.push(key); return read.call(this, key); };
            """);
        var page = await context.NewPageAsync();
        await page.GotoAsync(app.BaseUrl + app.NightPath + "?view=guided");
        await Assertions.Expect(Live(page)).ToBeAttachedAsync();

        // The shared list (CompactList) asks for the width it folds at itself, on every page that has one.
        Assert.Equal(["holds"], (await page.EvaluateAsync<string[]>("window.asked")).Where(a => !a.Contains("min-width: 768px", StringComparison.Ordinal)));
        Assert.Single(await page.EvaluateAsync<string[]>("window.reads.filter(k => k.includes('filters'))"));
    }

    /// <summary>A pick made while the connection is down is on the page when it comes back, and after Reload page when it does not.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_page_that_lost_its_connection_ends_on_the_stored_picks(bool comesBack)
    {
        if (comesBack)
        {
            _kept.DisconnectedCircuitRetentionPeriod = TimeSpan.FromMinutes(1);
        }

        var name = comesBack ? "Back" : "Gone";
        var voter = await ComingAsync(name);
        await DeliveredAsync();
        var context = await app.Browser.NewContextAsync(new() { ViewportSize = new() { Width = 1280, Height = 800 } });
        var page = await context.NewPageAsync();
        var down = false;
        List<(IWebSocketRoute Page, IWebSocketRoute Server)> open = [];
        await page.RouteWebSocketAsync(new Regex("/_blazor"), socket =>
        {
            if (Volatile.Read(ref down))
            {
                _ = socket.CloseAsync();
                return;
            }

            open.Add((socket, socket.ConnectToServer()));
        });
        // With no socket to be had it would come back over plain requests.
        await page.RouteAsync(new Regex("/_blazor"), route => Volatile.Read(ref down) ? route.AbortAsync() : route.ContinueAsync());
        await page.GotoAsync(app.BaseUrl + app.NightPath + "?view=guided");
        await Assertions.Expect(Live(page)).ToBeAttachedAsync();
        Assert.NotEmpty(open);

        Volatile.Write(ref down, true);
        foreach (var (browser, server) in open)
        {
            await server.CloseAsync();
            await browser.CloseAsync();
        }

        var banner = page.Locator("#components-reconnect-modal");
        await Assertions.Expect(banner).ToBeVisibleAsync(new() { Timeout = 15_000 });
        var game = await PickAsync(voter);
        await DeliveredAsync();
        await Task.Delay(500, Ct);
        await Assertions.Expect(On(page, name)).Not.ToContainTextAsync(game);

        Volatile.Write(ref down, false);
        if (!comesBack)
        {
            await page.EvalOnSelectorAsync("#components-reconnect-modal", "e => { e.className = 'reconnect components-reconnect-failed'; }");
            await banner.Locator(".reconnect-failed").GetByRole(AriaRole.Button, new() { Name = "Reload page" }).ClickAsync();
        }

        await Assertions.Expect(On(page, name)).ToContainTextAsync(game, new() { Timeout = 30_000 });
        await Assertions.Expect(banner).ToBeHiddenAsync();
    }

    private async Task<IPage> OpenAsync(string path, PersonId? asThem = null, bool organiser = false)
    {
        var page = await (await app.Browser.NewContextAsync(new() { ViewportSize = new() { Width = 1280, Height = 800 } })).NewPageAsync();
        if (asThem is { } person)
        {
            await page.GotoAsync($"{app.BaseUrl}/attend/remember?link={Uri.EscapeDataString(Uri.UnescapeDataString(app.ClubLinkPath[3..]))}&person={person.Value}");
        }

        if (organiser)
        {
            await page.GotoAsync(app.BaseUrl + "/organiser/nights");
            await page.GetByRole(AriaRole.Button, new() { Name = "Alex Organiser" }).ClickAsync();
            await Assertions.Expect(Live(page)).ToBeAttachedAsync();
            await ClaimStep.AnswerNoneAsync(page, app.BaseUrl);
        }

        await page.GotoAsync(app.BaseUrl + path);
        await Assertions.Expect(Live(page)).ToBeAttachedAsync();
        return page;
    }

    /// <summary>Sheet view draws six cards at a time.</summary>
    private static async Task ShowEveryoneAsync(IPage page)
    {
        await Assertions.Expect(page.Locator("tr, [data-card=participant]").First).ToBeVisibleAsync();
        var more = page.Locator("[data-sheet]").GetByRole(AriaRole.Button, new() { Name = "Show more" });
        for (var i = 0; i < 10 && await more.CountAsync() > 0; i++)
        {
            var shown = await page.Locator("[data-card=participant]").CountAsync();
            await more.ClickAsync();
            await Assertions.Expect(page.Locator("[data-card=participant]")).Not.ToHaveCountAsync(shown);
        }
    }

    /// <summary>Brings into view someone the page is only now hearing of: with every card on show, "Show more" comes with them.</summary>
    private static async Task ShowAsync(IPage page, string name)
    {
        for (var tries = 0; tries < 50 && await On(page, name).CountAsync() == 0; tries++)
        {
            await Task.Delay(100, Ct);
            await ShowEveryoneAsync(page);
        }

        await Assertions.Expect(On(page, name)).ToBeVisibleAsync();
    }

    private async Task<PersonId> ComingAsync(string name, bool unheard = false, PersonId? who = null)
    {
        using var scope = app.Services.CreateScope();
        var person = who ?? (await scope.ServiceProvider.GetRequiredService<IAddNameOnlyMember>().AddAsync(name, null, Channel.OpenLink, Ct)).Value!.Id;
        if (unheard)
        {
            var db = scope.ServiceProvider.GetRequiredService<GameKnights.GameNights.Data.GameNightsDbContext>();
            await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
            {
                await using var both = await db.Database.BeginTransactionAsync(Ct);
                Assert.True((await scope.ServiceProvider.GetRequiredService<IRegister>().RegisterAsync(app.CurrentNight, person, person, Channel.OpenLink, Ct)).IsSuccess);
                db.RemoveRange(db.ChangeTracker.Entries<OutboxMessage>().Select(e => e.Entity).ToList());
                await db.SaveChangesAsync(Ct);
                await both.CommitAsync(Ct);
                return true;
            });
            return person;
        }

        var r = await scope.ServiceProvider.GetRequiredService<IRegister>().RegisterAsync(app.CurrentNight, person, person, Channel.OpenLink, Ct);
        Assert.True(r.IsSuccess, r.Refusal?.Message);
        return person;
    }

    /// <summary>Ranks one offered game, by its place in the list, and gives its name.</summary>
    private async Task<string> PickAsync(PersonId person, int which = 0)
    {
        using var scope = app.Services.CreateScope();
        var offered = (await scope.ServiceProvider.GetRequiredService<ISelectionQueries>().GetOfferedGamesAsync(app.CurrentNight, Ct)).Select(o => o.GameId).ToList();
        var games = (await scope.ServiceProvider.GetRequiredService<GameKnights.Library.Contracts.IGameQueries>().GetManyAsync(offered, Ct)).Values.OrderBy(g => g.Name).ToList();
        var cast = await scope.ServiceProvider.GetRequiredService<IRankOfferedGames>().CastAsync(app.CurrentNight, person, [games[which].Id], [], [], null, Channel.OpenLink, Ct);
        Assert.True(cast.IsSuccess, cast.Refusal?.Message);
        return games[which].Name;
    }

    private async Task<int> PickedAsync()
    {
        using var scope = app.Services.CreateScope();
        return (await scope.ServiceProvider.GetRequiredService<ISelectionQueries>().GetBallotsAsync(app.CurrentNight, Ct)).Count(b => b.HasChosen);
    }

    /// <summary>Every event so far has reached the open pages.</summary>
    private Task<int> DeliveredAsync() => app.Services.GetRequiredService<OutboxDispatcher>().DispatchPendingAsync(Ct);

    /// <summary>No page has asked for anything for a second.</summary>
    private async Task SettledAsync()
    {
        for (var (asked, quiet) = (-1, 0); quiet < 5;)
        {
            await Task.Delay(200, Ct);
            var now = app.Answers.AskedInAll;
            quiet = now == asked ? quiet + 1 : 0;
            asked = now;
        }
    }
}
