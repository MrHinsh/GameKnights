using GameKnights.GameNights.Contracts;
using GameKnights.Library.Contracts;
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
/// Sheet view and My account beside their boards (SheetView.dc.html, MyAccount.dc.html) on a phone (375x812) and a desktop,
/// with the boards' own people and games: nothing in any state is past the viewport's right edge outside Sheet view, and the
/// page never scrolls sideways. Set AUDIT_SHOTS to a folder to save each state as the board frame and the build side by side.
/// </summary>
public sealed class SheetViewBoardAuditTests : IAsyncLifetime
{
    /// <summary>A club for each size: the states follow on from each other, so neither can start from the other's end.</summary>
    private readonly OwnClubApp app = new();

    public ValueTask InitializeAsync() => app.InitializeAsync();

    public ValueTask DisposeAsync() => app.DisposeAsync();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static readonly (string Name, int Min, int Max, int Minutes, decimal Weight)[] Library =
    [
        ("Galactic Cruise", 1, 4, 150, 3.9m), ("Santa's Workshop (Second Edition)", 2, 5, 90, 2.1m), ("Smartphone Inc.", 1, 5, 90, 3.2m), ("Planet Unknown", 1, 6, 80, 2.6m),
        ("Lords of Waterdeep", 2, 5, 120, 2.5m), ("Terraforming Mars", 1, 5, 150, 3.3m), ("Codenames: Critical Role Adventures", 2, 8, 30, 1.3m), ("The Fox Experiment", 1, 4, 90, 2.8m),
        ("Space Cadets", 3, 6, 120, 2.8m), ("Sankoré: The Pride of Mansa Musa", 2, 4, 120, 3.8m), ("WunderWaffen", 2, 4, 90, 2.9m), ("Molly House", 3, 5, 120, 2.9m),
        ("Wingspan", 1, 5, 70, 2.5m), ("Azul", 2, 4, 45, 1.8m), ("Ticket to Ride", 2, 5, 60, 1.8m), ("Just One", 3, 7, 20, 1.0m), ("Pandemic", 2, 4, 45, 2.4m), ("Everdell", 1, 4, 80, 2.8m),
        ("Dixit", 3, 6, 30, 1.2m), ("Heat: Pedal to the Metal", 1, 6, 60, 2.2m), ("Isle of Skye", 2, 5, 50, 2.2m),
    ];

    /// <summary>Coming to the second night, after its three hosts: 16 in all, its limit.</summary>
    private static readonly string[] Coming = ["Sam", "Amber", "Chloe", "Martin", "Oscar", "Tara", "Finn", "Grace", "Maya", "Leo", "Quinn", "Nina", "William"];

    private async Task<T> UseAsync<T>(Func<IServiceProvider, Task<T>> use)
    {
        using var scope = app.Services.CreateScope();
        return await use(scope.ServiceProvider);
    }

    private sealed record Club(GameNightId Voting, GameNightId Offering, PersonId Sam, PersonId Kim, PersonId Organiser, Dictionary<string, GameId> Games, string Link);

