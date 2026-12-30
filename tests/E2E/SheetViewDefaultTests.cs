using System.Text.RegularExpressions;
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
/// Sheet view as the club's Default view (#113): "Can't come?" on Nights still reaches withdrawing, the old hosting
/// links open Sheet view's own Host games, a refused save keeps its message, a night that ranks more than three games still
/// works from three cells, and the words about places are true.
/// </summary>
[Collection(OwnNightsAppCollection.Name)]
public class SheetViewDefaultTests(RunningApp app)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static int _nights;

    public static TheoryData<int, int> Sizes => new() { { 390, 844 }, { 1280, 800 } };

    private sealed record Night(GameNightId Id, PersonId Organiser, IReadOnlyList<(string Name, GameId Game)> Games);

    private async Task<T> UseAsync<T>(Func<IServiceProvider, Task<T>> use)
    {
        using var scope = app.Services.CreateScope();
        return await use(scope.ServiceProvider);
    }

    private Task<PersonId> OrganiserAsync() => UseAsync(async sp => (await sp.GetRequiredService<IMembershipQueries>().GetOrganisersAsync(Ct))[0]);

    private async Task ClubAsync(ClubSettingsChange change)
    {
        var organiser = await OrganiserAsync();
        var set = await UseAsync(sp => sp.GetRequiredService<IChangeClubSettings>().ChangeAsync(change, organiser, Ct));
        Assert.True(set.IsSuccess, set.Refusal?.Message);
    }

    private Task SheetDefaultAsync(bool viewSwitch = true) => ClubAsync(new ClubSettingsChange(NightPresentation: NightPresentation.WholeNight, OfferNightPresentationChoice: viewSwitch));

    private Task BackAsync() => ClubAsync(new ClubSettingsChange(NightPresentation: NightPresentation.Guided, OfferNightPresentationChoice: true, MaxRanks: 3));

    /// <summary>A night of its own with five games offered; its Host call open, or closed so voting is open.</summary>
    private Task<Night> NightAsync(bool voting) => UseAsync(async sp =>
    {
        var organisers = await sp.GetRequiredService<IMembershipQueries>().GetOrganisersAsync(Ct);
        var opened = await sp.GetRequiredService<IScheduleNights>().CreateOneOffAsync(
            new OneOffNightRequest(DateOnly.FromDateTime(DateTime.UtcNow).AddDays(260 + Interlocked.Increment(ref _nights)), new TimeOnly(19, 0), null, "Default view", null, null), organisers[0], Ct);
        Assert.True(opened.IsSuccess, opened.Refusal?.Message);
        var night = opened.Value!.Id;
        var selection = sp.GetRequiredService<ISelectionQueries>();
        for (var i = 0; i < 50 && (await selection.GetPhasesAsync(night, Ct)).Count == 0; i++)
        {
            await sp.GetRequiredService<OutboxDispatcher>().DispatchPendingAsync(Ct);
            await Task.Delay(100, Ct);
        }

        var library = await sp.GetRequiredService<GameKnights.Library.Contracts.IGameQueries>().GetManyAsync((await selection.GetOfferedGamesAsync(app.CurrentNight, Ct)).Select(o => o.GameId), Ct);
        var games = library.Values.OrderBy(g => g.Name).Take(6).Select(g => (g.Name, g.Id)).ToList();
        foreach (var (game, i) in games.Take(5).Select((g, i) => (g, i)))
        {
            var offered = await sp.GetRequiredService<INominate>().NominateForAsync(new NominateRequest(night, game.Id, false, null, null), organisers[i / 3], organisers[0], Channel.SignedIn, Ct);
            Assert.True(offered.IsSuccess, offered.Refusal?.Message);
        }

        await sp.GetRequiredService<OutboxDispatcher>().DispatchPendingAsync(Ct);
        if (voting)
        {
            Assert.True((await sp.GetRequiredService<IControlPhases>().CloseAsync(night, "HostCall", organisers[0], Ct)).IsSuccess);
        }

        return new Night(night, organisers[0], games);
    });

    private Task<(PersonId Id, string Name)> NameAsync() => UseAsync(async sp =>
    {
        var name = "Def" + Guid.NewGuid().ToString("N")[..7];
        return ((await sp.GetRequiredService<IAddNameOnlyMember>().AddAsync(name, null, Channel.OpenLink, Ct)).Value!.Id, name);
    });

    private async Task RegisterAsync(GameNightId night, PersonId person)
    {
        var organiser = await OrganiserAsync();
        var r = await UseAsync(sp => sp.GetRequiredService<IRegister>().RegisterAsync(night, person, organiser, Channel.Proxy, Ct));
        Assert.True(r.IsSuccess, r.Refusal?.Message);
    }

    private async Task LimitAsync(GameNightId night, int limit)
    {
        var organiser = await OrganiserAsync();
        var r = await UseAsync(sp => sp.GetRequiredService<IScheduleNights>().ChangeAsync(night, new NightChange(Capacity: limit), organiser, Ct));
        Assert.True(r.IsSuccess, r.Refusal?.Message);
    }

    /// <summary>
    /// Moves when a night's host call opens, saying nothing: in the future it waits for its time; in the past it is open and no
    /// free place has been given yet (the moment before the event is handled).
    /// </summary>
    private Task<int> HostCallOpensAsync(GameNightId night, DateTimeOffset at) => UseAsync(async sp =>
    {
        // What the night has already said is delivered first, so nothing of it gives a place later.
        await sp.GetRequiredService<IAdvanceDuePhases>().AdvanceAsync(Ct);
        await sp.GetRequiredService<OutboxDispatcher>().DispatchPendingAsync(Ct);
        var db = sp.GetRequiredService<GameKnights.Selection.Data.SelectionDbContext>();
        var phase = await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.SingleAsync(db.Set<GameKnights.Selection.Domain.Phases.Phase>(), p => p.GameNightId == night && p.Kind == "HostCall", Ct);
        db.Entry(phase).Property(p => p.OpensAt).CurrentValue = at;
        // Announced already, so the minute worker says nothing about it either.
        db.Entry(phase).Property(p => p.Announced).CurrentValue = GameKnights.Selection.Domain.Phases.PhaseState.Open;
        return await db.SaveChangesAsync(Ct);
    });

    private async Task ReserveAsync(GameNightId night, PersonId person)
    {
        var organiser = await OrganiserAsync();
        var r = await UseAsync(sp => sp.GetRequiredService<IRegister>().WaitForPlaceAsync(night, person, organiser, Channel.Proxy, Ct));
        Assert.True(r.IsSuccess, r.Refusal?.Message);
    }

    private Task<int> ComingAsync(GameNightId night) => UseAsync(async sp => (await sp.GetRequiredService<IGameNightQueries>().GetRegistrationsAsync(night, Ct)).Count);

    private async Task<IPage> PageAsync(int width, int height, PersonId? remembered = null)
    {
        var page = await (await app.Browser.NewContextAsync(new() { ViewportSize = new() { Width = width, Height = height }, IsMobile = width < 768, HasTouch = width < 768 })).NewPageAsync();
        if (remembered is { } person)
        {
            await page.GotoAsync($"{app.BaseUrl}/attend/remember?link={Uri.EscapeDataString(app.ClubLinkPath[3..])}&person={person.Value}&returnUrl=%2F");
        }

        return page;
    }

    private string PathOf(GameNightId night) => $"{app.BaseUrl}{app.ClubLinkPath}/nights/{night.Value}";

    private static Task SheetAsync(IPage page) => Assertions.Expect(page.Locator("[data-sheet-live=true]")).ToBeAttachedAsync();

    private static Task LiveAsync(IPage page) => Assertions.Expect(page.Locator("[data-live=true]").First).ToBeAttachedAsync();

    private static ILocator Alert(ILocator scope) => scope.GetByRole(AriaRole.Alert);

    /// <summary>"Can't come?" on Nights opens the Night page with its withdraw sheet, for this visit only, whatever view is kept or the club starts on.</summary>
    [Theory]
    [MemberData(nameof(Sizes))]
    public async Task Cant_come_on_Nights_opens_the_Night_pages_withdraw_sheet_with_the_view_switch_off(int width, int height)
    {
        var (person, _) = await NameAsync();
        await RegisterAsync(app.CurrentNight, person);
        await SheetDefaultAsync(viewSwitch: false);
        try
        {
            var page = await PageAsync(width, height, person);
            await page.GotoAsync(app.BaseUrl + app.ClubLinkPath);
            await LiveAsync(page);
            var card = page.Locator("article").Filter(new() { Has = page.Locator($"a[href$='{app.CurrentNight.Value}']") }).First;
            await card.GetByRole(AriaRole.Link, new() { NameRegex = new Regex("^Can't come\\?: ") }).ClickAsync();

            await page.WaitForURLAsync(new Regex(@"\?view=guided#change$"));
            await LiveAsync(page);
            await Assertions.Expect(page.Locator(".np-hero .np-coming")).ToBeVisibleAsync();
            await page.GetByRole(AriaRole.Dialog, new() { Name = "Can't come?" }).GetByRole(AriaRole.Button, new() { Name = "Withdraw from this night" }).ClickAsync();
            await Assertions.Expect(page.Locator(".np-hero .np-coming")).ToHaveCountAsync(0);

            // For this visit only: nothing was kept, and the night still opens in the club's Default view.
            Assert.Null(await UseAsync(sp => sp.GetRequiredService<INightPresentations>().GetAsync(person, Ct)));
            await page.GotoAsync(PathOf(app.CurrentNight));
            await SheetAsync(page);
        }
        finally
        {
            await BackAsync();
        }
    }

    /// <summary>A name-only member's own choice is read by the browser's own call, which reads that alone and never the whole Democracy night.</summary>
    [Theory]
    [MemberData(nameof(Sizes))]
    public async Task A_name_only_members_own_view_is_read_alone(int width, int height)
    {
        var (person, _) = await NameAsync();
        await RegisterAsync(app.CurrentNight, person);
        Assert.True(await UseAsync(async sp => (await sp.GetRequiredService<INightPresentations>().SetAsync(person, NightPresentation.Guided, Ct)).IsSuccess));
        await SheetDefaultAsync();
        try
        {
            var page = await PageAsync(width, height, person);
            var whole = 0;
            page.Request += (_, r) => whole += r.Url.Contains("/democracy", StringComparison.Ordinal) ? 1 : 0;
            var read = await page.RunAndWaitForResponseAsync(() => page.GotoAsync(PathOf(app.CurrentNight)), r => r.Url.EndsWith("/api/me/night-presentation", StringComparison.Ordinal));
            Assert.Equal("guided", (await read.JsonAsync())!.Value.GetProperty("nightPresentation").GetString());
            await LiveAsync(page);
            await Assertions.Expect(page.Locator(".np-hero .np-coming")).ToBeVisibleAsync();
            Assert.Equal(0, whole);
        }
        finally
        {
            await BackAsync();
        }
    }

    /// <summary>The "You have a place" message says to withdraw, so its link opens the Night page, where that is.</summary>
    [Fact]
    public async Task The_You_have_a_place_link_opens_the_Night_page()
    {
        var night = await NightAsync(voting: true);
        var ann = await UseAsync(async sp => (await sp.GetRequiredService<IPeopleQueries>().GetAccountsAsync(Ct)).Single(p => p.DisplayName == "Dana Player").Id);
        var (leaving, _) = await NameAsync();
        await RegisterAsync(night.Id, leaving);
        await LimitAsync(night.Id, await ComingAsync(night.Id));
        await ReserveAsync(night.Id, ann);
        await UseAsync(async sp => (await sp.GetRequiredService<IRegister>().WithdrawAsync(night.Id, leaving, night.Organiser, Channel.Proxy, Ct)).IsSuccess);
        GameKnights.Notifications.Domain.Message? message = null;
        for (var i = 0; i < 50 && message is null; i++)
        {
            await UseAsync(async sp => await sp.GetRequiredService<OutboxDispatcher>().DispatchPendingAsync(Ct));
            message = await UseAsync(sp => Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.FirstOrDefaultAsync(
                sp.GetRequiredService<GameKnights.Notifications.Data.NotificationsDbContext>().Set<GameKnights.Notifications.Domain.Message>()
                    .Where(m => m.GameNightId == night.Id && m.Kind == GameKnights.Notifications.Domain.MessageKind.PlaceOnNight), Ct));
            await Task.Delay(100, Ct);
        }

        await SheetDefaultAsync(viewSwitch: false);
        try
        {
            var page = await PageAsync(390, 844);
            await page.GotoAsync(app.BaseUrl + "/me");
            await page.GetByRole(AriaRole.Button, new() { Name = "Dana Player" }).ClickAsync();
            await LiveAsync(page);
            await ClaimStep.AnswerNoneAsync(page, app.BaseUrl);
            await page.GotoAsync(app.BaseUrl + new Uri(message!.Link).PathAndQuery);
            await Assertions.Expect(page.Locator(".np-hero").GetByRole(AriaRole.Button, new() { Name = "Can't come?" })).ToBeEnabledAsync();
        }
        finally
        {
            await BackAsync();
        }
    }

    [Theory]
    [MemberData(nameof(Sizes))]
    public async Task The_hosting_links_open_Sheet_views_own_Host_games(int width, int height)
    {
        var night = await NightAsync(voting: false);
        var (person, _) = await NameAsync();
        await RegisterAsync(night.Id, person);
        await SheetDefaultAsync();
        try
        {
            var page = await PageAsync(width, height, person);
            foreach (var path in new[] { PathOf(night.Id) + "?host=1", PathOf(night.Id) + "/host" })
            {
                await page.GotoAsync(path);
                await SheetAsync(page);
                var host = page.GetByRole(AriaRole.Dialog, new() { Name = "Host games" });
                await Assertions.Expect(host.GetByLabel("Game name or BoardGameGeek link")).ToBeVisibleAsync();
                await host.GetByRole(AriaRole.Button, new() { Name = "Close" }).ClickAsync();
                await Assertions.Expect(page.GetByRole(AriaRole.Dialog)).ToHaveCountAsync(0);
            }

            // Closed, it stays closed when Sheet view updates.
            await OfferAsync(night);
            await Assertions.Expect(page.Locator(".sv-host")).ToContainTextAsync(night.Games[5].Name);
            await Assertions.Expect(page.GetByRole(AriaRole.Dialog)).ToHaveCountAsync(0);

            // A visitor with no name gives it first, as from Sheet view's own "Host games".
            var visitor = await PageAsync(width, height);
            await visitor.GotoAsync(PathOf(night.Id) + "?host=1");
            await SheetAsync(visitor);
            await Assertions.Expect(visitor.GetByRole(AriaRole.Dialog, new() { Name = "Join name" })).ToBeVisibleAsync();
        }
        finally
        {
            await BackAsync();
        }
    }

    [Fact]
    public async Task Host_call_opens_Host_games_on_Sheet_view_for_a_signed_in_host()
    {
        await SheetDefaultAsync();
        try
        {
            var page = await PageAsync(1280, 800);
            await page.GotoAsync(app.BaseUrl + "/me");
            await page.GetByRole(AriaRole.Button, new() { Name = "Alex Organiser" }).ClickAsync();
            await LiveAsync(page);
            await ClaimStep.AnswerNoneAsync(page, app.BaseUrl);
            await page.GotoAsync(app.BaseUrl + "/host-call");
            await SheetAsync(page);
            await Assertions.Expect(page.GetByRole(AriaRole.Dialog, new() { Name = "Host games" })).ToBeVisibleAsync();
        }
        finally
        {
            await BackAsync();
        }
    }

    /// <summary>The sixth game, offered by an organiser: everyone with the night open gets a live update.</summary>
    private Task<bool> OfferAsync(Night night) => UseAsync(async sp =>
    {
        var hosts = await sp.GetRequiredService<IMembershipQueries>().GetOrganisersAsync(Ct);
        var offered = await sp.GetRequiredService<INominate>().NominateForAsync(new NominateRequest(night.Id, night.Games[5].Game, false, null, null), hosts[1], night.Organiser, Channel.SignedIn, Ct);
        Assert.True(offered.IsSuccess, offered.Refusal?.Message);
        await sp.GetRequiredService<OutboxDispatcher>().DispatchPendingAsync(Ct);
        return true;
    });

    [Fact]
    public async Task A_refused_saves_message_stays_through_a_live_update_until_you_act_again()
    {
        var night = await NightAsync(voting: true);
        var (person, _) = await NameAsync();
        await RegisterAsync(night.Id, person);
        var page = await PageAsync(1280, 800, person);
        await page.GotoAsync(PathOf(night.Id) + "?view=whole-night");
        await SheetAsync(page);
        await page.Locator("[data-mine=true]").GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^1st Choice") }).ClickAsync();
        var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Your 1st choice" });
        // The page has yet to hear that voting closed, so the choice is still there to press.
        var closed = app.Answers.Next($"/api/nights/{night.Id.Value}/democracy");
        await UseAsync(async sp => (await sp.GetRequiredService<IControlPhases>().CloseAsync(night.Id, "Voting", night.Organiser, Ct)).IsSuccess);
        await dialog.GetByRole(AriaRole.Button, new() { Name = $"Choose {night.Games[0].Name} as your 1st choice" }).ClickAsync();
        closed.Deliver();
        await Assertions.Expect(Alert(dialog)).ToHaveTextAsync("Voting has closed for this game night.");

        await OfferAsync(night);
        await Assertions.Expect(page.Locator(".sv-host")).ToContainTextAsync(night.Games[5].Name);
        await Assertions.Expect(Alert(dialog)).ToHaveTextAsync("Voting has closed for this game night.");

        // Closing the sheet keeps it in view; the next thing they do clears it.
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Close" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Alert)).ToHaveTextAsync("Voting has closed for this game night.");
        await page.Locator("[data-mine=true]").GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^2nd Choice") }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Dialog, new() { Name = "Your 2nd choice" })).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Alert)).ToHaveCountAsync(0);
    }

    /// <summary>A club may rank more than three games (My picks); Sheet view has three cells and never promises more.</summary>
    [Fact]
    public async Task On_a_night_that_ranks_five_games_a_4th_pick_can_be_chosen_in_a_cell()
    {
        await ClubAsync(new ClubSettingsChange(MaxRanks: 5));
        try
        {
            var night = await NightAsync(voting: true);
            var (person, _) = await NameAsync();
            await RegisterAsync(night.Id, person);
            var ids = night.Games.Select(g => g.Game).ToList();
            var cast = await UseAsync(sp => sp.GetRequiredService<IRankOfferedGames>().CastAsync(night.Id, person, [ids[0], ids[1], ids[2], ids[3], ids[4]], [], [], person, Channel.OpenLink, Ct));
            Assert.True(cast.IsSuccess, cast.Refusal?.Message);

            var page = await PageAsync(1280, 800, person);
            await page.GotoAsync(PathOf(night.Id) + "?view=whole-night");
            await SheetAsync(page);
            await Assertions.Expect(page.Locator(".sv-vote .sv-intro")).ToContainTextAsync("Pick your top 3 from");

            await page.Locator("[data-mine=true]").GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^1st Choice") }).ClickAsync();
            var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Your 1st choice" });
            await Assertions.Expect(dialog.GetByText("Your 4th")).ToHaveCountAsync(0);
            await Assertions.Expect(dialog.GetByRole(AriaRole.Button, new() { Name = "Your 2nd" })).ToBeDisabledAsync();
            await dialog.GetByRole(AriaRole.Button, new() { Name = $"Choose {night.Games[3].Name} as your 1st choice" }).ClickAsync();
            await Assertions.Expect(dialog.Locator(".np-game").First).ToContainTextAsync(night.Games[3].Name);
            await Assertions.Expect(dialog.Locator(".np-game").First.GetByRole(AriaRole.Button, new() { Name = "1st ✓" })).ToBeVisibleAsync();

            // It leaves the 4th place; every other pick stays in its own.
            var ballot = (await UseAsync(sp => sp.GetRequiredService<ISelectionQueries>().GetBallotAsync(night.Id, person, Ct)))!;
            Assert.Equal([ids[3], ids[1], ids[2], new GameId(Guid.Empty), ids[4]], ballot.Places!);
        }
        finally
        {
            await BackAsync();
        }
    }

    [Theory]
    [MemberData(nameof(Sizes))]
    public async Task Leaving_the_reserves_on_the_Night_page_is_asked_first_and_says_you_left_the_Reserves_List(int width, int height)
    {
        var night = await NightAsync(voting: true);
        var (person, _) = await NameAsync();
        await LimitAsync(night.Id, await ComingAsync(night.Id));
        await ReserveAsync(night.Id, person);
        var page = await PageAsync(width, height, person);
        await page.GotoAsync(PathOf(night.Id) + "?view=guided");
        await LiveAsync(page);

        // The same "Can't come?" sheet Sheet view opens: nothing goes until its button is pressed.
        var leave = page.Locator(".np-hero").GetByRole(AriaRole.Button, new() { Name = "Leave the Reserves List", Exact = true });
        await leave.ClickAsync();
        var sheet = page.GetByRole(AriaRole.Dialog, new() { Name = "Can't come?" });
        await Assertions.Expect(sheet).ToContainTextAsync($"You're 1st on the Reserves List for {(await UseAsync(sp => sp.GetRequiredService<IGameNightQueries>().GetAsync(night.Id, Ct)))!.Date:dddd d MMMM}.");
        await Assertions.Expect(sheet).ToContainTextAsync("You can join it again while the night is open.");
        await BoardShots.BesideAsync(page, "selection/modes/democracy/SheetView.dc.html", b => b.Locator(".gk-sheet:visible").Filter(new() { HasText = "on the Reserves List for" }).First, "NightPage-leave-reserves");
        await sheet.GetByRole(AriaRole.Button, new() { Name = "Close", Exact = true }).ClickAsync();
        await Assertions.Expect(page.Locator("[data-reserve]")).ToBeVisibleAsync();
        Assert.Contains(await UseAsync(sp => sp.GetRequiredService<IGameNightQueries>().GetWaitingListAsync(night.Id, Ct)), r => r.PersonId == person);

        await leave.ClickAsync();
        await sheet.GetByRole(AriaRole.Button, new() { Name = "Leave the Reserves List", Exact = true }).ClickAsync();

        await Assertions.Expect(sheet).ToHaveCountAsync(0);
        await Assertions.Expect(page.Locator(".sr-status").First).ToHaveTextAsync("You've left the Reserves List for this night.");
        await Assertions.Expect(page.Locator("[data-reserve]")).ToHaveCountAsync(0);
    }

    /// <summary>Someone already coming (or already waiting) who names themself through "+ Join the reserves" on another device is known from then on.</summary>
    [Theory]
    [InlineData("?view=guided", true)]
    [InlineData("?view=guided", false)]
    [InlineData("?view=whole-night", true)]
    [InlineData("?view=whole-night", false)]
    public async Task Naming_yourself_through_Join_the_reserves_when_you_already_have_your_place_remembers_you(string view, bool coming)
    {
        var night = await NightAsync(voting: true);
        var (person, name) = await NameAsync();
        if (coming)
        {
            await RegisterAsync(night.Id, person);
        }

        await LimitAsync(night.Id, await ComingAsync(night.Id));
        if (!coming)
        {
            await ReserveAsync(night.Id, person);
        }

        var page = await PageAsync(390, 844);
        await page.GotoAsync(PathOf(night.Id) + view);
        await LiveAsync(page);
        if (view.EndsWith("whole-night", StringComparison.Ordinal))
        {
            await SheetAsync(page);
        }

        await page.GetByRole(AriaRole.Button, new() { Name = "+ Join the reserves" }).ClickAsync();
        var join = page.GetByRole(AriaRole.Dialog, new() { Name = "Join name" });
        await JoinStep.PickAsync(join, name, name);

        async Task KnownAsync()
        {
            var mine = view.EndsWith("guided", StringComparison.Ordinal)
                ? page.Locator(coming ? ".np-hero .np-coming" : ".np-hero [data-reserve]")
                : page.Locator(coming ? "[data-mine=true]" : "[data-own-reserve=true]");
            await Assertions.Expect(mine).ToBeVisibleAsync();
            await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "+ Join the reserves" })).ToHaveCountAsync(0);
        }

        await Assertions.Expect(join).ToBeHiddenAsync();
        await KnownAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Alert)).ToHaveCountAsync(0);
        await page.ReloadAsync();
        await KnownAsync();
    }

    /// <summary>FR-008: the moment before a kept place is given to the reserve. The night is not full, so nobody is told it is; they can still join the reserves.</summary>
    [Theory]
    [InlineData("?view=guided")]
    [InlineData("?view=whole-night")]
    public async Task Host_games_never_says_the_night_is_full_when_places_are_kept_for_the_reserves(string view)
    {
        var night = await NightAsync(voting: false);
        var ((coming, _), (reserve, _), (asking, _)) = (await NameAsync(), await NameAsync(), await NameAsync());
        await RegisterAsync(night.Id, coming);
        await LimitAsync(night.Id, await ComingAsync(night.Id));
        await ReserveAsync(night.Id, reserve);

        var page = await PageAsync(1280, 800, asking);
        async Task SaysAsync(string text)
        {
            await page.GotoAsync(PathOf(night.Id) + view);
            await LiveAsync(page);
            if (view.EndsWith("whole-night", StringComparison.Ordinal))
            {
                await SheetAsync(page);
            }

            await page.GetByRole(AriaRole.Button, new() { Name = "Host games" }).ClickAsync();
            await Assertions.Expect(page.Locator("[data-no-place]")).ToHaveTextAsync(text);
        }

        await SaysAsync("This night is full. Join the reserves, and once you have a place you can offer a game.");
        await HostCallOpensAsync(night.Id, DateTimeOffset.UtcNow.AddDays(1));
        await UseAsync(async sp => (await sp.GetRequiredService<IRegister>().WithdrawAsync(night.Id, coming, night.Organiser, Channel.Proxy, Ct)).IsSuccess);
        await HostCallOpensAsync(night.Id, DateTimeOffset.UtcNow.AddMinutes(-1));
        await SaysAsync("Join the reserves and you get the next place that frees up.");
    }

    /// <summary>The Audit trail says in words who joined the Reserves List, left it or was taken off it, on a phone and a desktop.</summary>
    [Theory]
    [MemberData(nameof(Sizes))]
    public async Task The_Audit_trail_says_who_joined_and_who_was_taken_off_the_Reserves_List(int width, int height)
    {
        var night = await NightAsync(voting: true);
        var (person, name) = await NameAsync();
        await LimitAsync(night.Id, await ComingAsync(night.Id));
        await UseAsync(async sp => (await sp.GetRequiredService<IRegister>().WaitForPlaceAsync(night.Id, person, person, Channel.OpenLink, Ct)).IsSuccess);
        await UseAsync(async sp => (await sp.GetRequiredService<IRegister>().WithdrawAsync(night.Id, person, night.Organiser, Channel.SignedIn, Ct)).IsSuccess);
        for (var i = 0; i < 20 && await UseAsync(sp => sp.GetRequiredService<OutboxDispatcher>().DispatchPendingAsync(Ct)) > 0; i++)
        {
        }

        var page = await PageAsync(width, height);
        await page.GotoAsync(app.BaseUrl + "/organiser/audit");
        await page.GetByRole(AriaRole.Button, new() { Name = "Alex Organiser" }).ClickAsync();
        await LiveAsync(page);
        await page.GetByLabel("Search people and changes").FillAsync(name);
        var list = page.Locator(".au-list");
        await Assertions.Expect(list).ToContainTextAsync($"{name}: joined the Reserves List");
        await Assertions.Expect(list).ToContainTextAsync($"{name}: taken off the Reserves List by an organiser");
        await Assertions.Expect(list).Not.ToContainTextAsync("WaitingListChanged");
    }
}