using GameKnights.GameNights.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.People.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>The scenario club as a club starts: its Democracy nights open in Sheet view (#113).</summary>
public sealed class SheetDefaultApp : AccessibilityApp
{
    protected override NightPresentation DefaultView => NightPresentation.WholeNight;
}

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class SheetDefaultAppCollection : ICollectionFixture<SheetDefaultApp>
{
    public const string Name = "sheet-default-app";
}

/// <summary>
/// Sheet view and each of its sheets under the same guards as every page, at 320, 390 and 1280 px, on a club whose
/// Default view is Sheet view: axe finds no WCAG 2.2 AA violation in either theme (AccessibilityTests), and the page
/// and the sheet never scroll sideways, are never empty and stay within the phone budget (ResponsiveGuardTests).
/// </summary>
[Collection(SheetDefaultAppCollection.Name)]
[Trait("Category", "E2E")]
public class SheetViewGuardTests(SheetDefaultApp app)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static readonly string[] Phases = ["HostCall", "Voting"];

    private static readonly string[] States =
    [
        "visitor", "coming", "reserves", "closed", "Join name", "Your 2nd choice", "Also happy to play", "Host games", "Host games, no place", "Your 2nd choice, closed", "Game 1", "Can't come?", "Can't come?, hosting", "How can we make the app better?",
    ];

    public static TheoryData<string, int> Pages()
    {
        var data = new TheoryData<string, int>();
        foreach (var state in States)
        {
            foreach (var width in ResponsiveGuardTests.Widths)
            {
                data.Add(state, width);
            }
        }

        return data;
    }

    private async Task<T> UseAsync<T>(Func<IServiceProvider, Task<T>> use)
    {
        using var scope = app.Services.CreateScope();
        return await use(scope.ServiceProvider);
    }

    /// <summary>The scenario night with voting and its Host call open or closed, a new name-only member coming or not, and a limit or none.</summary>
    private Task<PersonId> ArrangeAsync(bool open, bool coming, bool reserves) => UseAsync(async sp =>
    {
        var organiser = (await sp.GetRequiredService<IMembershipQueries>().GetOrganisersAsync(Ct))[0];
        var phases = sp.GetRequiredService<IControlPhases>();
        foreach (var phase in Phases)
        {
            if (!open)
            {
                await phases.CloseAsync(app.Night, phase, organiser, Ct);
            }
            else if (!(await phases.OpenAsync(app.Night, phase, organiser, Ct)).IsSuccess)
            {
                await phases.ReopenAsync(app.Night, phase, null, organiser, Ct);
            }
        }

        // A game an earlier state's host offered goes, so each state is measured on the scenario night alone.
        foreach (var offered in (await sp.GetRequiredService<ISelectionQueries>().GetOfferedGamesAsync(app.Night, Ct)).SelectMany(o => o.Hosts).ToList())
        {
            if ((await sp.GetRequiredService<IPeopleQueries>().GetAsync(offered.Host, Ct))?.DisplayName.StartsWith("Guard", StringComparison.Ordinal) == true)
            {
                Assert.True((await sp.GetRequiredService<INominate>().WithdrawAsync(app.Night, offered.NominationId, organiser, Channel.SignedIn, Ct)).IsSuccess);
            }
        }

        var register = sp.GetRequiredService<IRegister>();
        var nights = sp.GetRequiredService<IGameNightQueries>();
        foreach (var r in await nights.GetWaitingListAsync(app.Night, Ct))
        {
            await register.WithdrawAsync(app.Night, r.PersonId, organiser, Channel.Proxy, Ct);
        }

        await sp.GetRequiredService<IScheduleNights>().ChangeAsync(app.Night, new NightChange(Capacity: 0), organiser, Ct);
        var person = (await sp.GetRequiredService<IAddNameOnlyMember>().AddAsync("Guard" + Guid.NewGuid().ToString("N")[..6], null, Channel.OpenLink, Ct)).Value!.Id;
        if (coming)
        {
            await register.RegisterAsync(app.Night, person, organiser, Channel.Proxy, Ct);
        }

        if (reserves)
        {
            var limit = (await nights.GetRegistrationsAsync(app.Night, Ct)).Count;
            Assert.True((await sp.GetRequiredService<IScheduleNights>().ChangeAsync(app.Night, new NightChange(Capacity: limit), organiser, Ct)).IsSuccess);
            var waiting = (await sp.GetRequiredService<IAddNameOnlyMember>().AddAsync("Wait" + Guid.NewGuid().ToString("N")[..6], null, Channel.OpenLink, Ct)).Value!.Id;
            Assert.True((await register.WaitForPlaceAsync(app.Night, waiting, organiser, Channel.Proxy, Ct)).IsSuccess);
        }

        return person;
    });

    [Theory]
    [Trait("Category", "E2E")]
    [MemberData(nameof(Pages))]
    public async Task Sheet_view_and_its_sheets_pass_the_axe_and_responsive_guards(string state, int width)
    {
        var closed = state.EndsWith("closed", StringComparison.Ordinal);
        var known = state is not ("visitor" or "Join name");
        var noPlace = state is "Host games, no place" or "reserves";
        var person = await ArrangeAsync(open: !closed, coming: known && !noPlace, reserves: noPlace);

        if (state is "Game 1" or "Can't come?, hosting")
        {
            await UseAsync(async sp =>
            {
                var organiser = (await sp.GetRequiredService<IMembershipQueries>().GetOrganisersAsync(Ct))[0];
                var game = await sp.GetRequiredService<GameKnights.Library.Contracts.IFindAGame>().AddNotOnBggAsync(new("Guard game " + Guid.NewGuid().ToString("N")[..6], 2, 4, 60), person, Ct);
                var offered = await sp.GetRequiredService<INominate>().NominateForAsync(new NominateRequest(app.Night, game.Value!.Id, false, null, null), person, organiser, Channel.SignedIn, Ct);
                Assert.True(offered.IsSuccess, offered.Refusal?.Message);
                return true;
            });
        }

        var phone = width < 768;
        var page = await (await app.Browser.NewContextAsync(new() { ViewportSize = new() { Width = width, Height = ResponsiveGuardTests.HeightOf(width) }, IsMobile = phone, HasTouch = phone })).NewPageAsync();
        if (known)
        {
            await page.GotoAsync($"{app.BaseUrl}/attend/remember?link={app.Link}&person={person.Value}&returnUrl=%2F");
        }

        var night = $"{app.BaseUrl}/n/{app.Link}/nights/{app.Night.Value}";
        var feedback = state.StartsWith("How can", StringComparison.Ordinal);
        await page.GotoAsync(night + (feedback ? "?view=guided" : ""));
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        await Assertions.Expect(page.Locator(feedback ? "[data-live=true]" : "[data-sheet-live=true]").First).ToBeAttachedAsync();
        ILocator Mine(string cell) => page.Locator("[data-mine=true]").GetByRole(AriaRole.Button, new() { NameRegex = new(cell) });
        switch (state)
        {
            case "Game 1": await page.Locator("[data-card=host].sv-mine").GetByRole(AriaRole.Button, new() { NameRegex = new("^Game 1") }).ClickAsync(); break;
            case "Can't come?" or "Can't come?, hosting": await Mine("^Participant").ClickAsync(); break;
            case "Join name": await page.GetByRole(AriaRole.Button, new() { Name = "+ Attending this week" }).ClickAsync(); break;
            case "Your 2nd choice" or "Your 2nd choice, closed": await Mine("^2nd Choice").ClickAsync(); break;
            case "Also happy to play": await Mine("^Also happy").ClickAsync(); break;
            case "Host games" or "Host games, no place": await page.GetByRole(AriaRole.Button, new() { Name = "Host games" }).ClickAsync(); break;
            case "How can we make the app better?": await page.Locator("[data-view-line]").GetByRole(AriaRole.Button, new() { Name = "Sheet view" }).ClickAsync(); break;
        }

        var problems = new List<string>();
        if (char.IsUpper(state[0]))
        {
            var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = state.Split(',')[0] });
            await Assertions.Expect(dialog).ToBeVisibleAsync();
            await Assertions.Expect(dialog.GetByText("Loading…")).ToHaveCountAsync(0);
            var (scroll, client) = (await dialog.EvaluateAsync<int>("d => d.scrollWidth"), await dialog.EvaluateAsync<int>("d => d.clientWidth"));
            if (scroll > client)
            {
                problems.Add($"wide sheet: {scroll}px in {client}px");
            }
        }

        // The Night page behind the question has its own budget and tests. Sheet view is held to its approved height, about five
        // screens, as it copies the club's paper sheet (docs/design-canvas/README.md, the register's Sheet view row, design
        // request 20): 5.25 allows the 5.1 it takes on this night and not one more card row.
        problems.AddRange(await ResponsiveGuardTests.ProblemsAsync(page, width, feedback ? int.MaxValue : 5.25));
        Assert.True(problems.Count == 0, $"{state} at {width}: {string.Join(Environment.NewLine, problems)}");

        await AccessibilityTests.NoViolationsAsync(page, state);
    }
}
