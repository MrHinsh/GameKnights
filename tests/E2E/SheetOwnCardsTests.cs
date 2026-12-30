using System.Text.RegularExpressions;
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
/// Your own cards on Sheet view (#113; SheetView.dc.html, Phones 5 to 11), on a phone (375x812) and a desktop: each of
/// Game 1 to 3 is its own cell, "Any Game (No Preference)" in place of picks, withdrawing from your own name, the hosts'
/// tutorials on the game cards, and a host's own games standing in as their choices. The Night page and Home never say
/// something false about any of it.
/// </summary>
[Collection(OwnNightsAppCollection.Name)]
public class SheetOwnCardsTests(RunningApp app)
{
    private const string AnyGame = "Any Game (No Preference)";
    private const string FindAGame = "Find a game…";
    private const string Choose = "Choose…";
    private const string NoneTicked = "Tap to tick other games you'd play…";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static int _nights;

    public static TheoryData<int, int> Sizes => new() { { 375, 812 }, { 1280, 800 } };

    private sealed record Night(GameNightId Id, PersonId Organiser, DateOnly Date, IReadOnlyList<GameDto> Games);

    private async Task<T> UseAsync<T>(Func<IServiceProvider, Task<T>> use)
    {
        using var scope = app.Services.CreateScope();
        return await use(scope.ServiceProvider);
    }

    private Task<bool> DispatchAsync() => UseAsync(async sp =>
    {
        await sp.GetRequiredService<OutboxDispatcher>().DispatchPendingAsync(Ct);
        return true;
    });

    /// <summary>A Democracy night of its own with its Host call open and nothing offered, and games to offer on it.</summary>
    private Task<Night> NightAsync() => UseAsync(async sp =>
    {
        var organiser = (await sp.GetRequiredService<IMembershipQueries>().GetOrganisersAsync(Ct))[0];
        var date = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(330 + Interlocked.Increment(ref _nights));
        var opened = await sp.GetRequiredService<IScheduleNights>().CreateOneOffAsync(
            new OneOffNightRequest(date, new TimeOnly(19, 0), null, "Own cards", null, null), organiser, Ct);
        Assert.True(opened.IsSuccess, opened.Refusal?.Message);
        var night = opened.Value!.Id;
        var selection = sp.GetRequiredService<ISelectionQueries>();
        for (var i = 0; i < 50 && (await selection.GetPhasesAsync(night, Ct)).Count == 0; i++)
        {
            await sp.GetRequiredService<OutboxDispatcher>().DispatchPendingAsync(Ct);
            await Task.Delay(100, Ct);
        }

        var library = await sp.GetRequiredService<IGameQueries>().GetManyAsync((await selection.GetOfferedGamesAsync(app.CurrentNight, Ct)).Select(o => o.GameId), Ct);
        return new Night(night, organiser, date, library.Values.Where(g => g.Name != "Carcassonne").OrderBy(g => g.Name).Take(5).ToList());
    });

    private Task<(PersonId Id, string Name)> NameAsync() => UseAsync(async sp =>
    {
        var name = "Own" + Guid.NewGuid().ToString("N")[..7];
        return ((await sp.GetRequiredService<IAddNameOnlyMember>().AddAsync(name, null, Channel.OpenLink, Ct)).Value!.Id, name);
    });

    private Task<OfferedHostDto> OfferAsync(Night night, PersonId host, GameId game, int? number = null, bool preferred = false) => UseAsync(async sp =>
    {
        var offered = await sp.GetRequiredService<INominate>().NominateForAsync(new NominateRequest(night.Id, game, preferred, null, null, number), host, night.Organiser, Channel.SignedIn, Ct);
        Assert.True(offered.IsSuccess, offered.Refusal?.Message);
        await sp.GetRequiredService<OutboxDispatcher>().DispatchPendingAsync(Ct);
        return offered.Value!;
    });

    private Task<bool> VotingAsync(Night night) => UseAsync(async sp =>
    {
        var closed = await sp.GetRequiredService<IControlPhases>().CloseAsync(night.Id, "HostCall", night.Organiser, Ct);
        Assert.True(closed.IsSuccess, closed.Refusal?.Message);
        return true;
    });

    private Task<bool> RegisterAsync(Night night, PersonId person) => UseAsync(async sp =>
    {
        var r = await sp.GetRequiredService<IRegister>().RegisterAsync(night.Id, person, night.Organiser, Channel.Proxy, Ct);
        Assert.True(r.IsSuccess, r.Refusal?.Message);
        return true;
    });

    /// <summary>The night is full, with one name waiting.</summary>
    private Task<bool> FullAsync(Night night, PersonId waiting) => UseAsync(async sp =>
    {
        var limit = (await sp.GetRequiredService<IGameNightQueries>().GetRegistrationsAsync(night.Id, Ct)).Count;
        Assert.True((await sp.GetRequiredService<IScheduleNights>().ChangeAsync(night.Id, new NightChange(Capacity: limit), night.Organiser, Ct)).IsSuccess);
        var wait = await sp.GetRequiredService<IRegister>().WaitForPlaceAsync(night.Id, waiting, night.Organiser, Channel.Proxy, Ct);
        Assert.True(wait.IsSuccess, wait.Refusal?.Message);
        return true;
    });

    /// <summary>
    /// Moves when a night's host call opens, saying nothing: in the future it waits for its time; in the past it is open and no
    /// free place has been given yet (the moment before the event is handled).
    /// </summary>
    private Task<int> HostCallOpensAsync(GameNightId night, DateTimeOffset at) => PhaseOpensAsync(night, "HostCall", at);

    private Task<int> PhaseOpensAsync(GameNightId night, string kind, DateTimeOffset at) => UseAsync(async sp =>
    {
        // What the night has already said is delivered first, so nothing of it gives a place later.
        await sp.GetRequiredService<IAdvanceDuePhases>().AdvanceAsync(Ct);
        await sp.GetRequiredService<OutboxDispatcher>().DispatchPendingAsync(Ct);
        var db = sp.GetRequiredService<GameKnights.Selection.Data.SelectionDbContext>();
        var phase = await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.SingleAsync(db.Set<GameKnights.Selection.Domain.Phases.Phase>(), p => p.GameNightId == night && p.Kind == kind, Ct);
        db.Entry(phase).Property(p => p.OpensAt).CurrentValue = at;
        // Announced already, so the minute worker says nothing about it either.
        db.Entry(phase).Property(p => p.Announced).CurrentValue = GameKnights.Selection.Domain.Phases.PhaseState.Open;
        return await db.SaveChangesAsync(Ct);
    });

    private Task<int> PhaseClosesAsync(GameNightId night, string kind, DateTimeOffset at) => UseAsync(async sp =>
    {
        var db = sp.GetRequiredService<GameKnights.Selection.Data.SelectionDbContext>();
        var phase = await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.SingleAsync(db.Set<GameKnights.Selection.Domain.Phases.Phase>(), p => p.GameNightId == night && p.Kind == kind, Ct);
        db.Entry(phase).Property(p => p.ClosesAt).CurrentValue = at;
        return await db.SaveChangesAsync(Ct);
    });

    private Task<BallotDto?> BallotAsync(Night night, PersonId person) => UseAsync(sp => sp.GetRequiredService<ISelectionQueries>().GetBallotAsync(night.Id, person, Ct));

    private async Task<IPage> OpenAsync(Night night, int width, int height, PersonId? remembered, string view = "whole-night")
    {
        var page = await (await app.Browser.NewContextAsync(new() { ViewportSize = new() { Width = width, Height = height }, IsMobile = width < 768, HasTouch = width < 768 })).NewPageAsync();
        if (remembered is { } person)
        {
            await page.GotoAsync($"{app.BaseUrl}/attend/remember?link={Uri.EscapeDataString(app.ClubLinkPath[3..])}&person={person.Value}&returnUrl=%2F");
        }

        await GoAsync(page, night, view);
        return page;
    }

    private async Task GoAsync(IPage page, Night night, string view = "whole-night")
    {
        await page.GotoAsync($"{app.BaseUrl}{app.ClubLinkPath}/nights/{night.Id.Value}?view={view}");
        await Assertions.Expect(page.Locator(view == "whole-night" ? "[data-sheet-live=true]" : "[data-live=true]").First).ToBeAttachedAsync();
    }

    private static ILocator Dialog(IPage page, string name) => page.GetByRole(AriaRole.Dialog, new() { Name = name, Exact = true });

    private static ILocator Cell(ILocator card, string label) => card.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^" + Regex.Escape(label)) });

    private static ILocator HostCard(IPage page, string name) => page.Locator("[data-card=host]").Filter(new() { HasText = name });

    private static ILocator ParticipantCard(IPage page, string name) => page.Locator("[data-card=participant]").Filter(new() { HasText = name });

    /// <summary>The cells under a card's name, as it shows them.</summary>
    private static async Task ShowsAsync(ILocator card, params string[] cells)
    {
        for (var i = 0; i < cells.Length; i++)
        {
            await Assertions.Expect(card.Locator(".sv-r").Nth(i + 1).Locator("span").Last).ToHaveTextAsync(cells[i]);
        }
    }

    private static async Task CloseAsync(ILocator dialog)
    {
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Close", Exact = true }).ClickAsync();
        await Assertions.Expect(dialog).ToHaveCountAsync(0);
    }

    private static async Task SearchAsync(ILocator dialog, string game)
    {
        await dialog.GetByLabel("Game name or BoardGameGeek link").FillAsync(game);
        await dialog.GetByLabel("Game name or BoardGameGeek link").PressAsync("Enter");
    }

    /// <summary>#113: before picking has ever opened, your sheets say so, hosts still offering or not; never that it is closed. A host whose games are the only ones is told there are no others.</summary>
    [Theory]
    [MemberData(nameof(Sizes))]
    public async Task Before_picking_opens_your_sheets_say_it_is_not_open_yet(int width, int height)
    {
        var night = await NightAsync();
        var (me, name) = await NameAsync();
        await RegisterAsync(night, me);
        await OfferAsync(night, me, night.Games[0].Id);
        var opens = DateTimeOffset.UtcNow.AddDays(20);
        await PhaseOpensAsync(night.Id, "Voting", opens);

        for (var offering = 0; offering < 2; offering++)
        {
            var page = await OpenAsync(night, width, height, me);
            var card = ParticipantCard(page, name);
            foreach (var (cell, title) in new[] { ("2nd Choice", "Your 2nd choice"), ("Also happy to play", "Also happy to play") })
            {
                await Cell(card, cell).ClickAsync();
                await Assertions.Expect(Dialog(page, title).Locator("[data-read-only]")).ToHaveTextAsync($"Picking isn't open yet. It opens {opens.ToLocalTime():dddd d MMMM} at {opens.ToLocalTime():HH:mm}.");
                await Assertions.Expect(Dialog(page, title).Locator("[data-no-others]")).ToHaveCountAsync(cell == "2nd Choice" ? 0 : 1);
                await CloseAsync(Dialog(page, title));
            }

            // Then hosts stop offering a while before picking opens.
            await PhaseClosesAsync(night.Id, "HostCall", DateTimeOffset.UtcNow.AddMinutes(-1));
        }
    }

    /// <summary>#113: with nobody's BGG list read yet, Useful links says so in place of the games (Phone 17).</summary>
    [Theory]
    [MemberData(nameof(Sizes))]
    public async Task Useful_links_says_when_nobody_has_a_want_to_play_list(int width, int height)
    {
        var page = await OpenAsync(await NightAsync(), width, height, null);
        await Assertions.Expect(page.Locator("[data-want-to-play]")).ToContainTextAsync("Nobody has a want-to-play list yet.");
        await Assertions.Expect(page.Locator("[data-want-to-play] .sv-w")).ToHaveCountAsync(0);
    }

