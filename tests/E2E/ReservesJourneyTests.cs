using GameKnights.GameNights.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.People.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;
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
            await SetLimitAsync(await UseAsync(async sp => (await sp.GetRequiredService<IGameNightQueries>().GetAsync(Night, Ct))!.Registered));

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
            await SetLimitAsync(await UseAsync(async sp => (await sp.GetRequiredService<IGameNightQueries>().GetAsync(Night, Ct))!.Registered));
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
    /// they are still told they are on the list, with "Leave the reserves", and never asked to join it.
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
            await SetLimitAsync(await UseAsync(async sp => (await sp.GetRequiredService<IGameNightQueries>().GetAsync(Night, Ct))!.Registered));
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
            await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Leave the reserves" })).ToBeVisibleAsync();
            await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "+ Join the reserves" })).ToHaveCountAsync(0);
        }
        finally
        {
            await UseAsync(async sp => await sp.GetRequiredService<IRegister>().WithdrawAsync(Night, reserve, organiser, Channel.Proxy, Ct));
            await UseAsync(async sp => await sp.GetRequiredService<IRegister>().WithdrawAsync(Night, extra, organiser, Channel.Proxy, Ct));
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
            await SetLimitAsync(Math.Max(1, await UseAsync(async sp => (await sp.GetRequiredService<IGameNightQueries>().GetAsync(Night, Ct))!.Registered)));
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
            await Assertions.Expect(card.GetByRole(AriaRole.Button, new() { NameRegex = new System.Text.RegularExpressions.Regex("^Leave the reserves") })).ToHaveCountAsync(0);
            await page.GotoAsync(app.BaseUrl + app.NightPath + "?view=guided");
            await Assertions.Expect(page.Locator("[data-live=true]").First).ToBeAttachedAsync();
            await page.GetByRole(AriaRole.Button, new() { Name = "Leave the reserves" }).ClickAsync();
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
