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
        var limit = (await sp.GetRequiredService<IGameNightQueries>().GetAsync(night.Id, Ct))!.Registered;
        Assert.True((await sp.GetRequiredService<IScheduleNights>().ChangeAsync(night.Id, new NightChange(Capacity: limit), night.Organiser, Ct)).IsSuccess);
        var wait = await sp.GetRequiredService<IRegister>().WaitForPlaceAsync(night.Id, waiting, night.Organiser, Channel.Proxy, Ct);
        Assert.True(wait.IsSuccess, wait.Refusal?.Message);
        return true;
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
        var popup = Dialog(page, "Game 2");
        await Assertions.Expect(popup.GetByRole(AriaRole.Heading, new() { Level = 3 })).ToHaveTextAsync(["Chosen", "Choose another", "Find a game"]);
        await Assertions.Expect(popup.Locator(".np-game")).ToHaveCountAsync(1);
        await Assertions.Expect(popup.Locator(".np-game")).ToContainTextAsync(b.Name);
        await Assertions.Expect(popup.Locator(".np-game")).ToContainTextAsync("Host " + name);
        await Assertions.Expect(popup.GetByText("You host 3 of 3")).ToHaveCountAsync(0);

        // A game already offered is refused, and Game 2 stays as it was.
        await SearchAsync(popup, a.Name);
        await popup.GetByRole(AriaRole.Button, new() { Name = "Nominate " + a.Name, Exact = true }).ClickAsync();
        await Assertions.Expect(popup.GetByRole(AriaRole.Alert)).ToBeVisibleAsync();
        await ShowsAsync(card, a.Name, b.Name, c.Name);

        // Another game replaces it, there.
        await SearchAsync(popup, "Carcassonne");
        await popup.GetByRole(AriaRole.Button, new() { Name = "Nominate Carcassonne", Exact = true }).ClickAsync();
        await Assertions.Expect(popup.Locator(".np-game")).ToContainTextAsync("Carcassonne");
        await CloseAsync(popup);
        await ShowsAsync(card, a.Name, "Carcassonne", c.Name);
        await Assertions.Expect(card.GetByText("Saved", new() { Exact = true })).ToBeVisibleAsync();

        // Clearing Game 1 withdraws it and leaves Games 2 and 3 where they are, for everyone, after a reload.
        await Cell(card, "Game 1").ClickAsync();
        popup = Dialog(page, "Game 1");
        await popup.GetByRole(AriaRole.Button, new() { Name = "Clear", Exact = true }).ClickAsync();
        await Assertions.Expect(popup).ToContainTextAsync("Nothing chosen yet.");
        await CloseAsync(popup);
        await GoAsync(page, night);
        await ShowsAsync(card, FindAGame, "Carcassonne", c.Name);
        var other = await OpenAsync(night, width, height, null);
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
        var popup = Dialog(page, "Host games");
        await Assertions.Expect(popup.GetByRole(AriaRole.Heading, new() { Level = 3 })).ToHaveTextAsync(["Find a game"]);
        await Assertions.Expect(popup.GetByText("You haven't nominated anything yet.")).ToHaveCountAsync(0);
        await SearchAsync(popup, "Carcassonne");
        await popup.GetByRole(AriaRole.Button, new() { Name = "Nominate Carcassonne", Exact = true }).ClickAsync();
        await Assertions.Expect(Dialog(page, "Game 1").Locator(".np-game")).ToContainTextAsync("Carcassonne");
        await CloseAsync(Dialog(page, "Game 1"));
        await ShowsAsync(HostCard(page, name), "Carcassonne", FindAGame, FindAGame);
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
        var popup = Dialog(page, "Your 2nd choice");
        // First in the list, in every Choice cell, with the words the board gives it.
        var first = popup.Locator(".np-cols .np-game").First;
        await Assertions.Expect(first.Locator("strong")).ToHaveTextAsync(AnyGame);
        await Assertions.Expect(first).ToContainTextAsync("Seat me anywhere. This replaces all your picks.");
        await first.GetByRole(AriaRole.Button, new() { Name = "Choose " + AnyGame }).ClickAsync();
        await Assertions.Expect(first.GetByRole(AriaRole.Button, new() { Name = "Your 1st" })).ToBeDisabledAsync();
        await CloseAsync(popup);

        // It shows as the 1st Choice, with every other cell empty, on everyone's sheet.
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
        popup = Dialog(page, "Your 3rd choice");
        await popup.GetByRole(AriaRole.Button, new() { Name = $"Choose {night.Games[1].Name} as your 3rd choice" }).ClickAsync();
        await Assertions.Expect(popup.GetByRole(AriaRole.Button, new() { Name = "3rd ✓" })).ToBeVisibleAsync();
        await CloseAsync(popup);
        await GoAsync(page, night);
        await ShowsAsync(card, Choose, Choose, night.Games[1].Name);

        // Chosen again, Clear in the 1st takes it back.
        await Cell(card, "1st Choice").ClickAsync();
        popup = Dialog(page, "Your 1st choice");
        await popup.GetByRole(AriaRole.Button, new() { Name = "Choose " + AnyGame }).ClickAsync();
        await Assertions.Expect(popup.GetByRole(AriaRole.Button, new() { Name = "1st ✓" })).ToBeVisibleAsync();
        await popup.GetByRole(AriaRole.Button, new() { Name = "Clear", Exact = true }).ClickAsync();
        await Assertions.Expect(popup).ToContainTextAsync("Nothing chosen yet.");
        Assert.False((await BallotAsync(night, me))!.AnyGame);
        await popup.GetByRole(AriaRole.Button, new() { Name = "Choose " + AnyGame }).ClickAsync();
        await Assertions.Expect(popup.GetByRole(AriaRole.Button, new() { Name = "1st ✓" })).ToBeVisibleAsync();
        await CloseAsync(popup);

        // Withdrawing from the night clears it: coming back starts with nothing chosen.
        await Cell(card, "Participant").ClickAsync();
        await Dialog(page, "Can't come?").GetByRole(AriaRole.Button, new() { Name = "Withdraw from this night" }).ClickAsync();
        await Assertions.Expect(card).ToHaveCountAsync(0);
        await DispatchAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "+ Attending this week" }).ClickAsync();
        await ShowsAsync(card, Choose, Choose, Choose);
    }

    [Theory]
    [MemberData(nameof(Sizes))]
    public async Task Your_own_name_withdraws_you_and_the_sheet_stays_open(int width, int height)
    {
        var night = await NightAsync();
        await OfferAsync(night, night.Organiser, night.Games[0].Id);
        await VotingAsync(night);
        var (me, name) = await NameAsync();
        await RegisterAsync(night, me);
        var page = await OpenAsync(night, width, height, me);
        var card = page.Locator("[data-mine=true]");
        await Cell(card, "Participant").ClickAsync();
        var popup = Dialog(page, "Can't come?");
        await Assertions.Expect(popup).ToContainTextAsync($"You're coming to {night.Date:dddd d MMMM}.");
        await Assertions.Expect(popup).ToContainTextAsync("Your picks are removed with you. You can say you're coming again while the night is open.");
        // Nothing goes until it is pressed.
        await CloseAsync(popup);
        await Assertions.Expect(card).ToContainTextAsync(name);

        await Cell(card, "Participant").ClickAsync();
        await popup.GetByRole(AriaRole.Button, new() { Name = "Withdraw from this night" }).ClickAsync();
        await Assertions.Expect(popup).ToHaveCountAsync(0);
        await Assertions.Expect(card).ToHaveCountAsync(0);
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "+ Attending this week" })).ToBeVisibleAsync();
        Assert.DoesNotContain(await UseAsync(sp => sp.GetRequiredService<IGameNightQueries>().GetRegistrationsAsync(night.Id, Ct)), r => r.PersonId == me);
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
        var popup = Dialog(page, "Can't come?");
        await Assertions.Expect(popup).ToContainTextAsync($"You're 1st on the Reserves List for {night.Date:dddd d MMMM}.");
        await Assertions.Expect(popup).ToContainTextAsync("You can join it again while the night is open.");
        await popup.GetByRole(AriaRole.Button, new() { Name = "Leave the Reserves List" }).ClickAsync();
        await Assertions.Expect(popup).ToHaveCountAsync(0);
        await Assertions.Expect(list).Not.ToContainTextAsync(name);
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "+ Join the reserves" })).ToBeVisibleAsync();
        Assert.Empty(await UseAsync(sp => sp.GetRequiredService<IGameNightQueries>().GetWaitingListAsync(night.Id, Ct)));
    }

    [Theory]
    [MemberData(nameof(Sizes))]
    public async Task A_host_is_told_to_withdraw_their_games_first(int width, int height)
    {
        var night = await NightAsync();
        var (me, _) = await NameAsync();
        await OfferAsync(night, me, night.Games[0].Id);
        var page = await OpenAsync(night, width, height, me);
        await Cell(page.Locator("[data-mine=true]"), "Participant").ClickAsync();
        var popup = Dialog(page, "Can't come?");
        await Assertions.Expect(popup).ToContainTextAsync("You're hosting on this night. Withdraw your games first, or ask an organiser.");
        await Assertions.Expect(popup.GetByRole(AriaRole.Button)).ToHaveTextAsync(["Close"]);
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
        var popup = Dialog(page, "Your 1st choice");
        await popup.GetByRole(AriaRole.Button, new() { Name = "Clear", Exact = true }).ClickAsync();
        await Assertions.Expect(popup).ToContainTextAsync("Nothing chosen yet.");
        await CloseAsync(popup);
        await ShowsAsync(card, Choose, a.Name, c.Name);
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

            await GoAsync(page, night, "guided");
            if (width < 768)
            {
                await page.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Games offered") }).ClickAsync();
            }

            await HasTutorialAsync(page.Locator(".np-games .np-game"));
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
}