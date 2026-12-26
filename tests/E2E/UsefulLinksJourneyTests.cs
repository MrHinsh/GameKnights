using System.Text.RegularExpressions;
using GameKnights.Library.Contracts;
using GameKnights.Library.Data;
using GameKnights.Library.Domain;
using GameKnights.People.Contracts;
using GameKnights.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// Sheet view's Useful links column (#113, SheetView.dc.html and Phones 15 to 18), on a phone (390x844) and a desktop
/// (1280x800): the club link with Copy, and what members want to play with how to change your own list.
/// </summary>
[Collection(AppCollection.Name)]
public class UsefulLinksJourneyTests(RunningApp app)
{
    public static TheoryData<int, int> Sizes => new() { { 390, 844 }, { 1280, 800 } };

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>A made-up person with eight wanted games, the name sorting them by number, whoever else has a list.</summary>
    private async Task RecordAsync()
    {
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<GamesDbContext>();
        if (await db.MemberCollections.AnyAsync(c => c.BggUsername == "useful-links", Ct))
        {
            return;
        }

        var ct = Ct;
        var person = (await scope.ServiceProvider.GetRequiredService<IAddNameOnlyMember>().AddAsync("Wanda Wants", null, GameKnights.SharedKernel.Events.Channel.OpenLink, ct)).Value!;
        var list = MemberCollection.Start(person.Id, "useful-links", DateTimeOffset.UtcNow);
        list.Merge([.. Enumerable.Range(1, 8).Select(i => new CollectionItem(910000 + i, $"Wanted game {i}", false, true))], DateTimeOffset.UtcNow);
        db.MemberCollections.Add(list);
        await db.SaveChangesAsync(ct);
    }

    private async Task<IPage> OpenAsync(int width, int height, string? signedInAs = null)
    {
        var options = new BrowserNewContextOptions { ViewportSize = new() { Width = width, Height = height }, IsMobile = width < 768, HasTouch = width < 768, Permissions = ["clipboard-read", "clipboard-write"] };
        var page = await (await app.Browser.NewContextAsync(options)).NewPageAsync();
        if (signedInAs is not null)
        {
            await page.GotoAsync(app.BaseUrl + "/sign-in");
            await page.GetByRole(AriaRole.Button, new() { Name = signedInAs }).ClickAsync();
            await page.GotoAsync(app.BaseUrl + app.NightPath);
            await ClaimStep.AnswerNoneAsync(page, app.BaseUrl);
        }

        await page.GotoAsync(app.BaseUrl + app.NightPath + "?view=whole-night");
        await Assertions.Expect(page.Locator("[data-sheet-live=true]")).ToBeAttachedAsync();
        return page;
    }

    [Theory]
    [MemberData(nameof(Sizes))]
    public async Task A_visitor_copies_the_club_link_and_reads_what_members_want_to_play(int width, int height)
    {
        await RecordAsync();
        var page = await OpenAsync(width, height);
        var column = page.Locator(".sv-links");
        var link = app.BaseUrl.TrimEnd('/') + app.ClubLinkPath;

        await Assertions.Expect(column.Locator(".sv-url")).ToHaveTextAsync(link);
        await column.GetByRole(AriaRole.Button, new() { Name = "Copy" }).ClickAsync();
        await Assertions.Expect(page.GetByText("Club link copied.")).ToBeVisibleAsync();
        Assert.Equal(link, await page.EvaluateAsync<string>("navigator.clipboard.readText()"));
        await page.Locator(".nl-toast").GetByRole(AriaRole.Button, new() { Name = "Close" }).ClickAsync();
        await Assertions.Expect(page.Locator(".nl-toast")).ToHaveCountAsync(0);

        // With no account: create one or sign in first. BoardGameGeek opens in a new tab.
        await Assertions.Expect(column).ToContainTextAsync("Create an account or sign in, then add your BGG username on My account.");
        await Assertions.Expect(column).ToContainTextAsync("They show here by the next day.");
        var bgg = column.GetByRole(AriaRole.Link, new() { Name = "BoardGameGeek" });
        await Assertions.Expect(bgg).ToHaveCountAsync(1);
        await Assertions.Expect(bgg).ToHaveAttributeAsync("target", "_blank");

        // Six games at first, then more in place, each with how many want it and who.
        var games = column.Locator(".sv-w li");
        await Assertions.Expect(games).ToHaveCountAsync(6);
        await Assertions.Expect(column.GetByText(new Regex("^Showing 6 of \\d+$"))).ToBeVisibleAsync();
        while (await column.GetByRole(AriaRole.Button, new() { Name = "Show more" }).CountAsync() > 0)
        {
            var shown = await games.CountAsync();
            await column.GetByRole(AriaRole.Button, new() { Name = "Show more" }).ClickAsync();
            await Assertions.Expect(games.Nth(shown)).ToBeVisibleAsync();
        }

        var last = column.Locator(".sv-w li", new() { HasText = "Wanted game 8" });
        await Assertions.Expect(last).ToContainTextAsync("1");
        await Assertions.Expect(last).ToContainTextAsync("Wanda Wants");
        Assert.Equal(0, await column.Locator("input, textarea").CountAsync());
        Assert.False(await page.EvaluateAsync<bool>("document.documentElement.scrollWidth > document.documentElement.clientWidth"));
    }

