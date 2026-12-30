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
/// Join the reserves on a full night (#113, User Story 4): with no limit there is no Reserves List;
/// on a full night "+ Join the reserves" (Join name first for a visitor) puts you on the list, and when a place frees
/// up the first reserve is coming at once.
/// </summary>
[Collection(AppCollection.Name)]
public class ReservesJourneyTests(RunningApp app)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private GameNightId Night => new(Guid.Parse(app.NightPath.Split('/')[^1]));

    private async Task<T> UseAsync<T>(Func<IServiceProvider, Task<T>> use)
    {
        using var scope = app.Services.CreateScope();
        return await use(scope.ServiceProvider);
    }

    private Task<PersonId> OrganiserAsync() => UseAsync(async sp => (await sp.GetRequiredService<IMembershipQueries>().GetOrganisersAsync(Ct))[0]);

    private async Task SetLimitAsync(int limit) => await UseAsync(async sp =>
    {
        var changed = await sp.GetRequiredService<IScheduleNights>().ChangeAsync(Night, new NightChange(Capacity: limit), await OrganiserAsync(), Ct);
        Assert.True(changed.IsSuccess, changed.Refusal?.Message);
        return true;
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_night_with_no_limit_shows_no_reserves(bool phone)
    {
        var page = await (await app.Browser.NewContextAsync(MyPagesTests.Size(phone))).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + app.NightPath + "?view=whole-night");
        await Assertions.Expect(page.Locator("[data-sheet]")).ToBeVisibleAsync();

        await Assertions.Expect(page.Locator("[data-reserves]")).ToHaveCountAsync(0);
        Assert.Equal(0, await page.GetByRole(AriaRole.Button, new() { Name = "+ Join the reserves" }).CountAsync());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_visitor_joins_the_reserves_on_a_full_night_and_gets_the_place_that_frees_up(bool phone)
    {
        var organiser = await OrganiserAsync();
        var filler = await UseAsync(async sp =>
        {
            var person = (await sp.GetRequiredService<IAddNameOnlyMember>().AddAsync($"Filler {Guid.NewGuid():N}"[..14], null, Channel.OpenLink, Ct)).Value!;
            Assert.True((await sp.GetRequiredService<IRegister>().RegisterAsync(Night, person.Id, organiser, Channel.Proxy, Ct)).IsSuccess);
            return person.Id;
        });
        var name = phone ? "Rory Reserve" : "Robin Reserve";
        try
        {
            await SetLimitAsync(await UseAsync(async sp => (await sp.GetRequiredService<IGameNightQueries>().GetRegistrationsAsync(Night, Ct)).Count));

            var page = await (await app.Browser.NewContextAsync(MyPagesTests.Size(phone))).NewPageAsync();
            await page.GotoAsync(app.BaseUrl + app.NightPath + "?view=whole-night");
            await Assertions.Expect(page.Locator("[data-live=true]").First).ToBeAttachedAsync();
            await Assertions.Expect(page.Locator("[data-reserves]")).ToBeVisibleAsync();
            Assert.Equal(0, await page.GetByRole(AriaRole.Button, new() { Name = "+ Attending this week" }).CountAsync());

            await page.GetByRole(AriaRole.Button, new() { Name = "+ Join the reserves" }).ClickAsync();
            var join = page.GetByRole(AriaRole.Dialog, new() { Name = "Join name" });
            await JoinStep.NewAsync(join, name);

            await Assertions.Expect(page.Locator("[data-reserves]")).ToContainTextAsync("Reserve 1:" + name);
            await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "+ Join the reserves" })).ToHaveCountAsync(0);

            // A place frees up: the first reserve is coming at once.
            await UseAsync(async sp => (await sp.GetRequiredService<IRegister>().WithdrawAsync(Night, filler, organiser, Channel.Proxy, Ct)).IsSuccess);
            var coming = await UseAsync(async sp =>
            {
                var people = sp.GetRequiredService<IPeopleQueries>();
                var ids = (await sp.GetRequiredService<IGameNightQueries>().GetRegistrationsAsync(Night, Ct)).Select(r => r.PersonId).ToList();
                return (await people.GetManyAsync(ids, Ct)).Values.Select(p => p.DisplayName).ToList();
            });
            Assert.Contains(name, coming);
            Assert.Empty(await UseAsync(sp => sp.GetRequiredService<IGameNightQueries>().GetWaitingListAsync(Night, Ct)));

            await page.ReloadAsync();
            await Assertions.Expect(page.Locator("[data-sheet]")).ToContainTextAsync(name);
        }
        finally
        {
            // Back as it was: no limit, and the reserve who got the place withdrawn.
            await SetLimitAsync(0);
            await UseAsync(async sp =>
            {
                var people = sp.GetRequiredService<IPeopleQueries>();
                foreach (var r in await sp.GetRequiredService<IGameNightQueries>().GetRegistrationsAsync(Night, Ct))
                {
                    if ((await people.GetAsync(r.PersonId, Ct))?.DisplayName == name)
                    {
                        await sp.GetRequiredService<IRegister>().WithdrawAsync(Night, r.PersonId, organiser, Channel.Proxy, Ct);
                    }
                }

                return true;
            });
        }
    }

    /// <summary>
    /// FR-008: once voting has closed a freed place is kept for the reserves. While anyone is on the list it stays on
    /// show and "+ Join the reserves" replaces "I'm coming" and "+ Attending this week" on Sheet view, the Night page and
    /// Nights; once the list is empty, "I'm coming" is back.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task After_voting_closes_a_freed_place_is_kept_for_the_reserves_until_the_list_is_empty(bool phone)
    {
        var organiser = await OrganiserAsync();
        var (filler, reserve) = await UseAsync(async sp =>
        {
            var add = sp.GetRequiredService<IAddNameOnlyMember>();
            var f = (await add.AddAsync($"Filler {Guid.NewGuid():N}"[..14], null, Channel.OpenLink, Ct)).Value!.Id;
            var r = (await add.AddAsync($"Kept {Guid.NewGuid():N}"[..12], null, Channel.OpenLink, Ct)).Value!.Id;
            Assert.True((await sp.GetRequiredService<IRegister>().RegisterAsync(Night, f, organiser, Channel.Proxy, Ct)).IsSuccess);
            return (f, r);
        });
        try
        {
            await SetLimitAsync(await UseAsync(async sp => (await sp.GetRequiredService<IGameNightQueries>().GetRegistrationsAsync(Night, Ct)).Count));
            await UseAsync(async sp => (await sp.GetRequiredService<IRegister>().WaitForPlaceAsync(Night, reserve, organiser, Channel.Proxy, Ct)).IsSuccess);
            await UseAsync(async sp => (await sp.GetRequiredService<GameKnights.Selection.Contracts.IControlPhases>().CloseAsync(Night, "Voting", organiser, Ct)).IsSuccess);
            await UseAsync(async sp => (await sp.GetRequiredService<IRegister>().WithdrawAsync(Night, filler, organiser, Channel.Proxy, Ct)).IsSuccess);
            Assert.Single(await UseAsync(sp => sp.GetRequiredService<IGameNightQueries>().GetWaitingListAsync(Night, Ct)));

            var page = await (await app.Browser.NewContextAsync(MyPagesTests.Size(phone))).NewPageAsync();

            await page.GotoAsync(app.BaseUrl + app.NightPath + "?view=whole-night");
            await Assertions.Expect(page.Locator("[data-sheet-live=true]")).ToBeAttachedAsync();
            await Assertions.Expect(page.Locator("[data-reserves]")).ToBeVisibleAsync();
            await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "+ Join the reserves" })).ToBeVisibleAsync();
            await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "+ Attending this week" })).ToHaveCountAsync(0);

            await page.GotoAsync(app.BaseUrl + app.NightPath + "?view=guided");
            await Assertions.Expect(page.Locator("[data-live=true]").First).ToBeAttachedAsync();
            await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "+ Join the reserves" })).ToBeVisibleAsync();
            await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "I'm coming", Exact = true })).ToHaveCountAsync(0);

            await page.GotoAsync(app.BaseUrl + app.ClubLinkPath);
            var card = page.Locator("article").Filter(new() { Has = page.Locator($"a[href$='{Night.Value}']") }).First;
            await Assertions.Expect(card.GetByRole(AriaRole.Button, new() { NameRegex = new System.Text.RegularExpressions.Regex("^\\+ Join the reserves") })).ToBeVisibleAsync();
            await Assertions.Expect(card.GetByRole(AriaRole.Button, new() { NameRegex = new System.Text.RegularExpressions.Regex("^I'm coming") })).ToHaveCountAsync(0);

            // The list empties: anyone may take the free place.
            await UseAsync(async sp => (await sp.GetRequiredService<IRegister>().WithdrawAsync(Night, reserve, organiser, Channel.Proxy, Ct)).IsSuccess);
            await page.GotoAsync(app.BaseUrl + app.NightPath + "?view=guided");
            await Assertions.Expect(page.Locator("[data-live=true]").First).ToBeAttachedAsync();
            await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "I'm coming", Exact = true })).ToBeVisibleAsync();
            await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "+ Join the reserves" })).ToHaveCountAsync(0);
        }
        finally
        {
            await UseAsync(async sp => await sp.GetRequiredService<IRegister>().WithdrawAsync(Night, reserve, organiser, Channel.Proxy, Ct));
            await UseAsync(async sp => await sp.GetRequiredService<GameKnights.Selection.Contracts.IControlPhases>().ReopenAsync(Night, "Voting", null, organiser, Ct));
            await SetLimitAsync(0);
        }
    }

    /// <summary>
    /// A name-only reserve's open Night page goes on knowing them when someone else's change makes it read the night again:
    /// they are still told they are on the list, with "Leave the Reserves List", and never asked to join it.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_reserve_with_no_account_is_still_on_the_list_after_a_live_update(bool phone)
    {
        var organiser = await OrganiserAsync();
        var other = $"Extra {Guid.NewGuid():N}"[..14];
        var (reserve, extra) = await UseAsync(async sp =>
        {
            var add = sp.GetRequiredService<IAddNameOnlyMember>();
            return ((await add.AddAsync($"Stays {Guid.NewGuid():N}"[..14], null, Channel.OpenLink, Ct)).Value!.Id, (await add.AddAsync(other, null, Channel.OpenLink, Ct)).Value!.Id);
        });
        try
        {
            await SetLimitAsync(await UseAsync(async sp => (await sp.GetRequiredService<IGameNightQueries>().GetRegistrationsAsync(Night, Ct)).Count));
            Assert.True(await UseAsync(async sp => (await sp.GetRequiredService<IRegister>().WaitForPlaceAsync(Night, reserve, organiser, Channel.Proxy, Ct)).IsSuccess));
            await UseAsync(sp => sp.GetRequiredService<GameKnights.Workers.Dispatch.OutboxDispatcher>().DispatchPendingAsync(Ct));

            var page = await (await app.Browser.NewContextAsync(MyPagesTests.Size(phone))).NewPageAsync();
            await page.GotoAsync($"{app.BaseUrl}/attend/remember?link={Uri.EscapeDataString(app.ClubLinkPath[3..])}&person={reserve.Value}");
            await page.GotoAsync(app.BaseUrl + app.NightPath + "?view=guided");
            await Assertions.Expect(page.Locator("[data-live=true]").First).ToBeAttachedAsync();
            await Assertions.Expect(page.Locator("[data-reserve]")).ToBeVisibleAsync();

            // An organiser signs someone else up: the page reads the night again and shows them.
            Assert.True(await UseAsync(async sp => (await sp.GetRequiredService<IRegister>().RegisterAsync(Night, extra, organiser, Channel.Proxy, Ct)).IsSuccess));
            await Assertions.Expect(page.GetByText(other).First).ToBeAttachedAsync();

            await Assertions.Expect(page.Locator("[data-reserve]")).ToBeVisibleAsync();
            await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Leave the Reserves List" })).ToBeVisibleAsync();
            await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "+ Join the reserves" })).ToHaveCountAsync(0);
        }
        finally
        {
            await UseAsync(async sp => await sp.GetRequiredService<IRegister>().WithdrawAsync(Night, reserve, organiser, Channel.Proxy, Ct));
            await UseAsync(async sp => await sp.GetRequiredService<IRegister>().WithdrawAsync(Night, extra, organiser, Channel.Proxy, Ct));
            await SetLimitAsync(0);
        }
    }

    /// <summary>
    /// "+ Join the reserves" opens Join name everywhere (shell.js reservesButton): on Nights too, a browser with no name gives it
    /// there and is on the list at once. Someone already on it who names themself is shown it, not refused.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_visitor_joins_the_reserves_from_Nights_by_giving_their_name_there(bool phone)
    {
        var organiser = await OrganiserAsync();
        var name = $"Nights {Guid.NewGuid():N}"[..14];
        try
        {
            await SetLimitAsync(Math.Max(1, await UseAsync(async sp => (await sp.GetRequiredService<IGameNightQueries>().GetRegistrationsAsync(Night, Ct)).Count)));
            foreach (var again in new[] { false, true })
            {
                var page = await (await app.Browser.NewContextAsync(MyPagesTests.Size(phone))).NewPageAsync();
                await page.GotoAsync(app.BaseUrl + app.ClubLinkPath);
                await Assertions.Expect(page.Locator("[data-live=true]").First).ToBeAttachedAsync();
                var card = page.Locator("article").Filter(new() { Has = page.Locator($"a[href$='{Night.Value}']") }).First;
                await card.GetByRole(AriaRole.Button, new() { NameRegex = new System.Text.RegularExpressions.Regex("^\\+ Join the reserves") }).ClickAsync();
                var join = page.GetByRole(AriaRole.Dialog, new() { Name = "Join name" });
                await (again ? JoinStep.PickAsync(join, name, name) : JoinStep.NewAsync(join, name));

                await Assertions.Expect(join).ToBeHiddenAsync();
                await Assertions.Expect(card.Locator("[data-reserve]")).ToHaveTextAsync("You're on the Reserves List");
                await Assertions.Expect(page.GetByRole(AriaRole.Alert)).ToHaveCountAsync(0);
            }

            Assert.Single(await UseAsync(sp => sp.GetRequiredService<IGameNightQueries>().GetWaitingListAsync(Night, Ct)));
        }
        finally
        {
            foreach (var r in await UseAsync(sp => sp.GetRequiredService<IGameNightQueries>().GetWaitingListAsync(Night, Ct)))
            {
                await UseAsync(async sp => await sp.GetRequiredService<IRegister>().WithdrawAsync(Night, r.PersonId, organiser, Channel.Proxy, Ct));
            }

            await SetLimitAsync(0);
        }
    }

    [Fact]
    public async Task A_signed_in_member_joins_the_reserves_from_the_Night_page()
    {
        var organiser = await OrganiserAsync();
        var page = await (await app.Browser.NewContextAsync(MyPagesTests.Size(false))).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + "/me");
        await page.GetByRole(AriaRole.Button, new() { Name = "Dana Player" }).ClickAsync();
        await Assertions.Expect(page.Locator("[data-live=true]").First).ToBeAttachedAsync();
        await ClaimStep.AnswerNoneAsync(page, app.BaseUrl);
        var dana = await UseAsync(async sp => (await sp.GetRequiredService<IPeopleQueries>().GetAccountsAsync(Ct)).Single(p => p.DisplayName == "Dana Player").Id);
        var wasComing = await UseAsync(async sp => (await sp.GetRequiredService<IGameNightQueries>().GetRegistrationsAsync(Night, Ct)).Any(r => r.PersonId == dana));
        if (wasComing)
        {
            await UseAsync(async sp => (await sp.GetRequiredService<IRegister>().WithdrawAsync(Night, dana, organiser, Channel.Proxy, Ct)).IsSuccess);
        }

        try
        {
            await SetLimitAsync(Math.Max(1, await UseAsync(async sp => (await sp.GetRequiredService<IGameNightQueries>().GetRegistrationsAsync(Night, Ct)).Count)));
            await page.GotoAsync(app.BaseUrl + app.NightPath + "?view=guided");
            await Assertions.Expect(page.Locator("[data-live=true]").First).ToBeAttachedAsync();
            await page.GetByRole(AriaRole.Button, new() { Name = "+ Join the reserves" }).ClickAsync();

            await Assertions.Expect(page.Locator("[data-reserve]")).ToContainTextAsync("You're on the Reserves List");
            Assert.Contains(await UseAsync(sp => sp.GetRequiredService<IGameNightQueries>().GetWaitingListAsync(Night, Ct)), r => r.PersonId == dana);

            // Nights says so too, with no way to leave there (no approved board draws one): Dana leaves on the Night page.
            await page.GotoAsync(app.BaseUrl + app.ClubLinkPath);
            await Assertions.Expect(page.Locator("[data-live=true]").First).ToBeAttachedAsync();
            var card = page.Locator("article").Filter(new() { Has = page.Locator($"a[href$='{Night.Value}']") }).First;
            await Assertions.Expect(card.Locator("[data-reserve]")).ToContainTextAsync("You're on the Reserves List");
            await Assertions.Expect(card.GetByRole(AriaRole.Button, new() { NameRegex = new System.Text.RegularExpressions.Regex("^Leave the Reserves List") })).ToHaveCountAsync(0);
            await page.GotoAsync(app.BaseUrl + app.NightPath + "?view=guided");
            await Assertions.Expect(page.Locator("[data-live=true]").First).ToBeAttachedAsync();
            await page.GetByRole(AriaRole.Button, new() { Name = "Leave the Reserves List" }).ClickAsync();
            await page.GetByRole(AriaRole.Dialog, new() { Name = "Can't come?" }).GetByRole(AriaRole.Button, new() { Name = "Leave the Reserves List" }).ClickAsync();
            await Assertions.Expect(page.Locator("[data-reserve]")).ToHaveCountAsync(0);
            Assert.DoesNotContain(await UseAsync(sp => sp.GetRequiredService<IGameNightQueries>().GetWaitingListAsync(Night, Ct)), r => r.PersonId == dana);
        }
        finally
        {
            await UseAsync(async sp => await sp.GetRequiredService<IRegister>().WithdrawAsync(Night, dana, organiser, Channel.Proxy, Ct));
            await SetLimitAsync(0);
            if (wasComing)
            {
                await UseAsync(async sp => (await sp.GetRequiredService<IRegister>().RegisterAsync(Night, dana, organiser, Channel.Proxy, Ct)).IsSuccess);
            }
        }
    }
}