    /// <summary>The boards' two nights: one with picking open, one full and with hosts still offering.</summary>
    private Task<Club> ArrangeAsync() => UseAsync(async sp =>
    {
        var organiser = (await sp.GetRequiredService<IMembershipQueries>().GetOrganisersAsync(Ct))[0];
        var people = sp.GetRequiredService<IPeopleQueries>();
        var sam = (await people.GetAccountsAsync(Ct)).Single(p => p.DisplayName == "Dana Player").Id;
        Assert.True((await sp.GetRequiredService<IMyAccount>().SaveAsync(sam, "Sam", null, Ct)).IsSuccess);
        var games = new Dictionary<string, GameId>();
        foreach (var g in Library)
        {
            var added = await sp.GetRequiredService<IFindAGame>().AddNotOnBggAsync(new OwnGameInput(g.Name, g.Min, g.Max, g.Minutes, g.Weight), organiser, Ct);
            Assert.True(added.IsSuccess, added.Refusal?.Message);
            games[g.Name] = added.Value!.Id;
        }

        var known = new Dictionary<string, PersonId> { ["Sam"] = sam };
        async Task<PersonId> PersonAsync(string name)
        {
            if (!known.TryGetValue(name, out var id))
            {
                var added = await sp.GetRequiredService<IAddNameOnlyMember>().AddAsync(name, null, Channel.OpenLink, Ct);
                id = added.IsSuccess ? added.Value!.Id : (await people.GetNameOnlyMembersAsync(Ct)).Single(p => string.Equals(p.DisplayName, name, StringComparison.OrdinalIgnoreCase)).Id;
                known[name] = id;
            }

            return id;
        }

        async Task<GameNightId> NightAsync(DayOfWeek day, int after)
        {
            var date = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(after);
            while (date.DayOfWeek != day)
            {
                date = date.AddDays(1);
            }

            var opened = await sp.GetRequiredService<IScheduleNights>().CreateOneOffAsync(new OneOffNightRequest(date, new TimeOnly(18, 30), new TimeOnly(22, 30), null, null, null), organiser, Ct);
            Assert.True(opened.IsSuccess, opened.Refusal?.Message);
            for (var i = 0; i < 50 && (await sp.GetRequiredService<ISelectionQueries>().GetPhasesAsync(opened.Value!.Id, Ct)).Count == 0; i++)
            {
                await sp.GetRequiredService<OutboxDispatcher>().DispatchPendingAsync(Ct);
                await Task.Delay(100, Ct);
            }

            return opened.Value!.Id;
        }

        async Task HostAsync(GameNightId night, string host, params string[] offered)
        {
            foreach (var game in offered)
            {
                var r = await sp.GetRequiredService<INominate>().NominateForAsync(new NominateRequest(night, games[game], false, null, null), await PersonAsync(host), organiser, Channel.SignedIn, Ct);
                Assert.True(r.IsSuccess, r.Refusal?.Message);
                if (game != "Sankoré: The Pride of Mansa Musa")
                {
                    await sp.GetRequiredService<INominate>().SetTutorialLinkAsync(night, r.Value!.NominationId, "https://example.test/how-to-play", organiser, Channel.SignedIn, Ct);
                }
            }

            await sp.GetRequiredService<OutboxDispatcher>().DispatchPendingAsync(Ct);
        }

        async Task ComeAsync(GameNightId night, string name)
        {
            var r = await sp.GetRequiredService<IRegister>().RegisterAsync(night, await PersonAsync(name), organiser, Channel.Proxy, Ct);
            Assert.True(r.IsSuccess, r.Refusal?.Message);
        }

        async Task PickAsync(GameNightId night, string name, string[] ranks, params string[] ok)
        {
            var r = await sp.GetRequiredService<IRankOfferedGames>().CastAsync(night, await PersonAsync(name), [.. ranks.Select(x => games[x])], [.. ok.Select(x => games[x])], [], organiser, Channel.Proxy, Ct);
            Assert.True(r.IsSuccess, r.Refusal?.Message);
        }

        var voting = await NightAsync(DayOfWeek.Monday, 5);
        await HostAsync(voting, "Hannah", "Galactic Cruise", "Space Cadets", "Sankoré: The Pride of Mansa Musa");
        await HostAsync(voting, "Jasmine", "Santa's Workshop (Second Edition)");
        await HostAsync(voting, "Isaac", "Smartphone Inc.", "Lords of Waterdeep", "The Fox Experiment");
        await HostAsync(voting, "Alex", "Planet Unknown", "Terraforming Mars", "Codenames: Critical Role Adventures");
        await ComeAsync(voting, "Sam");
        await ComeAsync(voting, "Amber");
        // Last, so Hannah stays Host 01; it is in no drawn cell.
        await HostAsync(voting, "Kieran", "WunderWaffen");
        for (var i = 0; i < 12; i++)
        {
            await ComeAsync(voting, $"Guest {i + 1}");
        }

        Assert.True((await sp.GetRequiredService<IControlPhases>().CloseAsync(voting, "HostCall", organiser, Ct)).IsSuccess);
        await PickAsync(voting, "Hannah", ["Galactic Cruise", "Sankoré: The Pride of Mansa Musa", "Space Cadets"]);
        await PickAsync(voting, "Jasmine", ["Santa's Workshop (Second Edition)", "The Fox Experiment"], "Planet Unknown");
        await PickAsync(voting, "Isaac", ["Terraforming Mars", "The Fox Experiment", "Lords of Waterdeep"], "Space Cadets");
        await PickAsync(voting, "Alex", ["Santa's Workshop (Second Edition)", "Planet Unknown", "Codenames: Critical Role Adventures"], "Terraforming Mars", "Smartphone Inc.");

        var offering = await NightAsync(DayOfWeek.Thursday, 5);
        await HostAsync(offering, "Robin", "Wingspan", "Azul", "Ticket to Ride");
        await HostAsync(offering, "Ellis", "Just One", "Pandemic");
        await HostAsync(offering, "Isla", "Everdell", "Dixit", "Heat: Pedal to the Metal");
        foreach (var name in Coming)
        {
            await ComeAsync(offering, name);
        }

        Assert.True((await sp.GetRequiredService<IScheduleNights>().ChangeAsync(offering, new NightChange(Capacity: 16), organiser, Ct)).IsSuccess);
        var link = await sp.GetRequiredService<IClubLink>().GetTokenAsync(Ct);
        return new Club(voting, offering, sam, await PersonAsync("Kim"), organiser, games, Uri.EscapeDataString(link));
    });