    /// <summary>The app could not load the member's own list: it says so above how to change it, and "Try again" asks for that list alone.</summary>
    [Theory]
    [MemberData(nameof(Sizes))]
    public async Task A_list_that_didnt_load_is_asked_for_again_and_nothing_else_is(int width, int height)
    {
        const string mine = "/api/me/want-to-play", all = "/api/want-to-play";
        await RecordAsync();
        var page = await OpenAsync(width, height, "Blair Organiser");
        var column = page.Locator("[data-want-to-play]");
        var said = column.Locator(".load-failed");
        // Asked for twice: as the page is drawn on the server, then again once it is live.
        app.Answers.RefuseNext(mine, "Restarting");
        app.Answers.RefuseNext(mine, "Restarting");
        await page.ReloadAsync();
        await Assertions.Expect(page.Locator("[data-sheet-live=true]")).ToBeAttachedAsync();
        await Assertions.Expect(said).ToContainTextAsync("Your list didn't load.");
        await Assertions.Expect(column).Not.ToContainTextAsync("Restarting");
        await Assertions.Expect(column).ToContainTextAsync("To change your list:");
        await Assertions.Expect(column.Locator(".sv-w li")).ToHaveCountAsync(6);
        Assert.False(await page.EvaluateAsync<bool>("document.documentElement.scrollWidth > document.documentElement.clientWidth"));
        if (Environment.GetEnvironmentVariable("AUDIT_SHOTS") is { Length: > 0 } folder)
        {
            await column.ScreenshotAsync(new() { Path = Path.Combine(folder, $"UsefulLinks-didnt-load-{width}.png") });
        }

        // "Try again" says it is loading, with focus on that line. It fails again: it says so, with focus back on the button.
        var again = column.GetByRole(AriaRole.Button, new() { Name = "Try again" });
        var loading = column.Locator(".load-line");
        var (askedMine, askedAll) = (app.Answers.Asked(mine), app.Answers.Asked(all));
        app.Answers.RefuseNext(mine, "Restarting");
        await again.ClickAsync();
        for (var tries = 0; tries < 200 && app.Answers.Asked(mine) == askedMine; tries++)
        {
            await Task.Delay(50, TestContext.Current.CancellationToken);
        }

        Assert.Equal(askedMine + 1, app.Answers.Asked(mine));
        await Assertions.Expect(again).ToBeFocusedAsync();
        await Assertions.Expect(said).ToBeVisibleAsync();

        // Then it loads: the message goes, focus is on what came, and only their own list was asked for.
        var held = app.Answers.Next(mine);
        await again.ClickAsync();
        await held.WorkedOut;
        await Assertions.Expect(loading).ToHaveTextAsync("Loading your list…");
        await Assertions.Expect(loading).ToBeFocusedAsync();
        await Assertions.Expect(said).ToHaveCountAsync(0);
        await Assertions.Expect(column).ToContainTextAsync("To change your list:");
        await Assertions.Expect(column.Locator(".sv-w li")).ToHaveCountAsync(6);
        if (Environment.GetEnvironmentVariable("AUDIT_SHOTS") is { Length: > 0 } shots)
        {
            await column.ScreenshotAsync(new() { Path = Path.Combine(shots, $"UsefulLinks-loading-{width}.png") });
        }

        held.Deliver();
        await Assertions.Expect(loading).ToHaveCountAsync(0);
        await Assertions.Expect(again).ToHaveCountAsync(0);
        await Assertions.Expect(column.Locator(".loaded-content")).ToBeFocusedAsync();
        await Assertions.Expect(column).ToContainTextAsync("Add your BGG username on My account.");
        Assert.Equal((askedMine + 2, askedAll), (app.Answers.Asked(mine), app.Answers.Asked(all)));
    }