    [Theory]
    [MemberData(nameof(Sizes))]
    public async Task Each_of_a_hosts_games_is_its_own_cell_and_changing_one_moves_no_other(int width, int height)
    {
        var night = await NightAsync();
        var (me, name) = await NameAsync();
        var (a, b, c) = (night.Games[0], night.Games[1], night.Games[2]);
        await OfferAsync(night, me, a.Id);
        var second = await OfferAsync(night, me, b.Id);
        await OfferAsync(night, me, c.Id);
        // Marking Game 2 preferred moves nothing.
        await UseAsync(async sp => (await sp.GetRequiredService<INominate>().MarkPreferredAsync(night.Id, second.NominationId, me, night.Organiser, Channel.SignedIn, Ct)).IsSuccess);

        var page = await OpenAsync(night, width, height, me);
        var card = HostCard(page, name);
        await ShowsAsync(card, a.Name, b.Name, c.Name);
        // Your own Host card is outlined in blue, the Voting column's colour.
        Assert.True(await card.EvaluateAsync<bool>("""
            e => { const i = document.createElement('i'); i.style.color = 'var(--accent-2)'; document.body.append(i); const c = getComputedStyle(i).color; i.remove(); return getComputedStyle(e).boxShadow.startsWith(c); }
            """), "Your Host card is not outlined in blue.");

        // Tapping Game 2 opens that one only: its game with Clear, then the finder, which does not refuse a full host here.
        await Cell(card, "Game 2").ClickAsync();
        var dialog = Dialog(page, "Game 2");
        await Assertions.Expect(dialog.GetByRole(AriaRole.Heading, new() { Level = 3 })).ToHaveTextAsync(["Chosen", "Choose another", "Find a game"]);
        await Assertions.Expect(dialog.Locator(".np-game")).ToHaveCountAsync(1);
        await Assertions.Expect(dialog.Locator(".np-game")).ToContainTextAsync(b.Name);
        await Assertions.Expect(dialog.Locator(".np-game")).ToContainTextAsync("Host " + name);
        await Assertions.Expect(dialog.GetByText("You host 3 of 3")).ToHaveCountAsync(0);

        // A game already offered is refused, and Game 2 stays as it was.
        await SearchAsync(dialog, a.Name);
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Nominate " + a.Name, Exact = true }).ClickAsync();
        await Assertions.Expect(dialog.GetByRole(AriaRole.Alert)).ToBeVisibleAsync();
        await ShowsAsync(card, a.Name, b.Name, c.Name);
        await GoAsync(page, night);
        await ShowsAsync(card, a.Name, b.Name, c.Name);
        var other = await OpenAsync(night, width, height, null);
        await ShowsAsync(HostCard(other, name), a.Name, b.Name, c.Name);
        await Cell(card, "Game 2").ClickAsync();

        // Another game replaces it, there.
        await SearchAsync(dialog, "Carcassonne");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Nominate Carcassonne", Exact = true }).ClickAsync();
        await Assertions.Expect(dialog.Locator(".np-game")).ToContainTextAsync("Carcassonne");
        await CloseAsync(dialog);
        await ShowsAsync(card, a.Name, "Carcassonne", c.Name);
        await Assertions.Expect(card.GetByText("Saved", new() { Exact = true })).ToBeVisibleAsync();

        // Clearing Game 1 withdraws it and leaves Games 2 and 3 where they are, for everyone, after a reload.
        await Cell(card, "Game 1").ClickAsync();
        dialog = Dialog(page, "Game 1");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Clear", Exact = true }).ClickAsync();
        await Assertions.Expect(dialog).ToContainTextAsync("Nothing chosen yet.");
        await CloseAsync(dialog);
        await GoAsync(page, night);
        await ShowsAsync(card, FindAGame, "Carcassonne", c.Name);
        await GoAsync(other, night);
        await ShowsAsync(HostCard(other, name), "", "Carcassonne", c.Name);
        await MyPagesTests.NoSideScrollAsync(page);
    }

    /// <summary>"Host games" opens the finder alone; the game goes into Game 1, and its own cell opens from then on.</summary>
    [Theory]
    [MemberData(nameof(Sizes))]
    public async Task Host_games_opens_the_finder_and_the_game_goes_into_Game_1(int width, int height)
    {
        var night = await NightAsync();
        var (me, name) = await NameAsync();
        await RegisterAsync(night, me);
        var page = await OpenAsync(night, width, height, me);
        await page.GetByRole(AriaRole.Button, new() { Name = "Host games" }).ClickAsync();
        var dialog = Dialog(page, "Host games");
        await Assertions.Expect(dialog.GetByRole(AriaRole.Heading, new() { Level = 3 })).ToHaveTextAsync(["Find a game"]);
        await Assertions.Expect(dialog.GetByText("You haven't nominated anything yet.")).ToHaveCountAsync(0);
        await SearchAsync(dialog, "Carcassonne");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Nominate Carcassonne", Exact = true }).ClickAsync();
        await Assertions.Expect(Dialog(page, "Game 1").Locator(".np-game")).ToContainTextAsync("Carcassonne");
        await CloseAsync(Dialog(page, "Game 1"));
        await ShowsAsync(HostCard(page, name), "Carcassonne", FindAGame, FindAGame);
    }

    /// <summary>
    /// The sheet shows what was just chosen (its title and "Chosen" are at its top), so a second tap never swaps the game unseen;
    /// after each choice Escape still closes it, and focus goes back to the cell it was opened from.
    /// </summary>
    [Theory]
    [MemberData(nameof(Sizes))]
    public async Task A_choice_shows_at_the_sheets_top_and_Escape_gives_focus_back_to_the_cell(int width, int height)
    {
        static Task FocusedAsync(ILocator cell) => Assertions.Expect(cell).ToBeFocusedAsync();
        static Task TopAsync(ILocator dialog) => Assertions.Expect(dialog.GetByRole(AriaRole.Heading, new() { Level = 2 })).ToBeInViewportAsync(new() { Ratio = 1 });
        var night = await NightAsync();
        foreach (var g in night.Games.Take(4))
        {
            await OfferAsync(night, g == night.Games[3] ? (await NameAsync()).Id : night.Organiser, g.Id);
        }

        var (me, name) = await NameAsync();
        await RegisterAsync(night, me);
        var page = await OpenAsync(night, width, height, me);
        await page.GetByRole(AriaRole.Button, new() { Name = "Host games" }).ClickAsync();
        var finder = Dialog(page, "Host games");
        await SearchAsync(finder, "Carcassonne");
        await finder.GetByRole(AriaRole.Button, new() { Name = "Nominate Carcassonne", Exact = true }).ClickAsync();
        var game1 = Dialog(page, "Game 1");
        await Assertions.Expect(game1.Locator(".np-game")).ToContainTextAsync("Carcassonne");
        await TopAsync(game1);
        await Assertions.Expect(game1.Locator(".np-game")).ToBeInViewportAsync(new() { Ratio = 1 });
        await page.Keyboard.PressAsync("Escape");
        await Assertions.Expect(game1).ToHaveCountAsync(0);
        await FocusedAsync(Cell(HostCard(page, name), "Game 1"));

        await VotingAsync(night);
        await Assertions.Expect(HostCard(page, name).Locator(".sv-ed")).ToHaveCountAsync(0);
        var card = page.Locator("[data-mine=true]");
        await Cell(card, "2nd Choice").ClickAsync();
        var second = Dialog(page, "Your 2nd choice");
        await second.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Choose .* as your 2nd choice") }).Last.ClickAsync();
        await Assertions.Expect(second.GetByRole(AriaRole.Button, new() { Name = "2nd ✓" })).ToBeInViewportAsync(new() { Ratio = 1 });
        await TopAsync(second);
        await page.Keyboard.PressAsync("Escape");
        await Assertions.Expect(second).ToHaveCountAsync(0);
        await FocusedAsync(Cell(card, "2nd Choice"));

        // The tick keeps the focus it had, so the next key goes on from there.
        await Cell(card, "Also happy to play").ClickAsync();
        var happy = Dialog(page, "Also happy to play");
        var ok = happy.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^OK: ") }).Last;
        await ok.ClickAsync();
        await Assertions.Expect(ok).ToHaveAttributeAsync("aria-pressed", "true");
        await FocusedAsync(ok);
        await page.Keyboard.PressAsync("Escape");
        await Assertions.Expect(happy).ToHaveCountAsync(0);
        await FocusedAsync(Cell(card, "Also happy to play"));
    }

    /// <summary>"Once named, the sheet scrolls to your own cards" (SheetView.dc.html): opened again by someone it knows, too.</summary>
    [Theory]
    [MemberData(nameof(Sizes))]
    public async Task Sheet_view_opened_again_scrolls_to_your_own_card(int width, int height)
    {
        var night = await NightAsync();
        for (var i = 0; i < 5; i++)
        {
            await RegisterAsync(night, (await NameAsync()).Id);
        }

        var (me, _) = await NameAsync();
        await RegisterAsync(night, me);
        var page = await OpenAsync(night, width, height, me);
        await Assertions.Expect(page.Locator("[data-mine=true]")).ToBeInViewportAsync(new() { Ratio = 0.9f });

        // Only on opening: an update leaves Sheet view where the person has scrolled it.
        await page.Locator("[data-sheet]").EvaluateAsync("e => { e.scrollLeft = 0; scrollTo(0, 0); }");
        var (other, theirs) = await NameAsync();
        await RegisterAsync(night, other);
        await DispatchAsync();
        await Assertions.Expect(ParticipantCard(page, theirs)).ToHaveCountAsync(0);
        await Assertions.Expect(page.GetByText("Showing 6 of 7")).ToBeAttachedAsync();
        Assert.Equal(0, await page.EvaluateAsync<double>("() => scrollY + document.querySelector('[data-sheet]').scrollLeft"));
    }