/// <summary>
/// The Reserves List on nights of their own (#113, quickstart S10 and S11), on a phone and a desktop: a host can't withdraw
/// themselves but an organiser can withdraw them, and a raised limit or a date put back gives the free places in order, while
/// the host call or voting is open and not before.
/// </summary>
[Collection(OwnNightsAppCollection.Name)]
public class ReservesOwnNightTests(RunningApp app)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static int _nights;

    private sealed record Named(PersonId Id, string Name);

    private async Task<T> UseAsync<T>(Func<IServiceProvider, Task<T>> use)
    {
        using var scope = app.Services.CreateScope();
        return await use(scope.ServiceProvider);
    }

    private Task<int> DeliverAsync() => UseAsync(sp => sp.GetRequiredService<OutboxDispatcher>().DispatchPendingAsync(Ct));

    private Task<PersonId> OrganiserAsync() => UseAsync(async sp => (await sp.GetRequiredService<IMembershipQueries>().GetOrganisersAsync(Ct))[0]);

    private Task<Named> NameAsync(string like) => UseAsync(async sp =>
    {
        var name = like + Guid.NewGuid().ToString("N")[..6];
        return new Named((await sp.GetRequiredService<IAddNameOnlyMember>().AddAsync(name, null, Channel.OpenLink, Ct)).Value!.Id, name);
    });

    private static DateOnly NextDate() => DateOnly.FromDateTime(DateTime.UtcNow).AddDays(450 + (10 * Interlocked.Increment(ref _nights)));

    /// <summary>The night's phases are set up, so its host call is open.</summary>
    private async Task HostCallOpenAsync(GameNightId night)
    {
        for (var i = 0; i < 50 && (await UseAsync(sp => sp.GetRequiredService<ISelectionQueries>().GetPhasesAsync(night, Ct))).Count == 0; i++)
        {
            await DeliverAsync();
            await Task.Delay(100, Ct);
        }
    }

    private async Task<GameNightId> NightAsync(int? limit)
    {
        var organiser = await OrganiserAsync();
        var night = await UseAsync(async sp => (await sp.GetRequiredService<IScheduleNights>().CreateOneOffAsync(
            new OneOffNightRequest(NextDate(), new TimeOnly(19, 0), null, "Reserves", null, limit), organiser, Ct)).Value!.Id);
        await HostCallOpenAsync(night);
        return night;
    }

    private async Task ComingAsync(GameNightId night, Named person)
    {
        var organiser = await OrganiserAsync();
        Assert.True((await UseAsync(sp => sp.GetRequiredService<IRegister>().RegisterAsync(night, person.Id, organiser, Channel.Proxy, Ct))).IsSuccess);
    }

    private async Task WaitingAsync(GameNightId night, Named person)
    {
        var organiser = await OrganiserAsync();
        Assert.True((await UseAsync(sp => sp.GetRequiredService<IRegister>().WaitForPlaceAsync(night, person.Id, organiser, Channel.Proxy, Ct))).IsSuccess);
    }

    private async Task<IPage> NewPageAsync(bool phone) => await (await app.Browser.NewContextAsync(MyPagesTests.Size(phone))).NewPageAsync();

    /// <summary>The night's Sheet view, as this person, or as someone the app does not know.</summary>
    private async Task<IPage> SheetAsync(GameNightId night, bool phone, Named? who)
    {
        var page = await NewPageAsync(phone);
        if (who is not null)
        {
            await page.GotoAsync($"{app.BaseUrl}/attend/remember?link={Uri.EscapeDataString(app.ClubLinkPath[3..])}&person={who.Id.Value}&returnUrl=%2F");
        }

        await page.GotoAsync($"{app.BaseUrl}{app.ClubLinkPath}/nights/{night.Value}?view=whole-night");
        await Assertions.Expect(page.Locator("[data-sheet-live=true]")).ToBeAttachedAsync();
        return page;
    }

    private async Task<IPage> OrganiserPageAsync(bool phone)
    {
        var page = await NewPageAsync(phone);
        await page.GotoAsync(app.BaseUrl + "/me");
        await page.GetByRole(AriaRole.Button, new() { Name = "Alex Organiser" }).ClickAsync();
        await Assertions.Expect(page.Locator("[data-live=true]").First).ToBeAttachedAsync();
        return page;
    }

    /// <summary>What the organiser does over HTTP, with everything it sets off done before Sheet view is read again.</summary>
    private async Task DoAsync(IPage organiser, string method, string path, object? body = null)
    {
        var answer = await organiser.APIRequest.FetchAsync(app.BaseUrl + path, new() { Method = method, DataObject = body });
        Assert.True(answer.Ok, $"{method} {path}: {answer.Status} {await answer.TextAsync()}");
        await DeliverAsync();
    }

    private Task PhaseAsync(IPage organiser, GameNightId night, string kind, string action) =>
        DoAsync(organiser, "POST", $"/api/game-nights/{night.Value}/phases/{kind}/{action}", new { });

    private Task LimitAsync(IPage organiser, GameNightId night, int limit) =>
        DoAsync(organiser, "PUT", $"/api/game-nights/{night.Value}/settings", new { capacity = limit });

    /// <summary>Everyone's Sheet view, read again: who is coming, and who is on the Reserves List in order (null when it does not show).</summary>
    private static async Task ShowsAsync(IPage page, Named[] coming, Named[]? reserves)
    {
        await page.ReloadAsync();
        await Assertions.Expect(page.Locator("[data-sheet-live=true]")).ToBeAttachedAsync();
        await Assertions.Expect(page.Locator("[data-card=participant] .sv-t span:last-child")).ToHaveTextAsync(coming.Select(c => c.Name));
        if (reserves is null)
        {
            await Assertions.Expect(page.Locator("[data-reserves]")).ToHaveCountAsync(0);
            return;
        }

        var rows = page.Locator("[data-reserves] .sv-r:not(.sv-t) span:last-child");
        await Assertions.Expect(rows).ToHaveTextAsync([.. reserves.Select(r => r.Name), .. Enumerable.Repeat("", 6 - reserves.Length)]);
    }

    /// <summary>S10: a host is told why they can't withdraw and is refused; an organiser withdraws them, and their game stays offered.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_host_cannot_withdraw_themself_but_an_organiser_withdraws_them(bool phone)
    {
        var night = await NightAsync(null);
        var host = await NameAsync("Host");
        var organiser = await OrganiserAsync();
        await UseAsync(async sp =>
        {
            var selection = sp.GetRequiredService<ISelectionQueries>();
            var game = (await selection.GetOfferedGamesAsync(app.CurrentNight, Ct))[0].GameId;
            Assert.True((await sp.GetRequiredService<INominate>().NominateForAsync(new NominateRequest(night, game, false, null, null), host.Id, organiser, Channel.SignedIn, Ct)).IsSuccess);
            return true;
        });
        await DeliverAsync();
        var page = await SheetAsync(night, phone, host);
        var other = await SheetAsync(night, phone, null);

        await page.Locator("[data-card=participant][data-mine=true]").GetByRole(AriaRole.Button, new() { NameRegex = new System.Text.RegularExpressions.Regex("^Participant") }).ClickAsync();
        var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Can't come?", Exact = true });
        await Assertions.Expect(dialog).ToContainTextAsync("You're hosting on this night. Withdraw your games first, or ask an organiser.");
        await Assertions.Expect(dialog.GetByRole(AriaRole.Button, new() { Name = "Withdraw from this night" })).ToHaveCountAsync(0);
        var refused = await page.APIRequest.DeleteAsync($"{app.BaseUrl}/api{app.ClubLinkPath}/nights/{night.Value}/registrations/{host.Id.Value}");
        Assert.Equal(409, refused.Status);
        Assert.Contains("\"hosting\"", await refused.TextAsync(), StringComparison.Ordinal);
        await ShowsAsync(page, [host], null);
        await ShowsAsync(other, [host], null);

        var alex = await OrganiserPageAsync(phone);
        await DoAsync(alex, "PUT", $"/api/game-nights/{night.Value}/registrations/{host.Id.Value}", new { registered = false });
        await ShowsAsync(page, [], null);
        await ShowsAsync(other, [], null);
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "+ Attending this week" })).ToBeVisibleAsync();
        await Assertions.Expect(other.Locator("[data-card=host]").Filter(new() { HasText = host.Name })).ToHaveCountAsync(1);
    }

    /// <summary>S11: a raised limit takes the reserves in join order at once while either phase is open; with neither open they wait for the first to open.</summary>
    [Theory]
    [InlineData("the host call open", false)]
    [InlineData("the host call open", true)]
    [InlineData("voting open", false)]
    [InlineData("voting open", true)]
    [InlineData("neither open, then the host call reopened", false)]
    [InlineData("neither open, then the host call reopened", true)]
    [InlineData("neither open, then voting reopened", false)]
    [InlineData("neither open, then voting reopened", true)]
    public async Task A_raised_limit_takes_the_reserves_in_order_once_a_phase_is_open(string when, bool phone)
    {
        var night = await NightAsync(1);
        var (coming, first, second) = (await NameAsync("Here"), await NameAsync("First"), await NameAsync("Next"));
        await ComingAsync(night, coming);
        await WaitingAsync(night, first);
        await WaitingAsync(night, second);
        await DeliverAsync();
        var alex = await OrganiserPageAsync(phone);
        if (when != "the host call open")
        {
            await PhaseAsync(alex, night, "HostCall", "close");
        }

        if (when.StartsWith("neither", StringComparison.Ordinal))
        {
            await PhaseAsync(alex, night, "Voting", "close");
        }

        var page = await SheetAsync(night, phone, second);
        await ShowsAsync(page, [coming], [first, second]);

        await LimitAsync(alex, night, 2);
        if (when.StartsWith("neither", StringComparison.Ordinal))
        {
            await ShowsAsync(page, [coming], [first, second]);
            await PhaseAsync(alex, night, when.EndsWith("voting reopened", StringComparison.Ordinal) ? "Voting" : "HostCall", "reopen");
        }

        await ShowsAsync(page, [coming, first], [second]);
        await LimitAsync(alex, night, 4); // one more than are coming: nobody waits and there is room, so no Reserves List
        await ShowsAsync(page, [coming, first, second], null);
    }

    /// <summary>S11: a date is skipped with a free place kept for a reserve, who gets it when the date is put back on Series, not before.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_skipped_date_put_back_while_its_host_call_is_open_gives_its_free_place(bool phone)
    {
        var organiser = await OrganiserAsync();
        var date = NextDate();
        var series = "Back on " + Guid.NewGuid().ToString("N")[..6];
        var made = await UseAsync(sp => sp.GetRequiredService<IScheduleNights>().CreateSeriesAsync(
            new SeriesRequest(series, date.DayOfWeek, 1, new TimeOnly(19, 0), new TimeOnly(23, 0), null, 1, date, null, null), organiser, Ct));
        Assert.True(made.IsSuccess, made.Refusal?.Message);
        try
        {
            var night = await UseAsync(async sp => (await sp.GetRequiredService<IGameNightQueries>().GetUpcomingAsync(Ct)).Single(n => n.Name == series).Id);
            await HostCallOpenAsync(night);
            var (leaving, first, second) = (await NameAsync("Gone"), await NameAsync("First"), await NameAsync("Next"));
            await ComingAsync(night, leaving);
            await WaitingAsync(night, first);
            await WaitingAsync(night, second);
            await DeliverAsync();
            var alex = await OrganiserPageAsync(phone);
            await PhaseAsync(alex, night, "HostCall", "close");
            await PhaseAsync(alex, night, "Voting", "close");
            await DoAsync(alex, "PUT", $"/api/game-nights/{night.Value}/registrations/{leaving.Id.Value}", new { registered = false });
            var page = await SheetAsync(night, phone, second);
            await ShowsAsync(page, [], [first, second]);

            async Task EditSeriesAsync()
            {
                await alex.GotoAsync(app.BaseUrl + "/organiser/series");
                await Assertions.Expect(alex.Locator("[data-live=true]").First).ToBeAttachedAsync();
                await alex.GetByRole(AriaRole.Button, new() { Name = $"Edit {series}" }).ClickAsync();
            }

            await EditSeriesAsync();
            await alex.GetByLabel("Skip a date").FillAsync(date.ToString("yyyy-MM-dd"));
            await alex.GetByRole(AriaRole.Button, new() { Name = "Add", Exact = true }).ClickAsync();
            var chip = alex.Locator(".chip").Filter(new() { HasText = date.ToString("dddd d MMMM") });
            await Assertions.Expect(chip).ToBeVisibleAsync();

            // Its host call reopens while it is off: nobody moves up.
            await PhaseAsync(alex, night, "HostCall", "reopen");
            Assert.Equal([first.Id, second.Id], (await UseAsync(sp => sp.GetRequiredService<IGameNightQueries>().GetWaitingListAsync(night, Ct))).Select(w => w.PersonId));

            await EditSeriesAsync();
            await alex.GetByRole(AriaRole.Button, new() { Name = $"Remove {date:d MMMM}" }).ClickAsync();
            await Assertions.Expect(chip).ToHaveCountAsync(0);
            await ShowsAsync(page, [first], [second]);
        }
        finally
        {
            await UseAsync(sp => sp.GetRequiredService<IScheduleNights>().EndSeriesAsync(made.Value!.Id, organiser, CancellationToken.None));
        }
    }
}