    /// <summary>Someone who has moved on while their list loads again keeps their place: what came doesn't take the focus from them.</summary>
    [Theory]
    [MemberData(nameof(Sizes))]
    public async Task A_list_that_comes_doesnt_take_the_focus_from_where_the_person_is_by_then(int width, int height)
    {
        const string mine = "/api/me/want-to-play";
        await RecordAsync();
        var page = await OpenAsync(width, height, "Blair Organiser");
        var column = page.Locator("[data-want-to-play]");
        app.Answers.RefuseNext(mine, "Restarting");
        app.Answers.RefuseNext(mine, "Restarting");
        await page.ReloadAsync();
        await Assertions.Expect(page.Locator("[data-sheet-live=true]")).ToBeAttachedAsync();
        var held = app.Answers.Next(mine);
        await column.GetByRole(AriaRole.Button, new() { Name = "Try again" }).ClickAsync();
        await held.WorkedOut;
        await Assertions.Expect(column.Locator(".load-line")).ToBeFocusedAsync();
        var elsewhere = column.GetByRole(AriaRole.Button, new() { Name = "Show more" });
        await elsewhere.FocusAsync();

        held.Deliver();
        await Assertions.Expect(column).ToContainTextAsync("Add your BGG username on My account.");
        await page.WaitForTimeoutAsync(300);
        await Assertions.Expect(elsewhere).ToBeFocusedAsync();
    }

    [Theory]
    [MemberData(nameof(Sizes))]
    public async Task A_member_with_no_BGG_username_adds_it_on_My_account_and_one_with_it_changes_their_list_on_BGG(int width, int height)
    {
        await RecordAsync();
        var without = await OpenAsync(width, height, "Blair Organiser");
        await Assertions.Expect(without.Locator(".sv-how")).ToContainTextAsync("Add your BGG username on My account.");

        PersonId casey;
        using (var scope = app.Services.CreateScope())
        {
            casey = (await scope.ServiceProvider.GetRequiredService<IPeopleQueries>().GetAccountsAsync(TestContext.Current.CancellationToken)).Single(p => p.DisplayName == "Casey Host").Id;
        }

        var page = await OpenAsync(width, height, "Casey Host");
        var saved = await page.APIRequest.PutAsync(app.BaseUrl + "/api/me/account", new() { DataObject = new { name = "Casey Host", bggUsername = "casey-links" } });
        Assert.True(saved.Ok, await saved.TextAsync());
        try
        {
            // From the moment it is saved they are not asked for it again; the list is still being read.
            await page.ReloadAsync();
            await Assertions.Expect(page.Locator("[data-want-to-play]")).ToContainTextAsync("To change your list:");
            await Assertions.Expect(page.Locator("[data-want-to-play] [data-reading]")).ToHaveTextAsync("Reading your BGG collection: it shows here in a few minutes.");
            Assert.False(await page.EvaluateAsync<bool>("document.documentElement.scrollWidth > document.documentElement.clientWidth"));

            for (var i = 0; i < 100; i++)
            {
                using var scope = app.Services.CreateScope();
                if ((await scope.ServiceProvider.GetRequiredService<ISyncMemberCollections>().GetStatusAsync(casey, Ct))?.BggUsername == "casey-links")
                {
                    break;
                }

                await Task.Delay(100, Ct);
            }

            await page.ReloadAsync();
            await Assertions.Expect(page.Locator("[data-want-to-play]")).ToContainTextAsync("To change your list:");
            await Assertions.Expect(page.Locator("[data-want-to-play] a")).ToHaveAttributeAsync("href", new Regex("collection/user/casey-links"));
        }
        finally
        {
            await page.APIRequest.PutAsync(app.BaseUrl + "/api/me/account", new() { DataObject = new { name = "Casey Host", bggUsername = (string?)null } });
        }
    }
}