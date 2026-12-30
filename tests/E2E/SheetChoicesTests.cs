using System.Text.RegularExpressions;
using GameKnights.GameNights.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.People.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.Selection.Data;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Data;
using GameKnights.SharedKernel.Events;
using GameKnights.Workers.Dispatch;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// Sheet view's choices (#113): each stays in the cell it was made in, as on the club's sheet. A 3rd choice alone is the
/// 3rd, clearing the 1st leaves the 2nd and 3rd where they are, and a game its host withdrew leaves its own cell empty. It
/// holds after a reload, on everyone else's Sheet view, and when "Also happy to play" is ticked.
/// </summary>
[Collection(OwnNightsAppCollection.Name)]
public class SheetChoicesTests(RunningApp app)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static int _nights;

    public static TheoryData<int, int> Sizes => new() { { 390, 844 }, { 1280, 800 } };

    private async Task<T> UseAsync<T>(Func<IServiceProvider, Task<T>> use)
    {
        using var scope = app.Services.CreateScope();
        return await use(scope.ServiceProvider);
    }

    private sealed record Night(GameNightId Id, PersonId Person, PersonId Organiser, IReadOnlyList<(string Name, Guid Offer)> Games);

    /// <summary>A night of its own with five games offered, voting open, and a new name-only member coming.</summary>
    private async Task<Night> NightAsync() => await UseAsync(async sp =>
    {
        var organisers = await sp.GetRequiredService<IMembershipQueries>().GetOrganisersAsync(Ct);
        var opened = await sp.GetRequiredService<IScheduleNights>().CreateOneOffAsync(
            new OneOffNightRequest(DateOnly.FromDateTime(DateTime.UtcNow).AddDays(210 + Interlocked.Increment(ref _nights)), new TimeOnly(19, 0), null, "Choices", null, null), organisers[0], Ct);
        Assert.True(opened.IsSuccess, opened.Refusal?.Message);
        var night = opened.Value!.Id;
        var selection = sp.GetRequiredService<ISelectionQueries>();
        for (var i = 0; i < 50 && (await selection.GetPhasesAsync(night, Ct)).Count == 0; i++)
        {
            await sp.GetRequiredService<OutboxDispatcher>().DispatchPendingAsync(Ct);
            await Task.Delay(100, Ct);
        }

        var library = await sp.GetRequiredService<GameKnights.Library.Contracts.IGameQueries>().GetManyAsync((await selection.GetOfferedGamesAsync(app.CurrentNight, Ct)).Select(o => o.GameId), Ct);
        var games = new List<(string, Guid)>();
        foreach (var (game, i) in library.Values.OrderBy(g => g.Name).Take(5).Select((g, i) => (g, i)))
        {
            var host = organisers[i / 3];
            var offered = await sp.GetRequiredService<INominate>().NominateForAsync(new NominateRequest(night, game.Id, false, null, null), host, organisers[0], Channel.SignedIn, Ct);
            Assert.True(offered.IsSuccess, offered.Refusal?.Message);
            games.Add((game.Name, offered.Value!.NominationId));
        }

        await sp.GetRequiredService<OutboxDispatcher>().DispatchPendingAsync(Ct);
        var voting = await sp.GetRequiredService<IControlPhases>().CloseAsync(night, "HostCall", organisers[0], Ct);
        Assert.True(voting.IsSuccess, voting.Refusal?.Message);
        var person = (await sp.GetRequiredService<IAddNameOnlyMember>().AddAsync("Cell" + Guid.NewGuid().ToString("N")[..6], null, Channel.OpenLink, Ct)).Value!.Id;
        Assert.True((await sp.GetRequiredService<IRegister>().RegisterAsync(night, person, organisers[0], Channel.Proxy, Ct)).IsSuccess);
        return new Night(night, person, organisers[0], games);
    });

    private async Task<IPage> OpenAsync(Night night, int width, int height, bool asThem)
    {
        var page = await (await app.Browser.NewContextAsync(new() { ViewportSize = new() { Width = width, Height = height }, IsMobile = width < 768, HasTouch = width < 768 })).NewPageAsync();
        if (asThem)
        {
            await page.GotoAsync($"{app.BaseUrl}/attend/remember?link={Uri.EscapeDataString(app.ClubLinkPath[3..])}&person={night.Person.Value}&returnUrl=%2F");
        }

        await page.GotoAsync($"{app.BaseUrl}{app.ClubLinkPath}/nights/{night.Id.Value}?view=whole-night");
        await Assertions.Expect(page.Locator("[data-sheet-live=true]")).ToBeAttachedAsync();
        return page;
    }

    private static async Task ReloadAsync(IPage page)
    {
        await page.ReloadAsync();
        await Assertions.Expect(page.Locator("[data-sheet-live=true]")).ToBeAttachedAsync();
    }

    private async Task<ILocator> CardAsync(IPage page, Night night)
    {
        var name = await UseAsync(async sp => (await sp.GetRequiredService<IPeopleQueries>().GetAsync(night.Person, Ct))!.DisplayName);
        return page.Locator("[data-card=participant]").Filter(new() { HasText = name });
    }

    /// <summary>The three Choice cells and "Also happy to play", as the card shows them.</summary>
    private async Task ShowsAsync(IPage page, Night night, params string[] cells)
    {
        var card = await CardAsync(page, night);
        for (var i = 0; i < 3; i++)
        {
            await Assertions.Expect(card.Locator(".sv-r").Nth(i + 1).Locator("span").Last).ToHaveTextAsync(cells[i]);
        }

        await Assertions.Expect(card.Locator(".sv-cm")).ToHaveTextAsync(cells[3]);
    }

    private static async Task ChooseAsync(IPage page, string slot, string game)
    {
        await page.Locator("[data-mine=true]").GetByRole(AriaRole.Button, new() { NameRegex = new Regex($"^{slot} Choice") }).ClickAsync();
        var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = $"Your {slot} choice" });
        await dialog.GetByRole(AriaRole.Button, new() { Name = $"Choose {game} as your {slot} choice" }).ClickAsync();
        await Assertions.Expect(dialog.GetByRole(AriaRole.Button, new() { Name = $"{slot} ✓" })).ToBeVisibleAsync();
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Close" }).ClickAsync();
    }

    private static async Task TickAsync(IPage page, string game)
    {
        await page.Locator("[data-mine=true]").GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Also happy to play") }).ClickAsync();
        var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Also happy to play" });
        await dialog.GetByRole(AriaRole.Button, new() { Name = $"OK: {game}" }).ClickAsync();
        await Assertions.Expect(dialog.Locator("[aria-pressed=true]").Filter(new() { HasText = "OK ✓" }).First).ToBeVisibleAsync();
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Close" }).ClickAsync();
    }

    private const string Empty = "Choose…";
    private const string NoneTicked = "Tap to tick other games you'd play…";

    /// <summary>
    /// Someone signed in who is not a club member and holds the club's link: signing up on Nights and on Sheet view, and
    /// choosing a game, say why not and what to do, and change nothing (#45).
    /// </summary>
    [Theory]
    [MemberData(nameof(Sizes))]
    public async Task Someone_signed_in_who_is_not_a_member_is_told_so_and_nothing_changes(int width, int height)
    {
        const string told = "You're signed in but not a club member yet. Sign out, open the club link an organiser shared, then press Sign in there to join.";
        var night = await NightAsync();
        await NightAsync(); // With one night open, Nights would go straight to it.
        var name = "Nomember" + Guid.NewGuid().ToString("N")[..6];
        var page = await (await app.Browser.NewContextAsync(new() { ViewportSize = new() { Width = width, Height = height }, IsMobile = width < 768, HasTouch = width < 768 })).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + "/dev/sign-in");
        await page.GetByLabel("Email").FillAsync(name + "@example.test");
        await page.GetByLabel("Name").FillAsync(name);
        await page.GetByRole(AriaRole.Button, new() { Name = "Sign in" }).ClickAsync();
        await page.WaitForURLAsync(app.BaseUrl + "/");
        var person = await UseAsync(async sp => (await sp.GetRequiredService<IPeopleQueries>().GetAccountsAsync(Ct)).Single(p => p.DisplayName == name).Id);
        Task<bool> ComingAsync() => UseAsync(async sp => (await sp.GetRequiredService<IGameNightQueries>().GetRegistrationsAsync(night.Id, Ct)).Any(r => r.PersonId == person));

        await page.GotoAsync(app.BaseUrl + app.ClubLinkPath);
        await Assertions.Expect(page.Locator(".sr-status[data-live=true]")).ToBeAttachedAsync();
        await page.Locator(".nl-cards li").Filter(new() { Has = page.Locator($"a[href*='{night.Id.Value}']") })
            .GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^I'm coming") }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Alert)).ToHaveTextAsync(told);
        Assert.False(await ComingAsync());

        await page.GotoAsync($"{app.BaseUrl}{app.ClubLinkPath}/nights/{night.Id.Value}?view=whole-night");
        await Assertions.Expect(page.Locator("[data-sheet-live=true]")).ToBeAttachedAsync();
        // A new account is asked once which of the club's names it is.
        await page.GetByRole(AriaRole.Button, new() { Name = "None of these, I'm new" }).ClickAsync();
        await Assertions.Expect(page.Locator("[data-test=claim-sheet]")).ToHaveCountAsync(0);
        await page.GetByRole(AriaRole.Button, new() { Name = "+ Attending this week" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Alert)).ToHaveTextAsync(told);
        Assert.False(await ComingAsync());

        // Signed up by an organiser, and still not a member: a choice is not saved.
        await UseAsync(async sp => (await sp.GetRequiredService<IRegister>().RegisterAsync(night.Id, person, night.Organiser, Channel.Proxy, Ct)).IsSuccess);
        await ReloadAsync(page);
        await page.Locator("[data-mine=true]").GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^1st Choice") }).ClickAsync();
        var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Your 1st choice" });
        await dialog.GetByRole(AriaRole.Button, new() { Name = $"Choose {night.Games[0].Name} as your 1st choice" }).ClickAsync();
        await Assertions.Expect(dialog.GetByRole(AriaRole.Alert)).ToHaveTextAsync(told);
        Assert.False(await UseAsync(async sp => (await sp.GetRequiredService<ISelectionQueries>().GetBallotsAsync(night.Id, Ct)).Any(b => b.PersonId == person)));
    }

    [Theory]
    [MemberData(nameof(Sizes))]
    public async Task Each_choice_stays_in_the_cell_it_was_made_in(int width, int height)
    {
        var night = await NightAsync();
        var (a, b, c, d) = (night.Games[0].Name, night.Games[1].Name, night.Games[2].Name, night.Games[3].Name);
        var page = await OpenAsync(night, width, height, asThem: true);
        var other = await OpenAsync(night, width, height, asThem: false);

        // Only a 3rd choice: it is the 3rd, with the 1st and 2nd empty.
        await ChooseAsync(page, "3rd", c);
        await ShowsAsync(page, night, Empty, Empty, c, NoneTicked);
        await ReloadAsync(page);
        await ShowsAsync(page, night, Empty, Empty, c, NoneTicked);
        await ReloadAsync(other);
        await ShowsAsync(other, night, "", "", c, "");

        // Ticking "Also happy to play" keeps the gaps.
        await TickAsync(page, d);
        await ReloadAsync(page);
        await ShowsAsync(page, night, Empty, Empty, c, d);

        // Clearing the 1st of three leaves the 2nd and 3rd where they are.
        await ChooseAsync(page, "1st", a);
        await ChooseAsync(page, "2nd", b);
        await ShowsAsync(page, night, a, b, c, d);
        await page.Locator("[data-mine=true]").GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^1st Choice") }).ClickAsync();
        var first = page.GetByRole(AriaRole.Dialog, new() { Name = "Your 1st choice" });
        await first.GetByRole(AriaRole.Button, new() { Name = "Clear" }).ClickAsync();
        await Assertions.Expect(first).ToContainTextAsync("Nothing chosen yet.");
        // The sheet greys the other choices by their own places.
        await Assertions.Expect(first.Locator(".np-game").Filter(new() { HasText = b })).ToContainTextAsync("Your 2nd");
        await Assertions.Expect(first.Locator(".np-game").Filter(new() { HasText = c })).ToContainTextAsync("Your 3rd");
        await first.GetByRole(AriaRole.Button, new() { Name = "Close" }).ClickAsync();
        await ReloadAsync(page);
        await ShowsAsync(page, night, Empty, b, c, d);
        await ReloadAsync(other);
        await ShowsAsync(other, night, "", b, c, d);
    }

    /// <summary>
    /// The person's picks as another tab saved them, with the event that would tell this page taken away: the page still shows
    /// what it showed, however quickly live updates come. Those on their way go first: a saved ballot's message gives it as it is
    /// when the message is sent, so one still to come would bring the other tab's change with it.
    /// </summary>
    private Task<bool> InAnotherTabAsync(Night night, IReadOnlyList<Guid> places, IReadOnlyList<Guid>? ok = null, bool? anyGame = null, PreferredComplexity? heavy = null) => UseAsync(async sp =>
    {
        await sp.GetRequiredService<OutboxDispatcher>().DispatchPendingAsync(Ct);
        var db = sp.GetRequiredService<SelectionDbContext>();
        return await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            await using var both = await db.Database.BeginTransactionAsync(Ct);
            var cast = await sp.GetRequiredService<IRankOfferedGames>().CastAsync(night.Id, night.Person, [.. places.Select(g => new GameId(g))],
                [.. (ok ?? []).Select(g => new GameId(g))], [], null, Channel.OpenLink, Ct, null, anyGame, heavy);
            Assert.True(cast.IsSuccess, cast.Refusal?.Message);
            db.RemoveRange(db.ChangeTracker.Entries<OutboxMessage>().Select(e => e.Entity).ToList());
            await db.SaveChangesAsync(Ct);
            await both.CommitAsync(Ct);
            return true;
        });
    });

    private Task<BallotDto> BallotAsync(Night night) => UseAsync(async sp => (await sp.GetRequiredService<ISelectionQueries>().GetBallotAsync(night.Id, night.Person, Ct))!);

    private Task<Dictionary<string, Guid>> IdsAsync(Night night) => UseAsync(async sp =>
    {
        var offered = (await sp.GetRequiredService<ISelectionQueries>().GetOfferedGamesAsync(night.Id, Ct)).Select(o => o.GameId);
        return (await sp.GetRequiredService<GameKnights.Library.Contracts.IGameQueries>().GetManyAsync(offered, Ct)).Values.ToDictionary(g => g.Name, g => g.Id.Value);
    });

    private static ILocator Saved(IPage page) => page.Locator("[data-mine=true] .sv-saved");

    /// <summary>On paper too: each pick keeps the number of its own place, with an empty one left out, and any game is said in words.</summary>
    [Fact]
    public async Task Print_the_night_numbers_each_pick_by_its_place_and_says_any_game()
    {
        var night = await NightAsync();
        var id = await IdsAsync(night);
        var (second, third) = (night.Games[1].Name, night.Games[2].Name);
        Assert.True(await InAnotherTabAsync(night, [Guid.Empty, id[second], id[third]]));

        var page = await (await app.Browser.NewContextAsync()).NewPageAsync();
        await page.GotoAsync($"{app.BaseUrl}/organiser/nights/{night.Id.Value}/print");
        await page.GetByRole(AriaRole.Button, new() { Name = "Alex Organiser" }).ClickAsync();
        var name = await UseAsync(async sp => (await sp.GetRequiredService<IPeopleQueries>().GetAsync(night.Person, Ct))!.DisplayName);
        var picks = page.GetByRole(AriaRole.Table, new() { Name = "Registrations and picks" }).GetByRole(AriaRole.Row).Filter(new() { HasText = name }).Locator("td").First;
        await Assertions.Expect(picks).ToHaveTextAsync($"2. {second}, 3. {third}");

        Assert.True(await InAnotherTabAsync(night, [], anyGame: true));
        await page.ReloadAsync();
        await Assertions.Expect(picks).ToHaveTextAsync("Any game");
        Assert.True(await InAnotherTabAsync(night, [], anyGame: true, heavy: PreferredComplexity.Light));
        await page.ReloadAsync();
        await Assertions.Expect(picks).ToHaveTextAsync("Any Game (Light)");

        // Only OK marks: they did vote, so the picks are empty and the OK column has the game.
        Assert.True(await InAnotherTabAsync(night, [], ok: [id[second]]));
        await page.ReloadAsync();
        await Assertions.Expect(picks).ToHaveTextAsync("");
        await Assertions.Expect(picks.Locator("xpath=following-sibling::td[1]")).ToHaveTextAsync(second);
    }

    /// <summary>A tap does what the person saw to the picks as they are now: a change made in another tab since is never undone by it.</summary>
    [Fact]
    public async Task A_tap_on_a_Sheet_view_behind_another_tab_changes_only_what_was_tapped()
    {
        var night = await NightAsync();
        var names = night.Games.Select(g => g.Name).ToList();
        var id = await IdsAsync(night);
        var (a, b, c, d) = (id[names[0]], id[names[1]], id[names[2]], id[names[3]]);
        await UseAsync(sp => sp.GetRequiredService<OutboxDispatcher>().DispatchPendingAsync(Ct));
        var page = await OpenAsync(night, 1280, 800, asThem: true);
        var mine = page.Locator("[data-mine=true]");
        // The live page has its night, so its own reading is counted already.
        await Assertions.Expect(mine).ToBeVisibleAsync();
        var asked = app.Answers.Asked($"/api/nights/{night.Id.Value}/democracy");

        // OK tapped for a game the other tab has just marked OK: it is OK, not taken off.
        await mine.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Also happy to play") }).ClickAsync();
        var happy = page.GetByRole(AriaRole.Dialog, new() { Name = "Also happy to play" });
        await InAnotherTabAsync(night, [a], ok: [d]);
        await happy.GetByRole(AriaRole.Button, new() { Name = $"OK: {names[3]}" }).ClickAsync();
        await Assertions.Expect(Saved(page)).ToBeAttachedAsync();
        await happy.GetByRole(AriaRole.Button, new() { Name = "Close" }).ClickAsync();
        await ShowsAsync(page, night, names[0], Empty, Empty, names[3]);

        // Clear tapped on the 1st the page shows, which the other tab has changed: that new 1st stays.
        await mine.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^1st Choice") }).ClickAsync();
        var first = page.GetByRole(AriaRole.Dialog, new() { Name = "Your 1st choice" });
        await InAnotherTabAsync(night, [b, a], ok: [d]);
        await first.GetByRole(AriaRole.Button, new() { Name = "Clear" }).ClickAsync();
        await ShowsAsync(page, night, names[1], names[0], Empty, names[3]);

        // The same game chosen for the same cell in both: it is there, not freed.
        await first.GetByRole(AriaRole.Button, new() { Name = "Close" }).ClickAsync();
        await mine.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^3rd Choice") }).ClickAsync();
        var third = page.GetByRole(AriaRole.Dialog, new() { Name = "Your 3rd choice" });
        await InAnotherTabAsync(night, [b, a, c], ok: [d]);
        await third.GetByRole(AriaRole.Button, new() { Name = $"Choose {names[2]} as your 3rd choice" }).ClickAsync();
        await ShowsAsync(page, night, names[1], names[0], names[2], names[3]);
        // Every tap shows from its own answer: the night was not read again for any of them.
        Assert.Equal(asked, app.Answers.Asked($"/api/nights/{night.Id.Value}/democracy"));

        // Any game cleared after the other tab has replaced it with picks: the picks stay.
        await third.GetByRole(AriaRole.Button, new() { Name = "Close" }).ClickAsync();
        await InAnotherTabAsync(night, [], anyGame: true);
        await ReloadAsync(page);
        await mine.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^1st Choice") }).ClickAsync();
        await InAnotherTabAsync(night, [c]);
        await first.GetByRole(AriaRole.Button, new() { Name = "Clear" }).ClickAsync();
        await ShowsAsync(page, night, names[2], Empty, Empty, NoneTicked);
    }

    /// <summary>My picks open in two tabs: each tap is added to the picks as they are now, and the page then shows them all.</summary>
    [Fact]
    public async Task A_tap_on_My_picks_behind_another_tab_changes_only_what_was_tapped()
    {
        var night = await NightAsync();
        var names = night.Games.Select(g => g.Name).ToList();
        var id = await IdsAsync(night);
        var (a, b, c, d) = (id[names[0]], id[names[1]], id[names[2]], id[names[3]]);
        var page = await OpenAsync(night, 1280, 800, asThem: true);
        await page.GotoAsync($"{app.BaseUrl}{app.ClubLinkPath}/nights/{night.Id.Value}/picks/{night.Person.Value}");
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        ILocator Button(string name) => page.GetByRole(AriaRole.Button, new() { Name = name, Exact = true });

        // The page shows nothing picked; the other tab has a 1st and an OK. A pick here is the next one.
        await InAnotherTabAsync(night, [a], ok: [d]);
        await Button($"Pick: {names[1]}").ClickAsync();
        await Assertions.Expect(Button($"Picked 2nd: {names[1]}")).ToBeVisibleAsync();
        await Assertions.Expect(Button($"Picked 1st: {names[0]}")).ToBeVisibleAsync();
        await Assertions.Expect(Button($"OK: {names[3]}")).ToHaveAttributeAsync("aria-pressed", "true");
        var ballot = await BallotAsync(night);
        Assert.Equal([a, b], ballot.Ranks.Select(g => g.Value));
        Assert.Equal([d], ballot.Ok.Select(g => g.Value));

        // Taking one out leaves what the other tab added.
        await InAnotherTabAsync(night, [a, b, c], ok: [d]);
        await Button($"Remove: {names[0]}").ClickAsync();
        await Assertions.Expect(Button($"Picked 2nd: {names[2]}")).ToBeVisibleAsync();
        Assert.Equal([b, c], (await BallotAsync(night)).Ranks.Select(g => g.Value));

        // "Any game" chosen elsewhere stays when a game is marked Not for me here, and a pick here replaces it.
        await InAnotherTabAsync(night, [], anyGame: true);
        await Button($"Not for me: {names[3]}").ClickAsync();
        await Assertions.Expect(page.Locator(".mp-ranks")).ToContainTextAsync("Any Game");
        ballot = await BallotAsync(night);
        Assert.True(ballot.AnyGame);
        Assert.Equal([d], ballot.No.Select(g => g.Value));
        await Button($"Pick: {names[1]}").ClickAsync();
        await Assertions.Expect(Button($"Picked 1st: {names[1]}")).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator(".sr-status")).ToHaveTextAsync("Saved");
        ballot = await BallotAsync(night);
        Assert.Equal((false, 1), (ballot.AnyGame, ballot.Ranks.Count));

        // An answer about a game, given elsewhere to nobody's loss: only the answer changes here.
        await InAnotherTabAsync(night, [b, a]);
        await page.GetByRole(AriaRole.Group, new() { Name = $"Do you know {names[1]}?" }).GetByRole(AriaRole.Button, new() { Name = "I know it" }).ClickAsync();
        await Assertions.Expect(Button($"Picked 2nd: {names[0]}")).ToBeVisibleAsync();
        ballot = await BallotAsync(night);
        Assert.Equal([b, a], ballot.Ranks.Select(g => g.Value));
        Assert.Equal([(b, TeachAnswer.KnowsGame)], ballot.Teach!.Select(t => (t.Key.Value, t.Value)));
    }

    /// <summary>A pick made elsewhere shows on the open page, and no game moves for it: a tap never lands on another game. They sort again when the search changes, or the page is opened again.</summary>
    [Theory]
    [InlineData("/picks/", 375, 812)]
    [InlineData("/picks/", 1280, 800)]
    [InlineData("?view=guided", 1280, 800)]
    public async Task The_games_keep_their_order_as_people_pick(string path, int width, int height)
    {
        var night = await NightAsync();
        var id = await IdsAsync(night);
        var last = night.Games.Select(g => g.Name).Last();
        var page = await OpenAsync(night, width, height, asThem: true);
        var address = $"{app.BaseUrl}{app.ClubLinkPath}/nights/{night.Id.Value}{path}{(path == "/picks/" ? night.Person.Value : "")}";
        await page.GotoAsync(address);
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        var cards = page.Locator("li[id^=game-]");
        var card = $"game-{id[last]:N}";
        await Assertions.Expect(cards.Last).ToHaveAttributeAsync("id", card);
        var before = await OrderAsync();
        Assert.Equal(night.Games.Count, before.Length);

        await UseAsync(async sp => (await sp.GetRequiredService<IRankOfferedGames>().CastAsync(night.Id, night.Person, [new GameId(id[last])], [], [], null, Channel.OpenLink, Ct)).IsSuccess);
        await UseAsync(sp => sp.GetRequiredService<OutboxDispatcher>().DispatchPendingAsync(Ct));
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = $"Who picked {last}", Exact = true })).ToHaveTextAsync("who (2)");
        Assert.Equal(before, await OrderAsync());

        // The search that finds them all still sorts them again.
        await page.Locator("#gn-search").FillAsync("organiser");
        await Assertions.Expect(cards.First).ToHaveAttributeAsync("id", card);
        await Assertions.Expect(cards).ToHaveCountAsync(before.Length);

        await page.GotoAsync(address);
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        await Assertions.Expect(cards.First).ToHaveAttributeAsync("id", card);

        Task<string[]> OrderAsync() => cards.EvaluateAllAsync<string[]>("cards => cards.map(c => c.id)");
    }

    [Theory]
    [MemberData(nameof(Sizes))]
    public async Task A_game_its_host_withdrew_leaves_its_own_cell_empty_and_the_other_cells_still_change(int width, int height)
    {
        var night = await NightAsync();
        var games = night.Games.Select(g => g.Name).ToList();
        var page = await OpenAsync(night, width, height, asThem: true);
        await ChooseAsync(page, "1st", games[0]);
        await ChooseAsync(page, "2nd", games[1]);
        await ChooseAsync(page, "3rd", games[2]);
        await TickAsync(page, games[3]);
        await ShowsAsync(page, night, games[0], games[1], games[2], games[3]);

        // The hosts of the 1st choice and of the ticked game take them back.
        await UseAsync(async sp =>
        {
            foreach (var gone in new[] { night.Games[0], night.Games[3] })
            {
                var withdrawn = await sp.GetRequiredService<INominate>().WithdrawAsync(night.Id, gone.Offer, night.Organiser, Channel.SignedIn, Ct);
                Assert.True(withdrawn.IsSuccess, withdrawn.Refusal?.Message);
            }

            return true;
        });
        await ReloadAsync(page);
        await ShowsAsync(page, night, Empty, games[1], games[2], NoneTicked);
        var other = await OpenAsync(night, width, height, asThem: false);
        await ShowsAsync(other, night, "", games[1], games[2], "");

        // Ticking another game still saves, and nothing moves.
        await TickAsync(page, games[4]);
        await ReloadAsync(page);
        await ShowsAsync(page, night, Empty, games[1], games[2], games[4]);

        // So does changing a cell.
        await ChooseAsync(page, "3rd", games[4]);
        await ReloadAsync(page);
        await ShowsAsync(page, night, Empty, games[1], games[4], NoneTicked);
        await ChooseAsync(page, "1st", games[2]);
        await ReloadAsync(page);
        await ShowsAsync(page, night, games[2], games[1], games[4], NoneTicked);

        // The host of the 2nd choice takes it back: only the 2nd is empty, on this Sheet view and on everyone else's.
        Assert.True((await UseAsync(sp => sp.GetRequiredService<INominate>().WithdrawAsync(night.Id, night.Games[1].Offer, night.Organiser, Channel.SignedIn, Ct))).IsSuccess);
        await ReloadAsync(page);
        await ShowsAsync(page, night, games[2], Empty, games[4], NoneTicked);
        await ReloadAsync(other);
        await ShowsAsync(other, night, games[2], "", games[4], "");
    }

    /// <summary>Two taps before the first is saved, as on a slow connection: both are kept.</summary>
    [Fact]
    public async Task Two_quick_ticks_are_both_saved()
    {
        var night = await NightAsync();
        var (a, b) = (night.Games[0].Name, night.Games[1].Name);
        var page = await OpenAsync(night, 390, 844, asThem: true);
        await page.Locator("[data-mine=true]").GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Also happy to play") }).ClickAsync();
        var happy = page.GetByRole(AriaRole.Dialog, new() { Name = "Also happy to play" });
        await Assertions.Expect(happy.GetByRole(AriaRole.Button, new() { Name = $"OK: {b}" })).ToBeEnabledAsync();

        await happy.EvaluateAsync("(d, names) => names.map(n => [...d.querySelectorAll('button')].find(x => x.getAttribute('aria-label') === n)).forEach(x => x.click())", new[] { $"OK: {a}", $"OK: {b}" });

        await Assertions.Expect(happy.Locator("[aria-pressed=true]")).ToHaveCountAsync(2);
        await ReloadAsync(page);
        await page.Locator("[data-mine=true]").GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Also happy to play") }).ClickAsync();
        await Assertions.Expect(happy.Locator("[aria-pressed=true]")).ToHaveCountAsync(2);
    }
}
