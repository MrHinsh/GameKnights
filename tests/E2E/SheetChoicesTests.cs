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
/// Sheet view's choices (#113): each stays in the cell it was made in, as on the club's sheet. A 3rd choice alone is the
/// 3rd, clearing the 1st leaves the 2nd and 3rd where they are, and a game its host withdrew leaves its own cell empty. It
/// holds after a reload, on everyone else's sheet, and when "Also happy to play" is ticked.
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
        // The popup greys the other choices by their own places.
        await Assertions.Expect(first.Locator(".np-game").Filter(new() { HasText = b })).ToContainTextAsync("Your 2nd");
        await Assertions.Expect(first.Locator(".np-game").Filter(new() { HasText = c })).ToContainTextAsync("Your 3rd");
        await first.GetByRole(AriaRole.Button, new() { Name = "Close" }).ClickAsync();
        await ReloadAsync(page);
        await ShowsAsync(page, night, Empty, b, c, d);
        await ReloadAsync(other);
        await ShowsAsync(other, night, "", b, c, d);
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
    }
}