    /// <summary>The approved board look: the role values the boards' frames set in shell.css, on the build.</summary>
    private static async Task LookAsync(IPage page)
    {
        var css = await File.ReadAllTextAsync(new Uri(Board("shared/shell.css")).LocalPath, Ct);
        var from = css.IndexOf('{', css.IndexOf(".gk-frame[data-theme],.gk-frame{", StringComparison.Ordinal));
        await page.AddStyleTagAsync(new() { Content = "html,html[data-theme]" + css[from..(css.IndexOf('}', from) + 1)] });
    }

    private static string Board(string path, [System.Runtime.CompilerServices.CallerFilePath] string here = "")
    {
        var dir = new DirectoryInfo(Path.GetDirectoryName(here)!);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "docs", "design-canvas")))
        {
            dir = dir.Parent;
        }

        return new Uri(Path.Combine(dir!.FullName, "docs", "design-canvas", path)).AbsoluteUri;
    }

    /// <summary>The board beside the build, when AUDIT_SHOTS names a folder; always that nothing is cut off at the right.</summary>
    private async Task ShotAsync(IPage page, string name, string board, string? label, bool full = false)
    {
        var width = page.ViewportSize!.Width;
        var past = await page.EvaluateAsync<string[]>("() => [...document.querySelectorAll('body *')].filter(e => !e.closest('[data-sheet]') && e.getBoundingClientRect().width > 0 && e.getBoundingClientRect().right > document.documentElement.clientWidth + 0.5).map(e => e.tagName + '.' + e.className)");
        Assert.True(past.Length == 0, $"{name} at {width}: past the right edge: {string.Join(", ", past)}");
        await MyPagesTests.NoSideScrollAsync(page);
        // A sheet dims everything behind it, scrolled or not, and its Close is never under the header.
        Assert.True(await page.EvaluateAsync<bool>("""
            () => {
              const b = document.querySelector('.sv-backdrop'), h = document.querySelector('.topbar').getBoundingClientRect(), d = document.querySelector('.sv-dialog')?.getBoundingClientRect();
              return !b || (b.getBoundingClientRect().top === 0 && (h.bottom <= 0 || d.top >= h.bottom));
            }
            """), $"{name} at {width}: the sheet is under the header, or leaves part of the page undimmed.");
        if (Environment.GetEnvironmentVariable("AUDIT_SHOTS") is not { Length: > 0 } folder)
        {
            return;
        }

        Directory.CreateDirectory(folder);
        await LookAsync(page);
        await page.WaitForTimeoutAsync(200);
        var build = Convert.ToBase64String(await page.ScreenshotAsync(new() { FullPage = full }));
        var left = "";
        if (label is not null)
        {
            var b = await (await app.Browser.NewContextAsync(new() { ViewportSize = new() { Width = 1500, Height = 1000 } })).NewPageAsync();
            await b.GotoAsync(Board(board));
            // The frames are drawn at 390 wide; here at the size the build is looked at.
            await b.AddStyleTagAsync(new() { Content = $".gk-phone{{width:375px;height:{(full ? "auto" : "812px")};border-radius:0}}" });
            var frame = b.Locator(".gk-frame-wrap").Filter(new() { HasText = label }).Locator(".gk-frame").First;
            left = $"<figure><figcaption>Board · {label}</figcaption><img src=\"data:image/png;base64,{Convert.ToBase64String(await frame.ScreenshotAsync())}\"></figure>";
            await b.Context.CloseAsync();
        }

        var side = await (await app.Browser.NewContextAsync(new() { ViewportSize = new() { Width = (2 * Math.Max(width, 375)) + 60, Height = 400 } })).NewPageAsync();
        await side.SetContentAsync($"<body style=\"margin:0;font:600 14px sans-serif;display:flex;gap:20px;padding:10px;align-items:flex-start\"><style>figure{{margin:0}}</style>{left}<figure><figcaption>Build {width}</figcaption><img src=\"data:image/png;base64,{build}\"></figure></body>");
        await side.ScreenshotAsync(new() { Path = Path.Combine(folder, $"{name}-{width}.png"), FullPage = true });
        await side.Context.CloseAsync();
    }

    [Theory]
    [InlineData(375, 812)]
    [InlineData(1280, 900)]
    public async Task Every_state_the_boards_draw_fits_and_can_be_kept_beside_its_board(int width, int height)
    {
        const string sheet = "selection/modes/democracy/SheetView.dc.html", account = "hosts/core/MyAccount.dc.html";
        var phone = width < 768;
        var club = await ArrangeAsync();

        async Task<IPage> PageAsync() => await (await app.Browser.NewContextAsync(new() { ViewportSize = new() { Width = width, Height = height }, IsMobile = phone, HasTouch = phone })).NewPageAsync();
        async Task OpenAsync(IPage page, GameNightId night, bool atMine = false)
        {
            await page.GotoAsync($"{app.BaseUrl}/n/{club.Link}/nights/{night.Value}?view=whole-night");
            await Assertions.Expect(page.Locator("[data-sheet-live=true]")).ToBeAttachedAsync();
            if (atMine)
            {
                await page.EvaluateAsync("() => gkShowOwnCards()");
            }
        }
        // As the boards' frames without a scroll of their own: the top of the page and the first column, behind the sheet.
        static Task TopAsync(IPage page) => page.EvaluateAsync("() => { scrollTo(0, 0); document.querySelector('[data-sheet]').scrollLeft = 0; }");
        static ILocator Mine(IPage page, string cell) => page.Locator(".sv-mine").GetByRole(AriaRole.Button, new() { NameRegex = new("^" + cell) });
        static Task CloseAsync(IPage page) => page.GetByRole(AriaRole.Button, new() { Name = "Close", Exact = true }).ClickAsync();
        Task CastAsync(string[] ranks, string[] ok, bool any) => UseAsync(async sp =>
        {
            var r = await sp.GetRequiredService<IRankOfferedGames>().CastAsync(club.Voting, club.Sam, [.. ranks.Select(x => x.Length == 0 ? new GameId(Guid.Empty) : club.Games[x])], [.. ok.Select(x => club.Games[x])], [], club.Sam, Channel.SignedIn, Ct, null, any);
            Assert.True(r.IsSuccess, r.Refusal?.Message);
            return true;
        });

        var visitor = await PageAsync();
        await OpenAsync(visitor, club.Voting);
        await visitor.GetByRole(AriaRole.Button, new() { Name = "+ Attending this week" }).ClickAsync();
        await visitor.GetByLabel("Your name").FillAsync("Sa");
        await visitor.WaitForTimeoutAsync(600);
        await TopAsync(visitor);
        await ShotAsync(visitor, "01-visitor-join-name", sheet, phone ? "Phone 1 " : null);

        var sam = await PageAsync();
        await sam.GotoAsync(app.BaseUrl + "/me");
        await sam.GetByRole(AriaRole.Button, new() { Name = "Sam", Exact = true }).ClickAsync();
        await Assertions.Expect(sam.Locator("[data-live=true]").First).ToBeAttachedAsync();
        await ClaimStep.AnswerNoneAsync(sam, app.BaseUrl);

        await CastAsync(["Galactic Cruise", "WunderWaffen", "Sankoré: The Pride of Mansa Musa"], ["Terraforming Mars"], false);
        await OpenAsync(sam, club.Voting);
        await Mine(sam, "2nd Choice").ClickAsync();
        await TopAsync(sam);
        await ShotAsync(sam, "02-second-choice", sheet, phone ? "Phone 2 " : null);
        await CloseAsync(sam);
        await Mine(sam, "Also happy").ClickAsync();
        await TopAsync(sam);
        await ShotAsync(sam, "03-also-happy", sheet, phone ? null : "Desktop · Sam, signed in");
        await CloseAsync(sam);
        await Mine(sam, "Participant").ClickAsync();
        await ShotAsync(sam, "08-withdraw", sheet, phone ? "Phone 8 " : null);
        await CastAsync(["", "", "Sankoré: The Pride of Mansa Musa"], ["Terraforming Mars"], false);
        await OpenAsync(sam, club.Voting, atMine: phone);
        await ShotAsync(sam, "06-only-a-3rd", sheet, phone ? "Phone 6 " : "Desktop · Sam · only a 3rd", full: !phone);
        await CastAsync([], [], true);
        await OpenAsync(sam, club.Voting, atMine: phone);
        await ShotAsync(sam, "11-any-game", sheet, phone ? "Phone 11 " : "Desktop · Sam · any game", full: !phone);

        await OpenAsync(visitor, club.Offering);
        await ShotAsync(visitor, "04-full-visitor", sheet, phone ? "Phone 3 " : null, full: false);
        await OpenAsync(sam, club.Offering);
        await sam.GetByRole(AriaRole.Button, new() { Name = "Host games" }).ClickAsync();
        await sam.GetByLabel("Game name or BoardGameGeek link").FillAsync("Cascadia");
        await sam.GetByLabel("Game name or BoardGameGeek link").PressAsync("Enter");
        await Assertions.Expect(sam.GetByRole(AriaRole.List, new() { Name = "Search results" })).ToBeVisibleAsync();
        await TopAsync(sam);
        await ShotAsync(sam, "05-host-games", sheet, phone ? "Phone 4 " : null);
        await UseAsync(async sp =>
        {
            var r = await sp.GetRequiredService<INominate>().NominateForAsync(new NominateRequest(club.Offering, club.Games["Isle of Skye"], false, null, null, 2), club.Sam, club.Organiser, Channel.SignedIn, Ct);
            Assert.True(r.IsSuccess, r.Refusal?.Message);
            await sp.GetRequiredService<OutboxDispatcher>().DispatchPendingAsync(Ct);
            return true;
        });
        await OpenAsync(sam, club.Offering, atMine: phone);
        await sam.EvaluateAsync("() => document.querySelector('[data-card=host].sv-mine').scrollIntoView({ block: 'center', inline: 'center' })");
        await ShotAsync(sam, "07-hosting-game-2", sheet, phone ? "Phone 7 " : "Desktop · Sam hosting", full: !phone);
        await Mine(sam, "Game 2").ClickAsync();
        await ShotAsync(sam, "05b-tapping-game-2", sheet, phone ? "Phone 5 " : null);
        await CloseAsync(sam);
        await Mine(sam, "Participant").ClickAsync();
        await ShotAsync(sam, "10-host-withdraw", sheet, phone ? "Phone 10 " : null);

        await UseAsync(async sp => (await sp.GetRequiredService<IRegister>().WaitForPlaceAsync(club.Offering, club.Kim, club.Organiser, Channel.Proxy, Ct)).IsSuccess);
        var kim = await PageAsync();
        await kim.GotoAsync($"{app.BaseUrl}/attend/remember?link={club.Link}&person={club.Kim.Value}&returnUrl=%2F");
        await OpenAsync(kim, club.Offering);
        await Mine(kim, "Reserve 1").ClickAsync();
        await ShotAsync(kim, "09-reserve-leaves", sheet, phone ? "Phone 9 " : null);

        await UseAsync(async sp => (await sp.GetRequiredService<IMyAccount>().SetNotificationsEmailAsync(club.Sam, "sam.games@example.net", Ct)).IsSuccess);
        await sam.GotoAsync(app.BaseUrl + "/me");
        await Assertions.Expect(sam.Locator("[data-live=true]").First).ToBeAttachedAsync();
        await ShotAsync(sam, "12-my-account", account, phone ? "Phone · member Sam · saved" : "Desktop · member Sam", full: true);
        await sam.GetByLabel("BGG username").FillAsync("sampike");
        await Assertions.Expect(sam.Locator(".save-bar.show")).ToBeVisibleAsync();
        await ShotAsync(sam, "13-my-account-save-bar", account, null);
        await UseAsync(async sp => (await sp.GetRequiredService<IMyAccount>().SetNotificationsEmailAsync(club.Sam, null, Ct)).IsSuccess);
        await sam.GetByRole(AriaRole.Button, new() { Name = "Cancel" }).First.ClickAsync();
        await sam.GotoAsync(app.BaseUrl + "/me");
        await Assertions.Expect(sam.Locator("[data-live=true]").First).ToBeAttachedAsync();
        await ShotAsync(sam, "14-my-account-no-email", account, phone ? "Phone · member Sam · no notifications email" : null, full: true);
    }
}