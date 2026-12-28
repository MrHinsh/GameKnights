using System.Text.RegularExpressions;
using GameKnights.GameNights.Contracts;
using GameKnights.Library.Contracts;
using GameKnights.People.Contracts;
using GameKnights.Seating.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;
using GameKnights.Workers.Dispatch;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;
using static GameKnights.Tests.E2E.BuildTablesPage;

namespace GameKnights.Tests.E2E;

/// <summary>
/// What an organiser's screen says is so, with no reload (#113): a new night's phases, a member whose claim was undone, and a
/// game that can't run because its host already runs a table.
/// </summary>
public class OrganiserScreensKeepUpTests(OwnClubApp app) : IClassFixture<OwnClubApp>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>The phases are set up just after the night is made: Night control, opened on it at once, shows them when they are.</summary>
    [Fact]
    public async Task A_new_one_off_night_shows_its_phases_in_Night_control()
    {
        var page = await app.OrganiserAtAsync("/organiser/nights/new", "/organiser/nights/new");
        await page.Locator("#odate").FillAsync(DateTime.UtcNow.AddDays(700).ToString("yyyy-MM-dd"));
        await page.Locator("#ostart").FillAsync("19:00");
        await page.GetByRole(AriaRole.Button, new() { Name = "Create night" }).ClickAsync();
        await page.WaitForURLAsync(new Regex("/organiser/nights\\?night="));

        await Assertions.Expect(page.Locator(".phase-row")).ToHaveCountAsync(2, new() { Timeout = 15000 });
    }

    /// <summary>A claim was how the account joined the club, so undoing it ends that: Members says so, and offers no role to change.</summary>
    [Fact]
    public async Task A_member_who_joined_by_a_claim_is_not_joined_once_it_is_undone()
    {
        var visitor = await (await app.Browser.NewContextAsync()).NewPageAsync();
        await visitor.GotoAsync(app.BaseUrl + "/dev/sign-in");
        await visitor.GetByLabel("Email").FillAsync("claimed-in@example.test");
        await visitor.GetByLabel("Name").FillAsync("Quentin Account");
        await visitor.GetByRole(AriaRole.Button, new() { Name = "Sign in" }).ClickAsync();
        await visitor.WaitForURLAsync(app.BaseUrl + "/");
        using (var scope = app.Services.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var name = (await sp.GetRequiredService<IAddNameOnlyMember>().AddAsync("Quentin", null, Channel.OpenLink, Ct)).Value!.Id;
            var outbox = sp.GetRequiredService<OutboxDispatcher>();
            await outbox.DispatchPendingAsync(Ct);
            var account = (await sp.GetRequiredService<IPeopleQueries>().GetAccountsAsync(Ct)).Single(p => p.DisplayName == "Quentin Account").Id;
            Assert.True((await sp.GetRequiredService<IClaimName>().ClaimAsync(account, name, Ct)).IsSuccess);
            await outbox.DispatchPendingAsync(Ct);
        }

        var page = await app.OrganiserAtAsync("/organiser/members", "/organiser/members");
        var row = page.GetByRole(AriaRole.List, new() { Name = "Account holders" }).GetByRole(AriaRole.Listitem).Filter(new() { HasText = "Quentin Account" });
        await Assertions.Expect(row.Locator(".mb-role")).ToContainTextAsync("Member");
        await row.GetByRole(AriaRole.Button, new() { Name = "Undo merge of Quentin into Quentin Account" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Yes, undo merge" }).ClickAsync();

        await Assertions.Expect(row.Locator(".mb-role")).ToHaveTextAsync("Not joined", new() { Timeout = 10000 });
        await Assertions.Expect(row.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Make organiser") })).ToHaveCountAsync(0);
        await Assertions.Expect(page.GetByText("Quentin is back as they were.")).ToBeAttachedAsync();
    }

    /// <summary>
    /// A host runs one table, so their other games can't be ticked, and say why (BuildTables.js). Ticked anyway before the page
    /// knew, the game stays unticked and says so in its place, in front on a phone too.
    /// </summary>
    [Theory]
    [InlineData(1280, 900)]
    [InlineData(375, 812)]
    public async Task A_game_whose_host_already_runs_a_table_cannot_be_ticked_and_says_why(int width, int height)
    {
        await RunOnlyAsync();
        var page = await app.OrganiserAtAsync("/organiser/build-tables", "/organiser/build-tables");
        await page.SetViewportSizeAsync(width, height);
        await (await ToolAsync(page, "☰ Games by points")).ClickAsync();
        var splendor = page.GetByRole(AriaRole.Checkbox, new() { Name = "Run Splendor", Exact = true });
        await Assertions.Expect(splendor).ToBeEnabledAsync();

        // Another organiser runs Casey's other game first.
        await RunOnlyAsync("CATAN");
        await splendor.ClickAsync();
        await Assertions.Expect(splendor).ToBeDisabledAsync();
        await Assertions.Expect(splendor).Not.ToBeCheckedAsync();
        var why = page.Locator(".bw-gitem").Filter(new() { Has = splendor }).Locator("[data-why]");
        await Assertions.Expect(why).ToHaveTextAsync("Not available: Casey Host already runs a table");
        Assert.True(await why.EvaluateAsync<bool>("e => { e.scrollIntoView({ block: 'center' }); const r = e.getBoundingClientRect(); return e.contains(document.elementFromPoint(r.left + 2, r.top + r.height / 2)); }"), "Something covers why it can't run.");
        await Assertions.Expect(page.GetByRole(AriaRole.Checkbox, new() { Name = "Run CATAN", Exact = true })).ToBeCheckedAsync();

        // "＋ Table" says the same.
        await page.GetByRole(AriaRole.Button, new() { Name = "Close Games by points" }).ClickAsync();
        await (await ToolAsync(page, "＋ Table")).ClickAsync();
        var add = page.Locator(".bw-pop > button").Filter(new() { HasText = "Splendor" });
        await Assertions.Expect(add).ToBeDisabledAsync();
        await Assertions.Expect(add).ToContainTextAsync("Not available: Casey Host already runs a table.");
    }

    /// <summary>In "Seat at…" the place someone gave a table's game is a pill as tall as its word, beside the table's name.</summary>
    [Theory]
    [InlineData(1280, 900)]
    [InlineData(375, 812)]
    public async Task The_places_in_Seat_at_are_as_tall_as_their_word(int width, int height)
    {
        await RunOnlyAsync("CATAN");
        var page = await app.OrganiserAtAsync("/organiser/build-tables", "/organiser/build-tables");
        await page.SetViewportSizeAsync(width, height);
        var tray = page.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Not seated \\(") });
        if (width < 768) // On a phone the list opens from its button, which shows once the page has been drawn at that width.
        {
            await tray.ClickAsync();
        }

        await page.GetByRole(AriaRole.Button, new() { Name = "Seat Dana Player at…", Exact = true }).ClickAsync();
        var pill = page.GetByRole(AriaRole.Dialog, new() { Name = "Seat Dana Player at…" }).Locator(".bw-b").First;
        await Assertions.Expect(pill).ToBeVisibleAsync();
        Assert.True((await pill.BoundingBoxAsync())!.Height < 22, $"The pill is {(await pill.BoundingBoxAsync())!.Height}px tall.");
    }

    /// <summary>Another organiser's change: only these games run on the current night.</summary>
    private async Task RunOnlyAsync(params string[] games)
    {
        using var scope = app.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var alex = (await sp.GetRequiredService<IPeopleQueries>().GetAccountsAsync(Ct)).Single(p => p.DisplayName == "Alex Organiser").Id;
        var night = (await sp.GetRequiredService<IGameNightQueries>().GetCurrentAsync(Ct))!.Id;
        var arrange = sp.GetRequiredService<IArrangeSeating>();
        var offers = (await arrange.GetVotersAsync(night, alex, Ct)).Value!.Offers;
        var names = await sp.GetRequiredService<IGameQueries>().GetManyAsync(offers.Select(o => o.GameId).ToList(), Ct);
        var run = offers.Where(o => games.Contains(names[o.GameId].Name)).Select(o => o.OfferId).ToList();
        Assert.Equal(games.Length, run.Count);
        Assert.True((await arrange.SetGamesThatRunAsync(night, run, alex, Ct)).IsSuccess);
    }
}