    [Theory]
    [MemberData(nameof(Sizes))]
    public async Task Any_game_replaces_every_pick_and_a_game_chosen_later_replaces_it(int width, int height)
    {
        var night = await NightAsync();
        foreach (var g in night.Games.Take(3))
        {
            await OfferAsync(night, night.Organiser, g.Id);
        }

        await VotingAsync(night);
        var (me, name) = await NameAsync();
        await RegisterAsync(night, me);
        var ids = night.Games.Select(g => g.Id).ToList();
        await UseAsync(async sp => (await sp.GetRequiredService<IRankOfferedGames>().CastAsync(night.Id, me, [ids[0]], [ids[1]], [ids[2]], me, Channel.OpenLink, Ct)).IsSuccess);

        var page = await OpenAsync(night, width, height, me);
        var card = page.Locator("[data-mine=true]");
        await Cell(card, "2nd Choice").ClickAsync();
        var dialog = Dialog(page, "Your 2nd choice");
        // First in the list, in every Choice cell, with the words the board gives it.
        var first = dialog.Locator(".np-cols .np-game").First;
        await Assertions.Expect(first.Locator("strong")).ToHaveTextAsync(AnyGame);
        await Assertions.Expect(first).ToContainTextAsync("Seat me at any game. You can then say light, medium or heavy. This replaces all your picks and ticks.");
        await first.GetByRole(AriaRole.Button, new() { Name = "Choose " + AnyGame }).ClickAsync();
        // It is the 1st Choice from whichever cell it was chosen, and the sheet says so; no longer in the list to choose.
        await Assertions.Expect(dialog).ToHaveCountAsync(0);
        dialog = Dialog(page, "Your 1st choice");
        await Assertions.Expect(dialog.GetByRole(AriaRole.Button, new() { Name = "1st ✓" })).ToBeVisibleAsync();
        await Assertions.Expect(dialog.GetByRole(AriaRole.Button, new() { Name = "Choose " + AnyGame })).ToHaveCountAsync(0);
        await CloseAsync(dialog);

        // It shows as the 1st Choice, with every other cell empty, on everyone's Sheet view.
        await GoAsync(page, night);
        await ShowsAsync(card, AnyGame, Choose, Choose);
        await Assertions.Expect(card.Locator(".sv-cm")).ToHaveTextAsync(NoneTicked);
        var ballot = (await BallotAsync(night, me))!;
        Assert.True(ballot.AnyGame);
        Assert.Empty(ballot.Ranks);
        Assert.Equal([ids[2]], ballot.No);
        var other = await OpenAsync(night, width, height, null);
        await ShowsAsync(ParticipantCard(other, name), AnyGame, "", "");

        // The Night page shows it in place of picks, never "No picks yet".
        await GoAsync(other, night, "guided");
        var row = width < 768 ? other.Locator(".np-person").Filter(new() { HasText = name }) : other.Locator(".np-table tr").Filter(new() { HasText = name });
        await Assertions.Expect(row).ToContainTextAsync(AnyGame);
        await Assertions.Expect(row).Not.ToContainTextAsync("No picks yet");

        // A game chosen later replaces it, in the cell it was chosen in.
        await Cell(card, "3rd Choice").ClickAsync();
        dialog = Dialog(page, "Your 3rd choice");
        await dialog.GetByRole(AriaRole.Button, new() { Name = $"Choose {night.Games[1].Name} as your 3rd choice" }).ClickAsync();
        await Assertions.Expect(dialog.GetByRole(AriaRole.Button, new() { Name = "3rd ✓" })).ToBeVisibleAsync();
        await CloseAsync(dialog);
        await GoAsync(page, night);
        await ShowsAsync(card, Choose, Choose, night.Games[1].Name);
        await GoAsync(other, night);
        await ShowsAsync(ParticipantCard(other, name), "", "", night.Games[1].Name);

        // Chosen again, Clear in the 1st takes it back.
        await Cell(card, "1st Choice").ClickAsync();
        dialog = Dialog(page, "Your 1st choice");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Choose " + AnyGame }).ClickAsync();
        await Assertions.Expect(dialog.GetByRole(AriaRole.Button, new() { Name = "1st ✓" })).ToBeVisibleAsync();
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Clear", Exact = true }).ClickAsync();
        await Assertions.Expect(dialog).ToContainTextAsync("Nothing chosen yet.");
        Assert.False((await BallotAsync(night, me))!.AnyGame);
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Choose " + AnyGame }).ClickAsync();
        await Assertions.Expect(dialog.GetByRole(AriaRole.Button, new() { Name = "1st ✓" })).ToBeVisibleAsync();
        await CloseAsync(dialog);

        // Withdrawing from the night clears it: coming back starts with nothing chosen.
        await Cell(card, "Participant").ClickAsync();
        await Dialog(page, "Can't come?").GetByRole(AriaRole.Button, new() { Name = "Withdraw from this night" }).ClickAsync();
        await Assertions.Expect(card).ToHaveCountAsync(0);
        await DispatchAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "+ Attending this week" }).ClickAsync();
        await ShowsAsync(card, Choose, Choose, Choose);
    }

    /// <summary>
    /// FR-027 (SheetView.dc.html, Phone 11): once any game is chosen the sheet asks how heavy, with focus there; each answer saves
    /// at once, shows in the cell on every Sheet view, the Night page and My picks, and goes when any game is taken back.
    /// </summary>
    [Theory]
    [MemberData(nameof(Sizes))]
    public async Task Any_game_asks_how_heavy_and_shows_the_answer_everywhere(int width, int height)
    {
        var night = await NightAsync();
        foreach (var g in night.Games.Take(3))
        {
            await OfferAsync(night, night.Organiser, g.Id);
        }

        await VotingAsync(night);
        var (me, name) = await NameAsync();
        await RegisterAsync(night, me);
        var page = await OpenAsync(night, width, height, me);
        var card = page.Locator("[data-mine=true]");
        await Cell(card, "3rd Choice").ClickAsync();
        await Assertions.Expect(page.GetByText("How heavy?")).ToHaveCountAsync(0);
        await Dialog(page, "Your 3rd choice").GetByRole(AriaRole.Button, new() { Name = "Choose " + AnyGame }).ClickAsync();

        var dialog = Dialog(page, "Your 1st choice");
        var how = dialog.GetByRole(AriaRole.Group, new() { Name = "How heavy?" });
        ILocator Answer(string words) => how.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^" + words) });
        await Assertions.Expect(dialog).ToContainTextAsync("You are seated after the people with picks.");
        await Assertions.Expect(how.GetByRole(AriaRole.Button)).ToHaveTextAsync(["No preference ✓", "Light or closest", "Medium or closest", "Heavy or closest"]);
        await Assertions.Expect(Answer("No preference")).ToBeFocusedAsync();

        // By keyboard, then by tap; each is saved with the sheet still open.
        await page.Keyboard.PressAsync("Tab");
        await page.Keyboard.PressAsync("Enter");
        await Assertions.Expect(how.Locator("[aria-pressed=true]")).ToHaveTextAsync(["Light or closest ✓"]);
        await Assertions.Expect(card.Locator(".sv-r").Nth(1).Locator("span").Last).ToHaveTextAsync("Any Game (Light)");
        await BoardShots.BesideAsync(page, "selection/modes/democracy/SheetView.dc.html", b => b.Locator(".gk-frame").Filter(new() { HasText = "How heavy?" }).First, "SheetView-how-heavy");
        foreach (var heavy in new[] { PreferredComplexity.Medium, PreferredComplexity.Heavy })
        {
            await Answer($"{heavy} or closest").ClickAsync();
            await Assertions.Expect(how.Locator("[aria-pressed=true]")).ToHaveTextAsync([$"{heavy} or closest ✓"]);
            await Assertions.Expect(card.Locator(".sv-r").Nth(1).Locator("span").Last).ToHaveTextAsync($"Any Game ({heavy})");
            Assert.Equal(heavy, (await BallotAsync(night, me))!.PreferredComplexity);
        }

        await MyPagesTests.NoSideScrollAsync(page);
        await CloseAsync(dialog);

        // Everyone's Sheet view, the Night page and My picks.
        await GoAsync(page, night);
        await ShowsAsync(card, "Any Game (Heavy)", Choose, Choose);
        var other = await OpenAsync(night, width, height, null);
        await ShowsAsync(ParticipantCard(other, name), "Any Game (Heavy)", "", "");
        await GoAsync(other, night, "guided");
        await Assertions.Expect(width < 768 ? other.Locator(".np-person").Filter(new() { HasText = name }) : other.Locator(".np-table tr").Filter(new() { HasText = name })).ToContainTextAsync("Any Game (Heavy)");
        await PicksAsync(page, night, me);
        var list = page.GetByRole(AriaRole.List, new() { Name = "Your ranked picks" }).GetByRole(AriaRole.Listitem);
        await Assertions.Expect(list).ToHaveTextAsync(["Any Game (Heavy)"]);
        // A "Not for me" mark keeps it.
        await page.GetByRole(AriaRole.Button, new() { Name = $"Not for me: {night.Games[2].Name}", Exact = true }).ClickAsync();
        await HoldsAsync(night, me, "", no: "3");
        Assert.Equal(PreferredComplexity.Heavy, (await BallotAsync(night, me))!.PreferredComplexity);

        // No preference again, and nothing kept once any game is taken back and chosen again.
        await GoAsync(page, night);
        await Cell(card, "1st Choice").ClickAsync();
        await Answer("No preference").ClickAsync();
        await Assertions.Expect(card.Locator(".sv-r").Nth(1).Locator("span").Last).ToHaveTextAsync(AnyGame);
        await Answer("Light").ClickAsync();
        await Assertions.Expect(how.Locator("[aria-pressed=true]")).ToHaveTextAsync(["Light or closest ✓"]);
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Clear", Exact = true }).ClickAsync();
        await Assertions.Expect(dialog).ToContainTextAsync("Nothing chosen yet.");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Choose " + AnyGame }).ClickAsync();
        await Assertions.Expect(how.Locator("[aria-pressed=true]")).ToHaveTextAsync(["No preference ✓"]);
        Assert.Null((await BallotAsync(night, me))!.PreferredComplexity);
    }

    [Theory]
    [MemberData(nameof(Sizes))]
    public async Task Your_own_name_withdraws_you_and_Sheet_view_stays_open(int width, int height)
    {
        var night = await NightAsync();
        await OfferAsync(night, night.Organiser, night.Games[0].Id);
        await VotingAsync(night);
        var (me, name) = await NameAsync();
        await RegisterAsync(night, me);
        Assert.True((await UseAsync(sp => sp.GetRequiredService<IRankOfferedGames>().CastAsync(night.Id, me, [night.Games[0].Id], [], [], me, Channel.OpenLink, Ct))).IsSuccess);
        var page = await OpenAsync(night, width, height, me);
        var card = page.Locator("[data-mine=true]");
        await ShowsAsync(card, night.Games[0].Name, Choose, Choose);
        await Cell(card, "Participant").ClickAsync();
        var dialog = Dialog(page, "Can't come?");
        await Assertions.Expect(dialog).ToContainTextAsync($"You're coming to {night.Date:dddd d MMMM}.");
        await Assertions.Expect(dialog).ToContainTextAsync("Your picks are removed with you. You can say you're coming again while the night is open.");
        // Nothing goes until it is pressed.
        await CloseAsync(dialog);
        await Assertions.Expect(card).ToContainTextAsync(name);

        await Cell(card, "Participant").ClickAsync();
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Withdraw from this night" }).ClickAsync();
        await Assertions.Expect(dialog).ToHaveCountAsync(0);
        await Assertions.Expect(card).ToHaveCountAsync(0);
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "+ Attending this week" })).ToBeVisibleAsync();
        Assert.DoesNotContain(await UseAsync(sp => sp.GetRequiredService<IGameNightQueries>().GetRegistrationsAsync(night.Id, Ct)), r => r.PersonId == me);
        await GoAsync(page, night);
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "+ Attending this week" })).ToBeVisibleAsync();
        await Assertions.Expect(ParticipantCard(page, name)).ToHaveCountAsync(0);
        var other = await OpenAsync(night, width, height, null);
        await Assertions.Expect(other.Locator("[data-card=host]").First).ToBeVisibleAsync();
        await Assertions.Expect(ParticipantCard(other, name)).ToHaveCountAsync(0);

        // Their picks went with them, as the sheet said (FR-022): coming back, they choose again.
        await DispatchAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "+ Attending this week" }).ClickAsync();
        await ShowsAsync(card, Choose, Choose, Choose);
    }

    [Theory]
    [MemberData(nameof(Sizes))]
    public async Task A_reserve_leaves_the_list_from_their_own_name_and_a_kept_place_is_said_to_be_kept(int width, int height)
    {
        var night = await NightAsync();
        await OfferAsync(night, night.Organiser, night.Games[0].Id);
        var (coming, _) = await NameAsync();
        await RegisterAsync(night, coming);
        var (reserve, name) = await NameAsync();
        await FullAsync(night, reserve);

        // Coming, while someone waits: the place goes to the reserves.
        var theirs = await OpenAsync(night, width, height, coming);
        await Cell(theirs.Locator("[data-mine=true]"), "Participant").ClickAsync();
        await Assertions.Expect(Dialog(theirs, "Can't come?")).ToContainTextAsync("Your picks are removed with you. Your place is kept for the reserves.");

        var page = await OpenAsync(night, width, height, reserve);
        var list = page.Locator("[data-reserves]");
        await Assertions.Expect(list).ToHaveClassAsync(new Regex("sv-mine"));
        await Cell(list, "Reserve 1").ClickAsync();
        var dialog = Dialog(page, "Can't come?");
        await Assertions.Expect(dialog).ToContainTextAsync($"You're 1st on the Reserves List for {night.Date:dddd d MMMM}.");
        await Assertions.Expect(dialog).ToContainTextAsync("You can join it again while the night is open.");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Leave the Reserves List" }).ClickAsync();
        await Assertions.Expect(dialog).ToHaveCountAsync(0);
        await Assertions.Expect(list).Not.ToContainTextAsync(name);
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "+ Join the reserves" })).ToBeVisibleAsync();
        Assert.Empty(await UseAsync(sp => sp.GetRequiredService<IGameNightQueries>().GetWaitingListAsync(night.Id, Ct)));
        await GoAsync(page, night);
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "+ Join the reserves" })).ToBeVisibleAsync();
        await Assertions.Expect(list).Not.ToContainTextAsync(name);
        await GoAsync(theirs, night);
        await Assertions.Expect(theirs.Locator("[data-reserves]")).ToBeVisibleAsync();
        await Assertions.Expect(theirs.Locator("[data-reserves]")).Not.ToContainTextAsync(name);
    }

    [Theory]
    [MemberData(nameof(Sizes))]
    public async Task A_host_is_told_to_withdraw_their_games_first(int width, int height)
    {
        var night = await NightAsync();
        var (me, name) = await NameAsync();
        await OfferAsync(night, me, night.Games[0].Id);
        var page = await OpenAsync(night, width, height, me);
        await Cell(page.Locator("[data-mine=true]"), "Participant").ClickAsync();
        var dialog = Dialog(page, "Can't come?");
        await Assertions.Expect(dialog).ToContainTextAsync("You're hosting on this night. Withdraw your games first, or ask an organiser.");
        await Assertions.Expect(dialog.GetByRole(AriaRole.Button)).ToHaveTextAsync(["Close"]);
        await CloseAsync(dialog);

        // Still coming and still hosting, after a reload and for everyone else.
        await GoAsync(page, night);
        foreach (var sheet in new[] { page, await OpenAsync(night, width, height, null) })
        {
            await ShowsAsync(HostCard(sheet, name), night.Games[0].Name);
            await Assertions.Expect(ParticipantCard(sheet, name)).ToHaveCountAsync(1);
        }
    }

    /// <summary>
    /// A host's own games stand in as their choices, the preferred one first and then by number, on Sheet view and the Night
    /// page, where they count like any others; the first change makes the card their own.
    /// </summary>
    [Theory]
    [MemberData(nameof(Sizes))]
    public async Task A_hosts_own_games_stand_in_as_their_choices_and_count(int width, int height)
    {
        var night = await NightAsync();
        var (me, name) = await NameAsync();
        var (a, b, c) = (night.Games[0], night.Games[1], night.Games[2]);
        await OfferAsync(night, me, a.Id);
        await OfferAsync(night, me, b.Id, preferred: true);
        await OfferAsync(night, me, c.Id);

        var page = await OpenAsync(night, width, height, me);
        await ShowsAsync(page.Locator("[data-mine=true]"), b.Name, a.Name, c.Name);
        var other = await OpenAsync(night, width, height, null);
        await ShowsAsync(ParticipantCard(other, name), b.Name, a.Name, c.Name);

        await GoAsync(page, night, "guided");
        var row = width < 768 ? page.Locator(".np-person").Filter(new() { HasText = name }) : page.Locator(".np-table tr").Filter(new() { HasText = name });
        await Assertions.Expect(row.Locator(".np-rank")).ToHaveTextAsync([$"1 {b.Name}", $"2 {a.Name}", $"3 {c.Name}"]);
        if (width < 768)
        {
            await page.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Games offered") }).ClickAsync();
        }

        await Assertions.Expect(page.Locator($"#game-{b.Id.Value:N}")).ToContainTextAsync("1st by 1");
        await Assertions.Expect(page.Locator($"#game-{a.Id.Value:N}")).ToContainTextAsync("2nd by 1");

        await VotingAsync(night);
        await GoAsync(page, night);
        var card = page.Locator("[data-mine=true]");
        await Cell(card, "1st Choice").ClickAsync();
        var dialog = Dialog(page, "Your 1st choice");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Clear", Exact = true }).ClickAsync();
        await Assertions.Expect(dialog).ToContainTextAsync("Nothing chosen yet.");
        await CloseAsync(dialog);
        await ShowsAsync(card, Choose, a.Name, c.Name);
        await GoAsync(page, night);
        await ShowsAsync(card, Choose, a.Name, c.Name);
        await GoAsync(other, night);
        await ShowsAsync(ParticipantCard(other, name), "", a.Name, c.Name);
    }

    [Theory]
    [MemberData(nameof(Sizes))]
    public async Task A_games_card_ends_with_its_hosts_tutorial_and_has_none_when_they_gave_none(int width, int height)
    {
        const string link = "https://example.test/how-to-play";
        var night = await NightAsync();
        var (with, without) = (night.Games[0], night.Games[1]);
        var offered = await OfferAsync(night, night.Organiser, with.Id);
        await OfferAsync(night, night.Organiser, without.Id);
        await UseAsync(async sp => (await sp.GetRequiredService<INominate>().SetTutorialLinkAsync(night.Id, offered.NominationId, link, night.Organiser, Channel.SignedIn, Ct)).IsSuccess);
        // The game's last tutorial from another night is not this host's.
        await UseAsync(async sp => (await sp.GetRequiredService<IFindAGame>().SetTutorialLinkAsync(without.Id, "https://example.test/another-night", Ct)).IsSuccess);
        try
        {
            await VotingAsync(night);
            var (me, _) = await NameAsync();
            await RegisterAsync(night, me);

            async Task HasTutorialAsync(ILocator cards)
            {
                var tutorial = cards.Filter(new() { HasText = with.Name }).Locator(".np-meta").GetByRole(AriaRole.Link, new() { Name = $"Tutorial for {with.Name} (opens in a new tab)" });
                await Assertions.Expect(tutorial).ToHaveTextAsync("Tutorial ↗");
                await Assertions.Expect(tutorial).ToHaveAttributeAsync("href", link);
                await Assertions.Expect(tutorial).ToHaveAttributeAsync("target", "_blank");
                await Assertions.Expect(cards.Filter(new() { HasText = with.Name }).Locator(".np-meta")).ToHaveTextAsync(new Regex(" · Tutorial ↗$"));
                await Assertions.Expect(cards.Filter(new() { HasText = without.Name }).GetByRole(AriaRole.Link)).ToHaveCountAsync(0);
            }

            var page = await OpenAsync(night, width, height, me);
            foreach (var (cell, title) in new[] { ("1st Choice", "Your 1st choice"), ("Also happy to play", "Also happy to play") })
            {
                await Cell(page.Locator("[data-mine=true]"), cell).ClickAsync();
                await HasTutorialAsync(Dialog(page, title).Locator(".np-game"));
                await CloseAsync(Dialog(page, title));
            }

            // A second person sees it on their own Sheet view, and after a reload.
            var (you, _) = await NameAsync();
            await RegisterAsync(night, you);
            var other = await OpenAsync(night, width, height, you);
            foreach (var again in new[] { false, true })
            {
                if (again)
                {
                    await GoAsync(other, night);
                }

                await Cell(other.Locator("[data-mine=true]"), "1st Choice").ClickAsync();
                await HasTutorialAsync(Dialog(other, "Your 1st choice").Locator(".np-game"));
                await CloseAsync(Dialog(other, "Your 1st choice"));
            }

            await GoAsync(page, night, "guided");
            if (width < 768)
            {
                await page.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Games offered") }).ClickAsync();
            }

            await HasTutorialAsync(page.Locator(".np-games .np-game"));
            await PicksAsync(page, night, me);
            await HasTutorialAsync(page.Locator(".mp-game"));
            await BoardShots.BesideAsync(page, "selection/participant-choice/ranked-choice/MyPicks.html", b => b.Locator("section.gk-stack").First.Locator(".gk-frame").Nth(width < 768 ? 0 : 1), "MyPicks-tutorial");
        }
        finally
        {
            await UseAsync(async sp => (await sp.GetRequiredService<IFindAGame>().SetTutorialLinkAsync(without.Id, without.TutorialLink, Ct)).IsSuccess);
        }
    }

    /// <summary>Home's My picks tile: someone on any game has chosen, so it never says "0 of 3 picked".</summary>
    [Theory]
    [MemberData(nameof(Sizes))]
    public async Task Home_never_says_someone_on_any_game_has_picked_nothing(int width, int height)
    {
        var night = app.CurrentNight;
        var organiser = await UseAsync(async sp => (await sp.GetRequiredService<IMembershipQueries>().GetOrganisersAsync(Ct))[0]);
        var dana = await UseAsync(async sp => (await sp.GetRequiredService<IPeopleQueries>().GetAccountsAsync(Ct)).Single(p => p.DisplayName == "Dana Player").Id);
        var was = await UseAsync(sp => sp.GetRequiredService<ISelectionQueries>().GetBallotAsync(night, dana, Ct));
        await UseAsync(async sp => (await sp.GetRequiredService<IRegister>().RegisterAsync(night, dana, organiser, Channel.Proxy, Ct)).IsSuccess);
        try
        {
            var cast = await UseAsync(sp => sp.GetRequiredService<IRankOfferedGames>().CastAsync(night, dana, [], [], [], dana, Channel.SignedIn, Ct, null, true));
            Assert.True(cast.IsSuccess, cast.Refusal?.Message);
            var page = await (await app.Browser.NewContextAsync(new() { ViewportSize = new() { Width = width, Height = height }, IsMobile = width < 768, HasTouch = width < 768 })).NewPageAsync();
            await page.GotoAsync(app.BaseUrl + "/me");
            await page.GetByRole(AriaRole.Button, new() { Name = "Dana Player" }).ClickAsync();
            await Assertions.Expect(page.Locator("#main")).ToBeAttachedAsync();
            await page.GotoAsync(app.BaseUrl + "/");
            var tile = page.GetByRole(AriaRole.Link, new() { NameRegex = new Regex("^Your picks") });
            await Assertions.Expect(tile).ToContainTextAsync("Change until picking closes");
            await Assertions.Expect(tile).Not.ToContainTextAsync("picked");
        }
        finally
        {
            await UseAsync(async sp => (await sp.GetRequiredService<IRankOfferedGames>().CastAsync(night, dana, was?.Places ?? was?.Ranks ?? [], was?.Ok ?? [], was?.No ?? [], dana, Channel.SignedIn, Ct, was?.Teach, false)).IsSuccess);
        }
    }

    private async Task PicksAsync(IPage page, Night night, PersonId person)
    {
        await page.GotoAsync($"{app.BaseUrl}{app.ClubLinkPath}/nights/{night.Id.Value}/picks/{person.Value}");
        await Assertions.Expect(page.Locator("[data-live=true]").First).ToBeAttachedAsync();
    }

    /// <summary>The ballot as saved: which game is in each place (0 where it is empty), the OK marks and the "Not for me" marks, each by its number among the night's games.</summary>
    private async Task HoldsAsync(Night night, PersonId person, string places, string ok = "", string no = "")
    {
        var games = night.Games.Select(g => g.Id.Value).ToList();
        string Of(IEnumerable<GameId> ids) => string.Join(",", ids.Select(g => games.IndexOf(g.Value) + 1));
        var held = "";
        for (var i = 0; i < 60; i++)
        {
            var b = (await BallotAsync(night, person))!;
            held = $"places {Of(b.Places!)} ok {Of(b.Ok)} no {Of(b.No)}";
            if (held == $"places {places} ok {ok} no {no}")
            {
                return;
            }

            await Task.Delay(100, Ct);
        }

        Assert.Equal($"places {places} ok {ok} no {no}", held);
    }

    /// <summary>
    /// My picks saves the whole ballot at every tap, so it saves each pick in the place it holds: a lone 3rd made on Sheet view
    /// stays the 3rd when another game is marked, a teach question answered, or another game picked and taken out again.
    /// </summary>
    [Theory]
    [MemberData(nameof(Sizes))]
    public async Task My_picks_moves_no_pick_when_something_else_changes(int width, int height)
    {
        var night = await NightAsync();
        var (host, _) = await NameAsync();
        for (var i = 0; i < 4; i++)
        {
            await OfferAsync(night, i < 3 ? night.Organiser : host, night.Games[i].Id);
        }

        await VotingAsync(night);
        var (me, _) = await NameAsync();
        await RegisterAsync(night, me);
        var ids = night.Games.Select(g => g.Id).ToList();
        await UseAsync(async sp => (await sp.GetRequiredService<IRankOfferedGames>().CastAsync(night.Id, me, [new GameId(Guid.Empty), new GameId(Guid.Empty), ids[0]], [], [], me, Channel.OpenLink, Ct)).IsSuccess);
        await HoldsAsync(night, me, "0,0,1");

        var page = await OpenAsync(night, width, height, me);
        await PicksAsync(page, night, me);
        ILocator Of(int game, string act) => page.Locator($"#game-{ids[game].Value:N}").GetByRole(AriaRole.Button, new() { Name = $"{act}: {night.Games[game].Name}", Exact = true });

        await Of(1, "OK").ClickAsync();
        await HoldsAsync(night, me, "0,0,1", ok: "2");
        await Of(2, "Not for me").ClickAsync();
        await HoldsAsync(night, me, "0,0,1", ok: "2", no: "3");
        await page.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^I need a teach") }).First.ClickAsync();
        for (var i = 0; i < 60 && (await BallotAsync(night, me))!.Teach is not { Count: 1 }; i++)
        {
            await Task.Delay(100, Ct);
        }

        Assert.Equal(ids[0], Assert.Single((await BallotAsync(night, me))!.Teach!).Key);
        await HoldsAsync(night, me, "0,0,1", ok: "2", no: "3");

        // Picking another game puts it in an empty place, and taking it out empties that one only.
        await Of(3, "Pick").ClickAsync();
        await HoldsAsync(night, me, "4,0,1", ok: "2", no: "3");
        var list = page.GetByRole(AriaRole.List, new() { Name = "Your ranked picks" }).GetByRole(AriaRole.Listitem);
        await Assertions.Expect(list).ToHaveCountAsync(2);
        await list.Filter(new() { HasText = night.Games[3].Name }).GetByRole(AriaRole.Button, new() { Name = $"Remove: {night.Games[3].Name}" }).ClickAsync();
        await HoldsAsync(night, me, "0,0,1", ok: "2", no: "3");

        // Sheet view still shows the lone 3rd in its own cell.
        await GoAsync(page, night);
        await ShowsAsync(page.Locator("[data-mine=true]"), Choose, Choose, night.Games[0].Name);
    }

    /// <summary>My picks reads "Any Game (No Preference)" in the list for someone on any game (MyPicks.html); marking a game "Not for me" keeps it, and marking one OK or picking one replaces it.</summary>
    [Theory]
    [MemberData(nameof(Sizes))]
    public async Task My_picks_says_any_game_until_a_game_is_picked_or_marked_OK(int width, int height)
    {
        var night = await NightAsync();
        for (var i = 0; i < 3; i++)
        {
            await OfferAsync(night, night.Organiser, night.Games[i].Id);
        }

        await VotingAsync(night);
        var (me, _) = await NameAsync();
        await RegisterAsync(night, me);
        async Task AnyGameAsync() => Assert.True(await UseAsync(async sp => (await sp.GetRequiredService<IRankOfferedGames>().CastAsync(night.Id, me, [], [], [], me, Channel.OpenLink, Ct, null, true)).IsSuccess));
        await AnyGameAsync();
        var page = await OpenAsync(night, width, height, me);
        await PicksAsync(page, night, me);
        var list = page.GetByRole(AriaRole.List, new() { Name = "Your ranked picks" }).GetByRole(AriaRole.Listitem);
        ILocator Of(int game, string act) => page.GetByRole(AriaRole.Button, new() { Name = $"{act}: {night.Games[game].Name}", Exact = true });

        await Assertions.Expect(list).ToHaveTextAsync([AnyGame]);
        await Assertions.Expect(page.GetByText("No picks yet.")).ToHaveCountAsync(0);
        await BoardShots.BesideAsync(page, "selection/participant-choice/ranked-choice/MyPicks.html", b => b.Locator("section.gk-stack").First.Locator(".gk-frame").Nth(width < 768 ? 0 : 1), "MyPicks-any-game");
        await Of(2, "Not for me").ClickAsync();
        await HoldsAsync(night, me, "", no: "3");
        Assert.True((await BallotAsync(night, me))!.AnyGame);
        await Assertions.Expect(list).ToHaveTextAsync([AnyGame]);

        await Of(0, "OK").ClickAsync();
        await HoldsAsync(night, me, "", ok: "1", no: "3");
        await Assertions.Expect(list).ToHaveCountAsync(0);
        await Assertions.Expect(page.GetByText("No picks yet.")).ToBeVisibleAsync();
        Assert.False((await BallotAsync(night, me))!.AnyGame);

        await AnyGameAsync();
        await PicksAsync(page, night, me);
        await Assertions.Expect(list).ToHaveTextAsync([AnyGame]);
        await Of(1, "Pick").ClickAsync();
        await HoldsAsync(night, me, "2", no: "3");
        await Assertions.Expect(list).ToHaveCountAsync(1);
        await Assertions.Expect(list).ToContainTextAsync(night.Games[1].Name);
        Assert.False((await BallotAsync(night, me))!.AnyGame);
    }

    /// <summary>"Can't come?" on the Night page is the one sheet Sheet view opens: a place kept for the reserves says so, and a host is told what to do first.</summary>
    [Theory]
    [MemberData(nameof(Sizes))]
    public async Task The_Night_page_opens_the_same_Cant_come_sheet(int width, int height)
    {
        const string board = "game-nights/core/NightPage.html";
        ILocator Frame(IPage b) => b.Locator("section.gk-stack").Nth(5).Locator(".gk-frame").Nth(width < 768 ? 0 : 1);
        var night = await NightAsync();
        var (host, _) = await NameAsync();
        await OfferAsync(night, host, night.Games[0].Id);
        var (me, _) = await NameAsync();
        await RegisterAsync(night, me);

        var page = await OpenAsync(night, width, height, me, "guided");
        var cant = page.Locator(".np-hero").GetByRole(AriaRole.Button, new() { Name = "Can't come?" });
        await cant.ClickAsync();
        var sheet = Dialog(page, "Can't come?");
        await Assertions.Expect(sheet).ToContainTextAsync($"You're coming to {night.Date:dddd d MMMM}.");
        await Assertions.Expect(sheet).ToContainTextAsync("Your picks are removed with you. You can say you're coming again while the night is open.");
        await BoardShots.BesideAsync(page, board, Frame, "NightPage-cant-come", "change");
        await CloseAsync(sheet);

        var (reserve, _) = await NameAsync();
        await FullAsync(night, reserve);
        await GoAsync(page, night, "guided");
        await cant.ClickAsync();
        await Assertions.Expect(sheet).ToContainTextAsync("Your picks are removed with you. Your place is kept for the reserves.");
        await BoardShots.BesideAsync(page, board, Frame, "NightPage-cant-come-kept", "change");
        await sheet.GetByRole(AriaRole.Button, new() { Name = "Withdraw from this night" }).ClickAsync();
        await Assertions.Expect(sheet).ToHaveCountAsync(0);
        await Assertions.Expect(cant).ToHaveCountAsync(0);
        Assert.DoesNotContain(await UseAsync(sp => sp.GetRequiredService<IGameNightQueries>().GetRegistrationsAsync(night.Id, Ct)), r => r.PersonId == me);

        var theirs = await OpenAsync(night, width, height, host, "guided");
        await theirs.Locator(".np-hero").GetByRole(AriaRole.Button, new() { Name = "Can't come?" }).ClickAsync();
        var told = Dialog(theirs, "Can't come?");
        await Assertions.Expect(told).ToContainTextAsync("You're hosting on this night. Withdraw your games first, or ask an organiser.");
        await Assertions.Expect(told.GetByRole(AriaRole.Button)).ToHaveTextAsync(["Close"]);
        await BoardShots.BesideAsync(theirs, "selection/modes/democracy/SheetView.dc.html", b => b.Locator(".gk-sheet:visible").Filter(new() { HasText = "You're hosting on this night" }).First, "NightPage-cant-come-host");
    }

    /// <summary>Host games on the Night page, when you can't offer a game (HostGames.html): one line says why, with "+ Join the reserves" under it when there is no place.</summary>
    [Theory]
    [MemberData(nameof(Sizes))]
    public async Task Host_games_on_the_Night_page_says_why_and_offers_the_reserves(int width, int height)
    {
        const string board = "selection/game-offering/host-picks/HostGames.html";
        static ILocator Lines(IPage b) => b.Locator("section.gk-card").First;
        var night = await NightAsync();
        var (coming, _) = await NameAsync();
        await RegisterAsync(night, coming);
        var (first, _) = await NameAsync();
        await FullAsync(night, first);
        var (me, _) = await NameAsync();

        async Task<ILocator> HostingAsync(IPage page)
        {
            await page.GotoAsync($"{app.BaseUrl}{app.ClubLinkPath}/nights/{night.Id.Value}?view=guided&host=1");
            await Assertions.Expect(page.Locator("[data-live=true]").First).ToBeAttachedAsync();
            return page.Locator("#hosting");
        }

        var page = await OpenAsync(night, width, height, me, "guided");
        var part = await HostingAsync(page);
        await Assertions.Expect(part.Locator("[data-no-place]")).ToHaveTextAsync("This night is full. Join the reserves, and once you have a place you can offer a game.");
        await Assertions.Expect(part.GetByRole(AriaRole.Button, new() { Name = "+ Join the reserves" })).ToBeVisibleAsync();
        await Assertions.Expect(part.GetByRole(AriaRole.Searchbox)).ToHaveCountAsync(0);
        await part.ScrollIntoViewIfNeededAsync();
        await BoardShots.BesideAsync(page, board, Lines, "HostGames-full");

        // Room, and a reserve not in it yet: "+ Join the reserves" is still there, and works.
        await HostCallOpensAsync(night.Id, DateTimeOffset.UtcNow.AddDays(1));
        await UseAsync(async sp => (await sp.GetRequiredService<IScheduleNights>().ChangeAsync(night.Id, new NightChange(Capacity: 9), night.Organiser, Ct)).IsSuccess);
        await UseAsync(async sp =>
        {

            if ((await sp.GetRequiredService<IGameNightQueries>().GetWaitingListAsync(night.Id, Ct)).Count == 0)
            {
                Assert.Fail("The reserve was given a place while nothing was open.");
            }

            return true;
        });
        await HostCallOpensAsync(night.Id, DateTimeOffset.UtcNow.AddMinutes(-1));
        part = await HostingAsync(page);
        await Assertions.Expect(part.Locator("[data-no-place]")).ToHaveTextAsync("Join the reserves and you get the next place that frees up.");
        await part.GetByRole(AriaRole.Button, new() { Name = "+ Join the reserves" }).ClickAsync();
        await Assertions.Expect(part.Locator("[data-no-place]")).ToHaveTextAsync("You're on the Reserves List. You can offer games once you have a place.");
        await Assertions.Expect(part.GetByRole(AriaRole.Button, new() { Name = "+ Join the reserves" })).ToHaveCountAsync(0);
        Assert.Equal([first, me], (await UseAsync(sp => sp.GetRequiredService<IGameNightQueries>().GetWaitingListAsync(night.Id, Ct))).Select(w => w.PersonId).ToArray());

        // Before offering opens: the one line, and no finder.
        await UseAsync(async sp =>
        {
            var db = sp.GetRequiredService<GameKnights.Selection.Data.SelectionDbContext>();
            foreach (var phase in await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.ToListAsync(db.Set<GameKnights.Selection.Domain.Phases.Phase>().Where(p => p.GameNightId == night.Id), Ct))
            {
                db.Entry(phase).Property(p => p.OpensAt).CurrentValue = phase.Kind == "HostCall" ? DateTimeOffset.UtcNow.AddDays(10) : null;
                db.Entry(phase).Property(p => p.ClosesAt).CurrentValue = null;
            }

            return await db.SaveChangesAsync(Ct);
        });
        part = await HostingAsync(page);
        await Assertions.Expect(part.GetByText("Offering isn't open yet, so no game can be added.", new() { Exact = true })).ToBeVisibleAsync();
        await Assertions.Expect(part.GetByRole(AriaRole.Searchbox)).ToHaveCountAsync(0);
        await Assertions.Expect(part.GetByText("You haven't nominated anything yet.")).ToHaveCountAsync(0);
        await part.ScrollIntoViewIfNeededAsync();
        await BoardShots.BesideAsync(page, board, Lines, "HostGames-not-open");
    }

    /// <summary>FR-008: a reserve who gets a place while games are being offered is coming at once, and offers a game on both views.</summary>
    [Theory]
    [InlineData(375, 812, "whole-night")]
    [InlineData(375, 812, "guided")]
    [InlineData(1280, 800, "whole-night")]
    [InlineData(1280, 800, "guided")]
    public async Task A_reserve_given_a_place_while_games_are_offered_offers_a_game(int width, int height, string view)
    {
        var night = await NightAsync();
        var (coming, _) = await NameAsync();
        await RegisterAsync(night, coming);
        var (me, name) = await NameAsync();
        await FullAsync(night, me);
        var page = await OpenAsync(night, width, height, me, view);
        async Task<ILocator> HostingAsync()
        {
            await page.GotoAsync($"{app.BaseUrl}{app.ClubLinkPath}/nights/{night.Id.Value}?view={view}&host=1");
            await Assertions.Expect(page.Locator(view == "whole-night" ? "[data-sheet-live=true]" : "[data-live=true]").First).ToBeAttachedAsync();
            return view == "whole-night" ? Dialog(page, "Host games") : page.Locator("#hosting");
        }

        await Assertions.Expect((await HostingAsync()).Locator("[data-no-place]")).ToHaveTextAsync("You're on the Reserves List. You can offer games once you have a place.");

        Assert.True(await UseAsync(async sp => (await sp.GetRequiredService<IRegister>().WithdrawAsync(night.Id, coming, night.Organiser, Channel.Proxy, Ct)).IsSuccess));

        // Host games is still open, and follows: no reload, no closing it first.
        var part = view == "whole-night" ? Dialog(page, "Host games") : page.Locator("#hosting");
        await Assertions.Expect(part.Locator("[data-no-place]")).ToHaveCountAsync(0);
        await SearchAsync(part, "Carcassonne");
        await part.GetByRole(AriaRole.Button, new() { Name = "Nominate Carcassonne", Exact = true }).ClickAsync();
        await Assertions.Expect(view == "whole-night" ? HostCard(page, name) : part.Locator("#hosting-title")).ToContainTextAsync(view == "whole-night" ? "Carcassonne" : "(1 of ");
        var offered = Assert.Single(await UseAsync(sp => sp.GetRequiredService<ISelectionQueries>().GetOfferedGamesAsync(night.Id, Ct)));
        Assert.Equal(me, Assert.Single(offered.Hosts).Host);
        Assert.Contains(await UseAsync(sp => sp.GetRequiredService<IGameNightQueries>().GetRegistrationsAsync(night.Id, Ct)), r => r.PersonId == me);
    }

    /// <summary>
    /// The hero on a full night (NightPage.html; shell.js heroState): while the host call or voting is open, someone who isn't
    /// coming is told what joining the reserves gives them; between the two nobody moves up, so it isn't said.
    /// </summary>
    [Theory]
    [MemberData(nameof(Sizes))]
    public async Task The_hero_of_a_full_night_says_what_joining_the_reserves_gives_you(int width, int height)
    {
        const string Next = "Join the reserves and you get the next place that frees up.";
        var night = await NightAsync();
        await RegisterAsync(night, (await NameAsync()).Id);
        var (me, _) = await NameAsync();
        var page = await OpenAsync(night, width, height, me, "guided");
        var line = page.Locator("[data-hero-line]");
        await Assertions.Expect(page.Locator(".np-hero").GetByRole(AriaRole.Button, new() { Name = "I'm coming" })).ToBeVisibleAsync();
        await Assertions.Expect(line).ToHaveCountAsync(0);

        // Offering games.
        await UseAsync(async sp => (await sp.GetRequiredService<IScheduleNights>().ChangeAsync(night.Id, new NightChange(Capacity: 1), night.Organiser, Ct)).IsSuccess);
        await GoAsync(page, night, "guided");
        await Assertions.Expect(line).ToHaveTextAsync(Next);
        await BoardShots.BesideAsync(page, "game-nights/core/NightPage.html",
            b => b.Locator("section.gk-stack").Filter(new() { HasText = "Thursday 31 December one-off · full" }).Locator(".gk-frame").Nth(width < 768 ? 0 : 1), "NightPage-full");
        await MyPagesTests.NoSideScrollAsync(page);

        // Between the two, with voting opening tomorrow: nothing gives a place until then.
        await VotingAsync(night);
        await PhaseOpensAsync(night.Id, "Voting", DateTimeOffset.UtcNow.AddDays(1));
        await GoAsync(page, night, "guided");
        await Assertions.Expect(page.Locator(".np-hero").GetByRole(AriaRole.Button, new() { Name = "+ Join the reserves" })).ToBeVisibleAsync();
        await Assertions.Expect(line).ToHaveCountAsync(0);

        // Picking games.
        await PhaseOpensAsync(night.Id, "Voting", DateTimeOffset.UtcNow.AddMinutes(-1));
        await GoAsync(page, night, "guided");
        await Assertions.Expect(line).ToHaveTextAsync(Next);

        // On the list, they are told so instead.
        await page.GetByRole(AriaRole.Button, new() { Name = "+ Join the reserves" }).ClickAsync();
        await Assertions.Expect(page.Locator("[data-reserve]")).ToBeVisibleAsync();
        await Assertions.Expect(line).ToHaveCountAsync(0);
    }

    /// <summary>
    /// Once voting has closed nobody moves up by themself (NightPage.html, NightsList.dc.html), so no view says a reserve gets the
    /// next place, and nobody who can only wait is told they can still sign up.
    /// </summary>
    [Theory]
    [MemberData(nameof(Sizes))]
    public async Task After_voting_closes_a_reserve_is_told_an_organiser_gives_the_places(int width, int height)
    {
        const string Waiting = "You're on the Reserves List. An organiser can give you a place if one frees up.";
        static ILocator Status(IPage page) => page.Locator("[aria-live=polite]").Filter(new() { HasText = Waiting });
        var night = await NightAsync();
        await RegisterAsync(night, (await NameAsync()).Id);
        await FullAsync(night, (await NameAsync()).Id);
        await VotingAsync(night);
        Assert.True(await UseAsync(async sp => (await sp.GetRequiredService<IControlPhases>().CloseAsync(night.Id, "Voting", night.Organiser, Ct)).IsSuccess));

        var (me, _) = await NameAsync();
        var page = await OpenAsync(night, width, height, me, "guided");
        var line = page.Locator("[data-hero-line]");
        await Assertions.Expect(line).ToHaveTextAsync("Voting has closed. Join the reserves, and an organiser can give you a place if one frees up.");
        await page.GetByRole(AriaRole.Button, new() { Name = "+ Join the reserves" }).ClickAsync();
        await Assertions.Expect(page.Locator("[data-reserve]")).ToHaveTextAsync(Waiting);
        await Assertions.Expect(line).ToHaveTextAsync("Voting has closed.");
        await Assertions.Expect(Status(page)).ToBeAttachedAsync();
        await Assertions.Expect(page.Locator(".np-hero").GetByText("next place that frees up")).ToHaveCountAsync(0);

        page = await OpenAsync(night, width, height, (await NameAsync()).Id);
        await page.GetByRole(AriaRole.Button, new() { Name = "+ Join the reserves" }).ClickAsync();
        await Assertions.Expect(Status(page)).ToBeAttachedAsync();

        page = await OpenAsync(night, width, height, (await NameAsync()).Id);
        await page.GotoAsync(app.BaseUrl + app.ClubLinkPath);
        await Assertions.Expect(page.Locator("[data-live=true]").First).ToBeAttachedAsync();
        var card = page.GetByRole(AriaRole.Article, new() { NameRegex = new Regex(Regex.Escape(night.Date.ToString("d MMMM")) + "\\b") }).Filter(new() { HasText = night.Date.ToString("yyyy") });
        await card.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^\\+ Join the reserves") }).ClickAsync();
        await Assertions.Expect(page.Locator("[aria-live=polite]").Filter(new() { HasText = "An organiser can give you a place if one frees up." })).ToBeAttachedAsync();
    }

    /// <summary>A Host card draws the club's own number of games, and never fewer than a host's games already hold; the texts say the club's number. Three is as drawn, in seven rows.</summary>
    [Theory]
    [MemberData(nameof(Sizes))]
    public async Task A_host_card_has_as_many_games_as_the_club_lets_a_host_bring(int width, int height)
    {
        Task<bool> MostAsync(int games) => UseAsync(async sp =>
        {
            var organiser = (await sp.GetRequiredService<IMembershipQueries>().GetOrganisersAsync(Ct))[0];
            var changed = await sp.GetRequiredService<IChangeClubSettings>().ChangeAsync(new ClubSettingsChange(MaxNominationsPerHost: games), organiser, Ct);
            Assert.True(changed.IsSuccess, changed.Refusal?.Message);
            return true;
        });

        async Task<(IPage Page, ILocator Card)> CardAsync(int most, int offered)
        {
            await MostAsync(most);
            var night = await NightAsync();
            var (me, name) = await NameAsync();
            for (var i = 0; i < offered; i++)
            {
                await OfferAsync(night, me, night.Games[i].Id);
            }

            var page = await OpenAsync(night, width, height, me);
            var help = most == 1 ? "up to 1 game" : $"up to {most} games";
            await Assertions.Expect(page.Locator(".sv-host .sv-intro")).ToContainTextAsync($"List {help} you'd be eager to bring and teach.");
            await Assertions.Expect(page.Locator(".sv-help .help")).ToContainTextAsync($"Tap \"Host games\" to add {help}.");
            return (page, HostCard(page, name));
        }

        try
        {
            foreach (var most in new[] { 1, 3, 5, 8 })
            {
                var (page, card) = await CardAsync(most, 1);
                await Assertions.Expect(card.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Game \\d+:") })).ToHaveCountAsync(most);
                // Seven rows, name and all, until there are more games than rows.
                await Assertions.Expect(card.Locator(".sv-r")).ToHaveCountAsync(1 + Math.Max(6, most));
                await MyPagesTests.NoSideScrollAsync(page);
                await BoardShots.BesideAsync(page, "selection/modes/democracy/SheetView.dc.html",
                    b => b.Locator(".gk-frame").Filter(new() { HasText = "Host 01" }).Filter(new() { HasText = "Find a game…" }).Nth(width < 768 ? 0 : 2), $"SheetView-host-{most}", whole: true);
            }

            // The night keeps the number it opened with; a game with a higher number still has its cell.
            await MostAsync(3);
            var night = await NightAsync();
            var (me, name) = await NameAsync();
            await OfferAsync(night, me, night.Games[0].Id);
            await OfferAsync(night, me, night.Games[1].Id, number: 3);
            await UseAsync(async sp =>
            {
                var db = sp.GetRequiredService<GameKnights.Selection.Data.SelectionDbContext>();
                return await Microsoft.EntityFrameworkCore.RelationalDatabaseFacadeExtensions.ExecuteSqlAsync(db.Database, $"UPDATE selection_NightSettings SET MaxNominationsPerHost = 1 WHERE GameNightId = {night.Id.Value.ToString().ToUpperInvariant()}", Ct);
            });
            var lowered = await OpenAsync(night, width, height, me);
            var own = HostCard(lowered, name);
            await ShowsAsync(own, night.Games[0].Name, "", night.Games[1].Name);
            await Assertions.Expect(own.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Game 2:") })).ToHaveCountAsync(0);

            // Its sheet only clears it: another game there would be refused.
            await Cell(own, "Game 1:").ClickAsync();
            var first = Dialog(lowered, "Game 1");
            await Assertions.Expect(first.GetByRole(AriaRole.Heading, new() { Name = "Choose another" })).ToBeVisibleAsync();
            await CloseAsync(first);
            await Cell(own, "Game 3:").ClickAsync();
            var third = Dialog(lowered, "Game 3");
            await Assertions.Expect(third.GetByText(night.Games[1].Name).First).ToBeVisibleAsync();
            await BoardShots.BesideAsync(lowered, "selection/modes/democracy/SheetView.dc.html",
                b => b.Locator(".gk-sheet:visible").Filter(new() { HasText = "Choose another" }).First, "SheetView-game-past-the-most");
            await Assertions.Expect(third.GetByText("Choose another")).ToHaveCountAsync(0);
            await Assertions.Expect(third.GetByRole(AriaRole.Searchbox)).ToHaveCountAsync(0);
            await third.GetByRole(AriaRole.Button, new() { Name = "Clear", Exact = true }).ClickAsync();
            await ShowsAsync(own, night.Games[0].Name);
            await Assertions.Expect(own.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Game 3:") })).ToHaveCountAsync(0);
        }
        finally
        {
            await MostAsync(3);
        }
    }

    /// <summary>
    /// People on any game on Build tables (BuildTables.dc.html, design request 22): "Any game" in Not seated, last in "Who wants
    /// this" and in no count, and a game they marked "Not for me" last in "Seat … at…", where they can still be seated.
    /// </summary>
    [Theory]
    [MemberData(nameof(Sizes))]
    public async Task Build_tables_says_who_is_on_any_game_and_what_is_not_for_them(int width, int height)
    {
        const string board = "seating/core/BuildTables.dc.html";
        ILocator Frame(IPage b) => b.Locator(".gk-frame.bt-any").Nth(width < 768 ? 0 : 1);
        var night = await NightAsync();
        var offers = new List<Guid>();
        foreach (var g in night.Games.Take(3))
        {
            offers.Add((await OfferAsync(night, (await NameAsync()).Id, g.Id)).NominationId);
        }

        await VotingAsync(night);
        var (olive, oliveName) = await NameAsync();
        var (priya, priyaName) = await NameAsync();
        var (quinn, quinnName) = await NameAsync();
        var (noah, noahName) = await NameAsync();
        foreach (var person in new[] { olive, priya, quinn, noah })
        {
            await RegisterAsync(night, person);
        }

        var (a, b, c) = (night.Games[0], night.Games[1], night.Games[2]);
        await UseAsync(async sp =>
        {
            var rank = sp.GetRequiredService<IRankOfferedGames>();
            Assert.True((await rank.CastAsync(night.Id, olive, [], [], [], olive, Channel.OpenLink, Ct, null, true)).IsSuccess);
            Assert.True((await rank.CastAsync(night.Id, priya, [], [], [c.Id], priya, Channel.OpenLink, Ct, null, true)).IsSuccess);
            Assert.True((await rank.CastAsync(night.Id, quinn, [a.Id], [], [], quinn, Channel.OpenLink, Ct)).IsSuccess);
            Assert.True((await sp.GetRequiredService<IControlPhases>().CloseAsync(night.Id, "Voting", night.Organiser, Ct)).IsSuccess);
            var run = await sp.GetRequiredService<GameKnights.Seating.Contracts.IArrangeSeating>().SetGamesThatRunAsync(night.Id, offers, night.Organiser, Ct);
            Assert.True(run.IsSuccess, run.Refusal?.Message);
            return true;
        });

        var page = await (await app.Browser.NewContextAsync(new() { ViewportSize = new() { Width = width, Height = height } })).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + "/me");
        await page.GetByRole(AriaRole.Button, new() { Name = "Alex Organiser" }).ClickAsync();
        await Assertions.Expect(page.Locator("#main")).ToBeAttachedAsync();
        await page.GotoAsync($"{app.BaseUrl}/organiser/build-tables?night={night.Id.Value}");
        await Assertions.Expect(page.Locator("[data-live=true]").First).ToBeAttachedAsync();
        if (width < 768)
        {
            await page.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Not seated \\(") }).ClickAsync();
        }

        var tray = BuildTablesPage.NotSeated(page).GetByRole(AriaRole.Listitem);
        await Assertions.Expect(tray.Filter(new() { HasText = oliveName })).ToContainTextAsync("Any game");
        await Assertions.Expect(tray.Filter(new() { HasText = oliveName })).ToHaveAttributeAsync("title", AnyGame);
        await Assertions.Expect(tray.Filter(new() { HasText = noahName })).ToContainTextAsync("No picks");
        await Assertions.Expect(tray.Filter(new() { HasText = quinnName })).ToContainTextAsync($"1st {a.Name}");
        await BoardShots.BesideAsync(page, board, Frame, "BuildTables-not-seated");

        // "Seat … at…": the game they marked is last, under its own heading.
        await tray.Filter(new() { HasText = priyaName }).GetByRole(AriaRole.Button, new() { Name = "Other table…" }).ClickAsync();
        var seatAt = Dialog(page, $"Seat {priyaName} at…");
        await Assertions.Expect(seatAt.Locator("[data-group]")).ToHaveTextAsync(["Any game: tables with room", "Marked \"Not for me\""]);
        var rows = seatAt.GetByRole(AriaRole.Button).Filter(new() { HasTextRegex = new Regex("^\\s*\\d+\\. ") });
        await Assertions.Expect(rows).ToHaveCountAsync(3);
        await Assertions.Expect(rows.Last).ToContainTextAsync(c.Name);
        await Assertions.Expect(rows.Last).ToContainTextAsync("Has room · 1/");
        await BoardShots.BesideAsync(page, board, Frame, "BuildTables-seat-at");
        await seatAt.GetByRole(AriaRole.Button, new() { Name = "Cancel" }).ClickAsync();

        // The focused table's filter: people on any game, but not those who marked it "Not for me".
        await page.Keyboard.PressAsync("Escape");
        var third = BuildTablesPage.Card(page, c.Name);
        await third.EvaluateAsync("e => e.click()");
        await Assertions.Expect(tray.Filter(new() { HasText = priyaName })).ToContainTextAsync("marked \"Not for me\"");
        var only = page.GetByRole(AriaRole.Checkbox, new() { Name = $"Only those who picked Table 3, {c.Name}, or are on any game (not those who marked it \"Not for me\"). Tap a name to seat them there.", Exact = true });
        await only.CheckAsync();
        await Assertions.Expect(tray).ToHaveCountAsync(1);
        await Assertions.Expect(tray).ToContainTextAsync(oliveName);
        await only.UncheckAsync();

        // Seated there by the organiser all the same, their badge says so.
        await tray.Filter(new() { HasText = priyaName }).GetByRole(AriaRole.Button).ClickAsync();
        var seat = BuildTablesPage.Players(third).GetByRole(AriaRole.Listitem).Filter(new() { HasText = priyaName });
        await Assertions.Expect(seat.Locator(".bw-b")).ToHaveTextAsync("Not for me");
        await Assertions.Expect(seat).ToHaveAttributeAsync("title", new Regex($"^{priyaName}: marked Not for me for {Regex.Escape(c.Name)}"));
        await page.Keyboard.PressAsync("Escape");

        // Who wants this: the count is the votes; people on any game come last, and not where they marked it "Not for me".
        async Task<ILocator> WantsAsync(string game)
        {
            var card = BuildTablesPage.Card(page, game);
            await card.EvaluateAsync("e => { if (!e.classList.contains('focus')) e.click(); }");
            await card.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Who wants ") }).ClickAsync();
            return page.GetByRole(AriaRole.Dialog, new() { NameRegex = new Regex("^Who wants ") });
        }

        var wants = await WantsAsync(a.Name);
        await Assertions.Expect(BuildTablesPage.Card(page, a.Name).GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Who wants ") })).ToHaveTextAsync("Who wants this (2)");
        await Assertions.Expect(wants.Locator("[data-who-wants]")).ToHaveTextAsync("who (2) picked it 1st, 2nd or 3rd; 0 marked it OK. 2 people are on any game: they can fill a seat here, and add no points.");
        await Assertions.Expect(wants.Locator("button .bw-b")).ToHaveTextAsync(["1st", "1st", "any game", "any game"]);
        await BoardShots.BesideAsync(page, board, Frame, "BuildTables-who-wants");
        await wants.GetByRole(AriaRole.Button, new() { Name = $"Seat {oliveName} at {a.Name}" }).ClickAsync();
        seat = BuildTablesPage.Players(BuildTablesPage.Card(page, a.Name)).GetByRole(AriaRole.Listitem).Filter(new() { HasText = oliveName });
        await Assertions.Expect(seat.Locator(".bw-b")).ToHaveTextAsync("any game");
        await BoardShots.BesideAsync(page, board, Frame, "BuildTables-seated");
        wants = await WantsAsync(c.Name);
        await Assertions.Expect(wants.Locator("[data-who-wants]")).ToHaveTextAsync("who (1) picked it 1st, 2nd or 3rd; 0 marked it OK. 1 person is on any game: they can fill a seat here, and add no points.");
        await Assertions.Expect(wants).Not.ToContainTextAsync(priyaName);
        await wants.GetByRole(AriaRole.Button, new() { Name = "Cancel" }).ClickAsync();
        await MyPagesTests.NoSideScrollAsync(page);
        Assert.NotEqual(b.Name, c.Name);
    }

    /// <summary>
    /// FR-027 (BuildTables.dc.html): Build tables says how heavy someone on any game asked for, offers them a table of that weight
    /// or says none has room and names the closest, and lists the tables closest first.
    /// </summary>
    [Theory]
    [MemberData(nameof(Sizes))]
    public async Task Build_tables_offers_someone_on_any_game_the_weight_they_asked_for_or_the_closest(int width, int height)
    {
        var night = await NightAsync();
        // Azul is light (1.76), CATAN medium (2.29) and Codenames lighter still (1.27).
        List<string> names = ["Azul", "CATAN", "Codenames"];
        var games = names.Select(n => night.Games.Single(g => g.Name == n)).ToList();
        var offers = new List<Guid>();
        foreach (var g in games)
        {
            offers.Add((await OfferAsync(night, (await NameAsync()).Id, g.Id)).NominationId);
        }

        await VotingAsync(night);
        var people = new List<(PersonId Id, string Name)>();
        foreach (var heavy in new[] { PreferredComplexity.Light, PreferredComplexity.Medium, PreferredComplexity.Heavy })
        {
            var person = await NameAsync();
            people.Add(person);
            await RegisterAsync(night, person.Id);
            Assert.True(await UseAsync(async sp => (await sp.GetRequiredService<IRankOfferedGames>().CastAsync(night.Id, person.Id, [], [], [], person.Id, Channel.OpenLink, Ct, null, true, heavy)).IsSuccess));
        }

        await UseAsync(async sp =>
        {
            Assert.True((await sp.GetRequiredService<IControlPhases>().CloseAsync(night.Id, "Voting", night.Organiser, Ct)).IsSuccess);
            Assert.True((await sp.GetRequiredService<GameKnights.Seating.Contracts.IArrangeSeating>().SetGamesThatRunAsync(night.Id, offers, night.Organiser, Ct)).IsSuccess);
            return true;
        });

        var page = await (await app.Browser.NewContextAsync(new() { ViewportSize = new() { Width = width, Height = height } })).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + "/me");
        await page.GetByRole(AriaRole.Button, new() { Name = "Alex Organiser" }).ClickAsync();
        await Assertions.Expect(page.Locator("#main")).ToBeAttachedAsync();
        await page.GotoAsync($"{app.BaseUrl}/organiser/build-tables?night={night.Id.Value}");
        await Assertions.Expect(page.Locator("[data-live=true]").First).ToBeAttachedAsync();
        if (width < 768)
        {
            await page.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Not seated \\(") }).ClickAsync();
        }

        ILocator Of(int i) => BuildTablesPage.NotSeated(page).GetByRole(AriaRole.Listitem).Filter(new() { HasText = people[i].Name });
        await Assertions.Expect(Of(0)).ToContainTextAsync("Any light game. Best: Azul (light, has room)");
        await Assertions.Expect(Of(0)).ToHaveAttributeAsync("title", "Any Game (Light)");
        await Assertions.Expect(Of(1)).ToContainTextAsync("Any medium game. Best: CATAN (medium, has room)");
        await Assertions.Expect(Of(2)).ToContainTextAsync("Any heavy game. No heavy table has room. Closest: CATAN (medium, has room)");
        await BoardShots.BesideAsync(page, "seating/core/BuildTables.dc.html", b => b.Locator(".gk-frame.bt-any").Nth(width < 768 ? 0 : 1), "BuildTables-how-heavy");
        await MyPagesTests.NoSideScrollAsync(page);

        await Of(2).GetByRole(AriaRole.Button, new() { Name = "Other table…" }).ClickAsync();
        var seatAt = Dialog(page, $"Seat {people[2].Name} at…");
        await Assertions.Expect(seatAt.Locator("[data-group]")).ToHaveTextAsync(["Any heavy game: tables with room, closest first"]);
        var rows = seatAt.GetByRole(AriaRole.Button).Filter(new() { HasTextRegex = new Regex("^\\s*\\d+\\. ") });
        await Assertions.Expect(rows).ToContainTextAsync(["CATAN", "Azul", "Codenames"]);
        await Assertions.Expect(rows).ToContainTextAsync(["Has room · medium · 1/", "Has room · light · 1/", "Has room · light · 1/"]);
        await seatAt.GetByRole(AriaRole.Button, new() { Name = "Cancel" }).ClickAsync();

        await Of(2).GetByRole(AriaRole.Button, new() { Name = "Seat at CATAN", Exact = true }).ClickAsync();
        var seat = BuildTablesPage.Players(BuildTablesPage.Card(page, "CATAN")).GetByRole(AriaRole.Listitem).Filter(new() { HasText = people[2].Name });
        await Assertions.Expect(seat.Locator(".bw-b")).ToHaveTextAsync("any heavy game");
        await Assertions.Expect(seat).ToHaveAttributeAsync("title", new Regex("on any heavy game, no pick"));

        var azul = BuildTablesPage.Card(page, "Azul");
        await azul.EvaluateAsync("e => { if (!e.classList.contains('focus')) e.click(); }");
        await azul.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Who wants ") }).ClickAsync();
        var wants = page.GetByRole(AriaRole.Dialog, new() { NameRegex = new Regex("^Who wants ") });
        foreach (var ((_, name), badge) in people.Zip(["any light game", "any medium game", "any heavy game"]))
        {
            await Assertions.Expect(wants.GetByRole(AriaRole.Button).Filter(new() { HasText = name }).Locator(".bw-b")).ToHaveTextAsync(badge);
        }
    }

    /// <summary>
    /// The best table for someone on any game (BuildTables.dc.html, design request 22): the first with room that they didn't mark
    /// "Not for me", seated there in one tap; and the words of the focused table's filter, "Who wants this" and the empty tray.
    /// </summary>
    [Theory]
    [MemberData(nameof(Sizes))]
    public async Task Someone_on_any_game_is_offered_the_best_table_with_room_and_seated_there_in_one_tap(int width, int height)
    {
        const string board = "seating/core/BuildTables.dc.html";
        ILocator Frame(IPage b) => b.Locator(".gk-frame.bt-any").Nth(width < 768 ? 0 : 1);
        var night = await NightAsync();
        var (a, b, c) = (night.Games[0], night.Games[1], night.Games[2]);
        var hosts = new List<PersonId>();
        var offers = new List<Guid>();
        foreach (var g in new[] { a, b, c })
        {
            hosts.Add((await NameAsync()).Id);
            offers.Add((await OfferAsync(night, hosts[^1], g.Id)).NominationId);
        }

        await VotingAsync(night);
        var (olive, oliveName) = await NameAsync();
        var (rhea, rheaName) = await NameAsync();
        var (quinn, _) = await NameAsync();
        var (kim, kimName) = await NameAsync();
        foreach (var person in new[] { olive, rhea, quinn, kim })
        {
            await RegisterAsync(night, person);
        }

        await UseAsync(async sp =>
        {
            var rank = sp.GetRequiredService<IRankOfferedGames>();
            Assert.True((await rank.CastAsync(night.Id, olive, [], [], [c.Id], olive, Channel.OpenLink, Ct, null, true)).IsSuccess);
            Assert.True((await rank.CastAsync(night.Id, rhea, [], [], [a.Id, c.Id], rhea, Channel.OpenLink, Ct, null, true)).IsSuccess);
            Assert.True((await rank.CastAsync(night.Id, quinn, [a.Id], [], [], quinn, Channel.OpenLink, Ct)).IsSuccess);
            Assert.True((await rank.CastAsync(night.Id, kim, [], [a.Id], [], kim, Channel.OpenLink, Ct)).IsSuccess);
            // The third game's host picks the first instead, so nobody has picked the third.
            Assert.True((await rank.CastAsync(night.Id, hosts[2], [a.Id], [], [], hosts[2], Channel.OpenLink, Ct)).IsSuccess);
            Assert.True((await sp.GetRequiredService<IControlPhases>().CloseAsync(night.Id, "Voting", night.Organiser, Ct)).IsSuccess);
            var run = await sp.GetRequiredService<GameKnights.Seating.Contracts.IArrangeSeating>().SetGamesThatRunAsync(night.Id, offers, night.Organiser, Ct);
            Assert.True(run.IsSuccess, run.Refusal?.Message);
            return true;
        });

        var page = await (await app.Browser.NewContextAsync(new() { ViewportSize = new() { Width = width, Height = height } })).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + "/me");
        await page.GetByRole(AriaRole.Button, new() { Name = "Alex Organiser" }).ClickAsync();
        await Assertions.Expect(page.Locator("#main")).ToBeAttachedAsync();
        async Task LoadAsync()
        {
            await page.GotoAsync($"{app.BaseUrl}/organiser/build-tables?night={night.Id.Value}");
            await Assertions.Expect(page.Locator("[data-live=true]").First).ToBeAttachedAsync();
            if (width < 768)
            {
                await page.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Not seated \\(") }).ClickAsync();
            }
        }

        await LoadAsync();
        var tray = BuildTablesPage.NotSeated(page).GetByRole(AriaRole.Listitem);
        ILocator Of(string name) => tray.Filter(new() { HasText = name });

        // The first table with room; never one they marked "Not for me".
        await Assertions.Expect(Of(oliveName)).ToContainTextAsync($"Any game. Best: {a.Name} (has room)");
        await Assertions.Expect(Of(rheaName)).ToContainTextAsync($"Any game. Best: {b.Name} (has room)");
        await BoardShots.BesideAsync(page, board, Frame, "BuildTables-best");
        await MyPagesTests.NoSideScrollAsync(page);

        // "Who wants this": its count is the 1st, 2nd and 3rd choices alone; the OK mark and any game have their own words.
        async Task<ILocator> WantsAsync(string game)
        {
            var card = BuildTablesPage.Card(page, game);
            await card.EvaluateAsync("e => { if (!e.classList.contains('focus')) e.click(); }");
            await card.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Who wants ") }).ClickAsync();
            return page.GetByRole(AriaRole.Dialog, new() { NameRegex = new Regex("^Who wants ") });
        }

        var wants = await WantsAsync(a.Name);
        await Assertions.Expect(BuildTablesPage.Card(page, a.Name).GetByRole(AriaRole.Button, new() { Name = $"Who wants {a.Name} (3)", Exact = true })).ToHaveTextAsync("Who wants this (3)");
        await Assertions.Expect(wants.Locator("[data-who-wants]")).ToHaveTextAsync("who (3) picked it 1st, 2nd or 3rd; 1 marked it OK. 1 person is on any game: they can fill a seat here, and add no points.");
        await Assertions.Expect(wants).ToContainTextAsync(kimName);
        await wants.GetByRole(AriaRole.Button, new() { Name = "Cancel" }).ClickAsync();
        wants = await WantsAsync(c.Name);
        await Assertions.Expect(wants.Locator("[data-who-wants]")).ToHaveTextAsync("who (0) picked it 1st, 2nd or 3rd; 0 marked it OK.");
        await Assertions.Expect(wants).ToContainTextAsync("Nobody picked it.");
        await wants.GetByRole(AriaRole.Button, new() { Name = "Cancel" }).ClickAsync();

        // The filter names the focused table, and is there only while one is focused.
        var only = page.GetByRole(AriaRole.Checkbox, new() { NameRegex = new Regex("^Only those who ") });
        await page.GetByRole(AriaRole.Checkbox, new() { Name = $"Only those who picked Table 3, {c.Name}, or are on any game (not those who marked it \"Not for me\"). Tap a name to seat them there.", Exact = true }).CheckAsync();
        var trayPart = page.Locator("section.bw-tray");
        await Assertions.Expect(trayPart).ToContainTextAsync("Nobody not seated picked this game.");
        await BoardShots.BesideAsync(page, board, Frame, "BuildTables-filter");
        await only.UncheckAsync();
        await page.Keyboard.PressAsync("Escape");
        await Assertions.Expect(only).ToHaveCountAsync(0);

        // With a table focused, the whole row seats them at it, and says so (BuildTables.js trayHtml).
        await BuildTablesPage.Card(page, c.Name).EvaluateAsync("e => e.click()");
        await Assertions.Expect(only).ToHaveCountAsync(1);
        await Assertions.Expect(Of(oliveName).GetByRole(AriaRole.Button)).ToHaveTextAsync([$"{oliveName} Seat at {c.Name} · marked \"Not for me\""]);
        await BuildTablesPage.Card(page, b.Name).EvaluateAsync("e => e.click()");
        await Assertions.Expect(Of(rheaName).GetByRole(AriaRole.Button)).ToHaveTextAsync([$"{rheaName} Seat at {b.Name}"]);
        await BoardShots.BesideAsync(page, board, Frame, "BuildTables-focused");
        if (width < 768)
        {
            Assert.Equal("", await Of(rheaName).EvaluateAsync<string>("e => { const w = x => Math.round(x.getBoundingClientRect().width), b = e.querySelector('button'); return w(b) === w(e.parentElement) ? '' : `button ${w(b)}, row ${w(e)} ${getComputedStyle(e).display} ${getComputedStyle(b).flex} ${getComputedStyle(b).maxWidth}, list ${w(e.parentElement)}`; }"));
        }

        await MyPagesTests.NoSideScrollAsync(page);
        await Of(rheaName).GetByRole(AriaRole.Button).ClickAsync();
        await Assertions.Expect(BuildTablesPage.Players(BuildTablesPage.Card(page, b.Name))).ToContainTextAsync(rheaName);
        await page.Keyboard.PressAsync("Control+z");
        await Assertions.Expect(Of(rheaName)).ToHaveCountAsync(1);
        await page.Keyboard.PressAsync("Escape");
        await Assertions.Expect(only).ToHaveCountAsync(0);

        // One tap seats them there, and Undo takes it back as for any seat.
        await Of(oliveName).GetByRole(AriaRole.Button, new() { Name = $"Seat at {a.Name}", Exact = true }).ClickAsync();
        await Assertions.Expect(BuildTablesPage.Players(BuildTablesPage.Card(page, a.Name))).ToContainTextAsync(oliveName);
        await Assertions.Expect(Of(oliveName)).ToHaveCountAsync(0);

        // No room but at the game they marked: no best, no button, and "Other table…" still lists every table.
        Task<bool> SeatingAsync(Func<GameKnights.Seating.Contracts.IArrangeSeating, Task> change) => UseAsync(async sp =>
        {
            await change(sp.GetRequiredService<GameKnights.Seating.Contracts.IArrangeSeating>());
            return true;
        });
        await SeatingAsync(async s =>
        {
            var full = await s.OverrideTableAsync(night.Id, 2, hosts[1], 1, 1, night.Organiser, Ct);
            Assert.True(full.IsSuccess, full.Refusal?.Message);
        });
        await LoadAsync();
        await Assertions.Expect(Of(rheaName)).ToContainTextAsync("Any game. Best: no room anywhere");
        await Assertions.Expect(Of(rheaName).GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Seat at ") })).ToHaveCountAsync(0);
        await Of(rheaName).GetByRole(AriaRole.Button, new() { Name = "Other table…" }).ClickAsync();
        await Assertions.Expect(Dialog(page, $"Seat {rheaName} at…").GetByRole(AriaRole.Button).Filter(new() { HasTextRegex = new Regex("^\\s*\\d+\\. ") })).ToHaveCountAsync(3);
        await Dialog(page, $"Seat {rheaName} at…").GetByRole(AriaRole.Button, new() { Name = "Cancel" }).ClickAsync();

        // Everyone seated.
        await SeatingAsync(async s =>
        {
            foreach (var (person, table) in new[] { (rhea, 3), (quinn, 1), (kim, 1) })
            {
                var seated = await s.SeatAsync(night.Id, person, table, night.Organiser, Ct);
                Assert.True(seated.IsSuccess, seated.Refusal?.Message);
            }
        });
        await LoadAsync();
        await Assertions.Expect(trayPart).ToContainTextAsync("Everyone is seated.");

        // Games by points says how to see who picked a game.
        await (await BuildTablesPage.ToolAsync(page, "☰ Games by points")).ClickAsync();
        await Assertions.Expect(page.GetByText(width < 768 ? "Tap a game to see who picked it." : "Click a row to see who picked it.", new() { Exact = true })).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByText(width < 768 ? "Click a row to see who picked it." : "Tap a game to see who picked it.", new() { Exact = true })).ToBeHiddenAsync();
        // The cards are narrowest beside it: each person stays inside their card, and their name, star and badge stand apart.
        if (width >= 768)
        {
            Assert.Equal("", await page.EvaluateAsync<string>("""
                () => [...document.querySelectorAll('.bw-layout li.bw-chip')].flatMap(c => {
                    const card = c.closest('ul').getBoundingClientRect(), chip = c.getBoundingClientRect();
                    const text = e => { const r = document.createRange(); r.selectNodeContents(e); return r.getBoundingClientRect(); };
                    const parts = [...c.children].filter(e => e.textContent.trim()).map(text);
                    const over = parts.some((a, i) => parts.slice(i + 1).some(b => a.right > b.left + .5 && b.right > a.left + .5 && a.bottom > b.top + 3 && b.bottom > a.top + 3));
                    return chip.right > card.right + .5 || over ? [c.textContent.replace(/\s+/g, ' ').trim() + (over ? ' overlaps' : ' runs out of its card')] : [];
                }).join('; ')
                """));
        }

        await BoardShots.BesideAsync(page, board, Frame, "BuildTables-games");
        await MyPagesTests.NoSideScrollAsync(page);
    }
}
