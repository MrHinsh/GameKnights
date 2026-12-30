using GameKnights.Library.Contracts;
using GameKnights.People.Contracts;
using GameKnights.SharedKernel;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// Collection's Complexity, Owner and Mechanisms filters take several choices, as Game type does: within a filter
/// a game matches any choice, across filters it matches all. Links carry repeated values, and an old single-value link
/// still works. Desktop 1280×900 and phone 375×812.
/// </summary>
[Collection(AppCollection.Name)]
public class CollectionMultiFilterJourneyTests(RunningApp app)
{
    public static TheoryData<int, int> Sizes => new() { { 1280, 900 }, { 375, 812 } };

    private async Task<PersonId> PersonAsync(string name)
    {
        using var scope = app.Services.CreateScope();
        return (await scope.ServiceProvider.GetRequiredService<IPeopleQueries>().GetAccountsAsync(TestContext.Current.CancellationToken)).Single(p => p.DisplayName == name).Id;
    }

    /// <summary>
    /// Applies filters as Collection.dc.html draws them: on desktop each chip opens its own list; on a phone "Filters"
    /// opens the filter sheet (Mechanisms under More filters) and "Show n games" applies it.
    /// </summary>
    internal static async Task ApplyFiltersAsync(IPage page, bool phone, params (string Label, string Choice)[] picks)
    {
        if (phone)
        {
            await page.GetByRole(AriaRole.Button, new() { NameRegex = new System.Text.RegularExpressions.Regex("^Filters") }).ClickAsync();
            var sheet = page.GetByRole(AriaRole.Dialog, new() { Name = "Filters" });
            foreach (var (label, choice) in picks)
            {
                if (label == "Mechanisms")
                {
                    await sheet.Locator("summary", new() { HasText = "More filters" }).ClickAsync();
                }

                await sheet.GetByRole(AriaRole.Group, new() { Name = label, Exact = true }).GetByRole(AriaRole.Button, new() { Name = choice, Exact = true }).ClickAsync();
            }

            await sheet.GetByRole(AriaRole.Button, new() { NameRegex = new System.Text.RegularExpressions.Regex("^Show .*games$") }).ClickAsync();
            await Assertions.Expect(sheet).ToHaveCountAsync(0);
            return;
        }

        foreach (var (label, choice) in picks)
        {
            await page.Locator(".co-filters").GetByRole(AriaRole.Button, new() { NameRegex = new System.Text.RegularExpressions.Regex($"^{System.Text.RegularExpressions.Regex.Escape(label)}(:| ▾)") }).ClickAsync();
            var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = label, Exact = true });
            await dialog.GetByLabel(choice, new() { Exact = true }).ClickAsync(); // a tap turns a choice on, or off again
            await dialog.GetByRole(AriaRole.Button, new() { Name = "Close" }).ClickAsync();
            await Assertions.Expect(dialog).ToHaveCountAsync(0);
        }
    }
    [Theory]
    [MemberData(nameof(Sizes))]
    public async Task A_member_picks_two_owners_and_two_complexities_and_sees_games_matching_any_of_each(int width, int height)
    {
        var tag = $"Multipick {width}";
        var (alex, blair) = (await PersonAsync("Alex Organiser"), await PersonAsync("Blair Organiser"));
        using (var scope = app.Services.CreateScope())
        {
            var find = scope.ServiceProvider.GetRequiredService<IFindAGame>();
            var ct = TestContext.Current.CancellationToken;
            await find.AddNotOnBggAsync(new OwnGameInput($"{tag} Alex light", 2, 4, 30, Weight: 1.5m), alex, ct);
            await find.AddNotOnBggAsync(new OwnGameInput($"{tag} Alex heavy", 2, 4, 90, Weight: 3.5m), alex, ct);
            await find.AddNotOnBggAsync(new OwnGameInput($"{tag} Blair medium", 2, 4, 60, Weight: 2.5m), blair, ct);
            // Not Dana's: CollectionJourneyTests checks Dana's exact games, and this app is shared.
            await find.AddNotOnBggAsync(new OwnGameInput($"{tag} Blair light", 2, 4, 30, Weight: 1.2m), blair, ct);
        }

        var page = await (await app.Browser.NewContextAsync(MyPagesTests.Size(width < 768))).NewPageAsync();
        Assert.Equal(height, page.ViewportSize!.Height);
        await page.GotoAsync(app.BaseUrl + "/collection");
        await page.GetByRole(AriaRole.Button, new() { Name = "Dana Player" }).ClickAsync();
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        await ClaimStep.AnswerNoneAsync(page, app.BaseUrl);
        await page.GotoAsync(app.BaseUrl + "/collection");
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();

        var phone = width < 768;
        var list = page.GetByRole(AriaRole.List, new() { Name = "Games" });
        var mine = list.GetByRole(AriaRole.Heading).Filter(new() { HasText = tag });
        await page.Locator("#co-name").FillAsync(tag);
        await Assertions.Expect(mine).ToHaveCountAsync(4);

        await ApplyFiltersAsync(page, phone, ("Owner", "Alex Organiser"), ("Owner", "Blair Organiser"), ("Complexity", "Light"), ("Complexity", "Medium"));

        await Assertions.Expect(mine).ToHaveTextAsync([$"{tag} Alex light", $"{tag} Blair light", $"{tag} Blair medium"]);
        await Assertions.Expect(page.Locator(".sr-status")).ToContainTextAsync("Complexity: Light, Medium");
        await Assertions.Expect(page.Locator(".sr-status")).ToContainTextAsync("Owner: Alex Organiser, Blair Organiser");
        if (phone)
        {
            // The filters in use, each a chip that removes itself, and the count on the Filters button.
            await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Remove Medium" })).ToBeVisibleAsync();
            await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Filters · 4" })).ToBeVisibleAsync();
        }
        else
        {
            await Assertions.Expect(page.Locator(".co-filters").GetByRole(AriaRole.Button, new() { Name = "Complexity: Light, Medium ▾" })).ToBeVisibleAsync();
        }
        await MyPagesTests.NoSideScrollAsync(page);
        await MyPagesTests.Shot(page, $"collection-multifilter-{width}.png");

        // A link carries repeated values.
        await page.GotoAsync(app.BaseUrl + $"/collection?name={Uri.EscapeDataString(tag)}&complexity=Light&complexity=Heavy&owner={alex.Value}&owner={blair.Value}");
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        await Assertions.Expect(mine).ToHaveTextAsync([$"{tag} Alex heavy", $"{tag} Alex light", $"{tag} Blair light"]);

        // An old single-value link still works.
        await page.GotoAsync(app.BaseUrl + $"/collection?name={Uri.EscapeDataString(tag)}&complexity=Medium&owner={blair.Value}");
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        await Assertions.Expect(mine).ToHaveTextAsync([$"{tag} Blair medium"]);
    }

    /// <summary>#45: each tap in the Filters sheet asks for a count, and an answer that comes late never replaces a newer one.</summary>
    [Fact]
    public async Task A_count_that_comes_late_does_not_replace_the_count_of_the_filters_now_chosen()
    {
        var (page, sheet, show) = await FiltersOfTwoGamesAsync("Latecount");

        // The count for Light alone is held until the one for Light and Heavy has been shown.
        var light = app.Answers.Next("/api/collection/count");
        await Complexity(sheet, "Light").ClickAsync();
        await light.WorkedOut;
        await Complexity(sheet, "Heavy").ClickAsync();
        await Assertions.Expect(show).ToHaveTextAsync("Show 2 games");

        light.Deliver();
        await page.WaitForTimeoutAsync(1000);
        await Assertions.Expect(show).ToHaveTextAsync("Show 2 games");
    }

    /// <summary>
    /// #45, FilterSheet.dc.html: while a count is on its way the button says "Show games" with a spinner, can be pressed and is
    /// not faded, and nothing on the sheet moves. A screen reader hears "Loading…" after a second, then the count.
    /// </summary>
    [Fact]
    public async Task While_a_count_loads_the_button_shows_no_old_count_and_still_shows_the_games()
    {
        var (page, sheet, show) = await FiltersOfTwoGamesAsync("Slowcount");
        await Assertions.Expect(show).ToHaveTextAsync("Show 2 games");
        var said = sheet.GetByRole(AriaRole.Status);
        await Assertions.Expect(said).ToHaveTextAsync("");
        var before = await show.BoundingBoxAsync();

        var held = app.Answers.Next("/api/collection/count");
        await Complexity(sheet, "Light").ClickAsync();
        await held.WorkedOut;
        await Assertions.Expect(show).ToHaveTextAsync("Show games");
        await Assertions.Expect(show.Locator(".np-spin")).ToBeVisibleAsync();
        await Assertions.Expect(show).ToBeEnabledAsync();
        await Assertions.Expect(show).ToHaveCSSAsync("opacity", "1");
        Assert.Equal(before!.Height, (await show.BoundingBoxAsync())!.Height);
        await MyPagesTests.Shot(page, "filters-count-loading.png");
        await Assertions.Expect(said).ToHaveTextAsync("Loading…");
        held.Deliver();
        await Assertions.Expect(show).ToHaveTextAsync("Show 1 game");
        await Assertions.Expect(show.Locator(".np-spin")).ToHaveCountAsync(0);
        await Assertions.Expect(said).ToHaveTextAsync("1 game");

        // Pressed without waiting: the sheet closes and the list has the filters.
        held = app.Answers.Next("/api/collection/count");
        await Complexity(sheet, "Light").ClickAsync();
        await held.WorkedOut;
        await Complexity(sheet, "Heavy").ClickAsync();
        await show.ClickAsync();
        await Assertions.Expect(sheet).ToHaveCountAsync(0);
        await Assertions.Expect(page.GetByRole(AriaRole.List, new() { Name = "Games" }).GetByRole(AriaRole.Heading)).ToHaveTextAsync(["Slowcount heavy"]);
        held.Deliver();
    }

    /// <summary>#45, FilterSheet.dc.html: a count that fails leaves no old number, says so in the button, and the next tap asks again.</summary>
    [Fact]
    public async Task A_count_that_does_not_load_says_so_in_the_button_and_the_next_tap_asks_again()
    {
        var (page, sheet, show) = await FiltersOfTwoGamesAsync("Nocount");
        await Assertions.Expect(show).ToHaveTextAsync("Show 2 games");
        var before = await show.BoundingBoxAsync();

        app.Answers.RefuseNext("/api/collection/count", "Busy.");
        await Complexity(sheet, "Light").ClickAsync();
        await Assertions.Expect(show.Locator("span")).ToHaveTextAsync(["Show games", "The count didn't load"]);
        await Assertions.Expect(sheet.GetByRole(AriaRole.Status)).ToHaveTextAsync("The count didn't load.");
        Assert.Equal(before!.Height, (await show.BoundingBoxAsync())!.Height);
        await MyPagesTests.NoSideScrollAsync(page);
        await MyPagesTests.Shot(page, "filters-count-failed.png");

        await Complexity(sheet, "Heavy").ClickAsync();
        await Assertions.Expect(show).ToHaveTextAsync("Show 2 games");
        await Assertions.Expect(sheet.GetByRole(AriaRole.Status)).ToHaveTextAsync("2 games");

        // The button still works with no count.
        app.Answers.RefuseNext("/api/collection/count", "Busy.");
        await Complexity(sheet, "Heavy").ClickAsync();
        await Assertions.Expect(show.Locator("span")).ToHaveCountAsync(2);

        // It stays in view while the sheet scrolls, on a short phone too.
        await page.SetViewportSizeAsync(375, 480);
        await sheet.EvaluateAsync("s => s.scrollTop = 0");
        await Assertions.Expect(show).ToBeInViewportAsync(new() { Ratio = 1 });
        await show.ClickAsync();
        await Assertions.Expect(sheet).ToHaveCountAsync(0);
        await Assertions.Expect(page.GetByRole(AriaRole.List, new() { Name = "Games" }).GetByRole(AriaRole.Heading)).ToHaveTextAsync(["Nocount light"]);
    }

    /// <summary>#45: only the phone's Filters button shows a count, and the list already says what the filters in use show.</summary>
    [Fact]
    public async Task A_count_is_asked_for_only_when_a_choice_in_the_Filters_sheet_needs_one()
    {
        var before = app.Answers.Asked("/api/collection/count");
        var (page, sheet, show) = await FiltersOfTwoGamesAsync("Fewcounts");
        await Assertions.Expect(show).ToHaveTextAsync("Show 2 games");
        Assert.Equal(before, app.Answers.Asked("/api/collection/count"));
        await Complexity(sheet, "Light").ClickAsync();
        await Assertions.Expect(show).ToHaveTextAsync("Show 1 game");
        Assert.Equal(before + 1, app.Answers.Asked("/api/collection/count"));
        await sheet.GetByRole(AriaRole.Button, new() { Name = "Cancel" }).ClickAsync();

        // A desktop filter's own list has no count.
        await page.SetViewportSizeAsync(1280, 900);
        await ApplyFiltersAsync(page, phone: false, ("Complexity", "Light"));
        await Assertions.Expect(page.GetByRole(AriaRole.List, new() { Name = "Games" }).GetByRole(AriaRole.Heading)).ToHaveTextAsync(["Fewcounts light"]);
        Assert.Equal(before + 1, app.Answers.Asked("/api/collection/count"));
    }

    /// <summary>
    /// #45, Loading.dc.html: search and the filters work before the games are in. What is typed and chosen meanwhile is kept and
    /// is what the list then shows, and the slow first page never takes its place.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Search_and_the_filters_work_while_the_first_games_load(bool phone)
    {
        var tag = phone ? "Earlyphone" : "Earlydesk";
        var (signedIn, _, _) = await FiltersOfTwoGamesAsync(tag);
        var page = await signedIn.Context.NewPageAsync();
        if (!phone)
        {
            await page.SetViewportSizeAsync(1280, 900);
        }

        // The page as first sent, then the live page's own first read, held.
        var sent = app.Answers.Next("/api/collection");
        var held = app.Answers.Next("/api/collection");
        sent.Deliver();
        await page.GotoAsync(app.BaseUrl + "/collection");
        await held.WorkedOut;

        await Assertions.Expect(page.GetByText("Loading…", new() { Exact = true })).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("#co-name")).ToBeEnabledAsync();
        var names = page.GetByRole(AriaRole.List, new() { Name = "Games" }).GetByRole(AriaRole.Heading);
        await page.Locator("#co-name").FillAsync(tag);
        await Assertions.Expect(names).ToHaveTextAsync([$"{tag} heavy", $"{tag} light"]);

        held.Deliver();
        await page.WaitForTimeoutAsync(1000);
        await Assertions.Expect(page.Locator("#co-name")).ToHaveValueAsync(tag);
        await Assertions.Expect(names).ToHaveTextAsync([$"{tag} heavy", $"{tag} light"]);

        // A filter chosen while the first games load.
        sent = app.Answers.Next("/api/collection");
        held = app.Answers.Next("/api/collection");
        sent.Deliver();
        await page.GotoAsync(app.BaseUrl + $"/collection?name={tag}");
        await held.WorkedOut;
        await ApplyFiltersAsync(page, phone, ("Playing time", "Up to 60 min"));
        await Assertions.Expect(names).ToHaveTextAsync([$"{tag} light"]);
        held.Deliver();
        await page.WaitForTimeoutAsync(1000);
        await Assertions.Expect(names).ToHaveTextAsync([$"{tag} light"]);
    }

    /// <summary>
    /// #45: what the Owner and Mechanisms filters offer is asked for once, however many searches are made before it arrives, and
    /// again only when that read failed.
    /// </summary>
    [Fact]
    public async Task Searching_while_the_first_games_load_asks_for_the_filters_choices_once()
    {
        const string tag = "Oncechoices";
        var (signedIn, _, _) = await FiltersOfTwoGamesAsync(tag);
        var page = await signedIn.Context.NewPageAsync();
        await page.SetViewportSizeAsync(1280, 900);
        int Choices() => app.Answers.AskedWith("/api/collection", "includeOwners=true");
        var names = page.GetByRole(AriaRole.List, new() { Name = "Games" }).GetByRole(AriaRole.Heading);

        var sent = app.Answers.Next("/api/collection");
        var held = app.Answers.Next("/api/collection");
        sent.Deliver();
        await page.GotoAsync(app.BaseUrl + "/collection");
        await held.WorkedOut;
        var before = Choices();
        await page.Locator("#co-name").FillAsync(tag);
        await Assertions.Expect(names).ToHaveTextAsync([$"{tag} heavy", $"{tag} light"]);
        await page.Locator("#co-name").FillAsync($"{tag} l");
        await Assertions.Expect(names).ToHaveTextAsync([$"{tag} light"]);
        Assert.Equal(before, Choices());

        // They arrive with the first games, though a newer search is the one shown.
        held.Deliver();
        await ApplyFiltersAsync(page, phone: false, ("Owner", "Alex Organiser"));
        await Assertions.Expect(page.Locator(".co-filters").GetByRole(AriaRole.Button, new() { Name = "Owner: Alex Organiser ▾" })).ToBeVisibleAsync();
        Assert.Equal(before, Choices());

        // The read that asks for them fails: the next one asks again.
        sent = app.Answers.Next("/api/collection");
        var going = page.GotoAsync(app.BaseUrl + $"/collection?name={tag}");
        await sent.WorkedOut;
        app.Answers.RefuseNext("/api/collection", "Busy.");
        sent.Deliver();
        await going;
        await Assertions.Expect(page.GetByRole(AriaRole.Alert)).ToHaveTextAsync("Busy.");
        before = Choices();
        await page.Locator("#co-name").FillAsync($"{tag} h");
        await Assertions.Expect(names).ToHaveTextAsync([$"{tag} heavy"]);
        Assert.Equal(before + 1, Choices());
    }

    /// <summary>
    /// #45: the read that brings the owners' names fails after a newer search has been answered. They are asked for again, and
    /// until they are in, the count still says the list is filtered.
    /// </summary>
    [Fact]
    public async Task The_filters_choices_are_asked_for_again_when_their_read_fails_after_a_newer_search()
    {
        var (signedIn, _, _) = await FiltersOfTwoGamesAsync("Failedchoices");
        var page = await signedIn.Context.NewPageAsync();
        await page.SetViewportSizeAsync(1280, 900);
        await page.GotoAsync(app.BaseUrl + "/collection");
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        await ApplyFiltersAsync(page, phone: false, ("Owner", "Alex Organiser"));
        await Assertions.Expect(page.Locator(".sr-status")).ToContainTextAsync("Owner: Alex Organiser");

        var sent = app.Answers.Next("/api/collection");
        var held = app.Answers.Next("/api/collection");
        sent.Deliver();
        await page.GotoAsync(app.BaseUrl + "/collection");
        await held.WorkedOut;
        await page.Locator("#co-name").FillAsync("Failedchoices");
        await Assertions.Expect(page.Locator(".sr-status")).ToContainTextAsync("Failedchoices");
        await page.Locator("#co-name").FillAsync("");
        await Assertions.Expect(page.Locator(".sr-status")).Not.ToContainTextAsync("Failedchoices");
        await Assertions.Expect(page.Locator(".sr-status")).ToHaveTextAsync(new System.Text.RegularExpressions.Regex(@"^[\d,]+ of [\d,]+ games\.$"));

        held.Refuse("Busy.");
        await Assertions.Expect(page.Locator(".sr-status")).ToContainTextAsync("Owner: Alex Organiser");
        await Assertions.Expect(page.Locator(".co-filters").GetByRole(AriaRole.Button, new() { Name = "Owner: Alex Organiser ▾" })).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Alert)).ToHaveCountAsync(0);
    }

    /// <summary>#45: a filter by someone who is no longer among the owners is taken off, and the other filters stay.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_filter_by_someone_who_is_no_longer_an_owner_is_taken_off(bool phone)
    {
        var tag = phone ? "Goneownerphone" : "Goneownerdesk";
        var (signedIn, _, _) = await FiltersOfTwoGamesAsync(tag);
        var page = await signedIn.Context.NewPageAsync();
        if (!phone)
        {
            await page.SetViewportSizeAsync(1280, 900);
        }

        await page.GotoAsync(app.BaseUrl + $"/collection?name={tag}&complexity=Light&owner={Guid.NewGuid()}");
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.List, new() { Name = "Games" }).GetByRole(AriaRole.Heading)).ToHaveTextAsync([$"{tag} light"]);

        var filters = page.Locator(".co-filters");
        if (phone)
        {
            await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Filters · 1", Exact = true })).ToBeVisibleAsync();
            await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Remove Light" })).ToBeVisibleAsync();
        }
        else
        {
            var owner = filters.GetByRole(AriaRole.Button, new() { Name = "Owner ▾", Exact = true });
            await Assertions.Expect(owner).ToBeVisibleAsync();
            await Assertions.Expect(owner).Not.ToHaveClassAsync(new System.Text.RegularExpressions.Regex("np-on"));
        }
    }

    /// <summary>#45: a remembered or linked owner is shown by name or not yet, never as an id, while the names load.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task An_owner_filter_never_shows_an_id_while_the_first_games_load(bool phone)
    {
        var tag = phone ? "Namedphone" : "Nameddesk";
        var (signedIn, _, _) = await FiltersOfTwoGamesAsync(tag);
        var page = await signedIn.Context.NewPageAsync();
        if (!phone)
        {
            await page.SetViewportSizeAsync(1280, 900);
        }

        await page.GotoAsync(app.BaseUrl + "/collection");
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        await ApplyFiltersAsync(page, phone, ("Owner", "Alex Organiser"));
        await Assertions.Expect(page.Locator(".sr-status")).ToContainTextAsync("Owner: Alex Organiser");
        var alex = (await PersonAsync("Alex Organiser")).Value.ToString();
        var filters = page.Locator(".co-filters");

        // Remembered in this browser, with the live page's own first read held.
        var sent = app.Answers.Next("/api/collection");
        var held = app.Answers.Next("/api/collection");
        sent.Deliver();
        await page.GotoAsync(app.BaseUrl + "/collection");
        await held.WorkedOut;
        await Assertions.Expect(page.Locator("#co-name")).ToBeEnabledAsync();
        if (phone)
        {
            await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Filters · 1" })).ToBeVisibleAsync();
        }

        Assert.DoesNotContain(alex, await filters.InnerHTMLAsync(), StringComparison.OrdinalIgnoreCase);
        await MyPagesTests.Shot(page, $"collection-owner-loading-{(phone ? "phone" : "desktop")}.png");

        // A search answered before the names have arrived says the owner's name once they do.
        await page.Locator("#co-name").FillAsync(tag);
        await Assertions.Expect(page.GetByRole(AriaRole.List, new() { Name = "Games" }).GetByRole(AriaRole.Heading)).ToHaveCountAsync(2);
        Assert.DoesNotContain(alex, await filters.InnerHTMLAsync(), StringComparison.OrdinalIgnoreCase);
        held.Deliver();
        await Assertions.Expect(page.Locator(".sr-status")).ToContainTextAsync("Owner: Alex Organiser");
        await Assertions.Expect(phone
            ? page.GetByRole(AriaRole.Button, new() { Name = "Remove Alex Organiser" })
            : filters.GetByRole(AriaRole.Button, new() { Name = "Owner: Alex Organiser ▾" })).ToBeVisibleAsync();
    }

    private static ILocator Complexity(ILocator sheet, string choice) =>
        sheet.GetByRole(AriaRole.Group, new() { Name = "Complexity", Exact = true }).GetByRole(AriaRole.Button, new() { Name = choice, Exact = true });

    /// <summary>Collection on a phone, found by a word only two games have, one light and one heavy, with its Filters sheet open.</summary>
    private async Task<(IPage Page, ILocator Sheet, ILocator Show)> FiltersOfTwoGamesAsync(string tag)
    {
        var alex = await PersonAsync("Alex Organiser");
        using (var scope = app.Services.CreateScope())
        {
            var find = scope.ServiceProvider.GetRequiredService<IFindAGame>();
            await find.AddNotOnBggAsync(new OwnGameInput($"{tag} light", 2, 4, 30, Weight: 1.5m), alex, TestContext.Current.CancellationToken);
            await find.AddNotOnBggAsync(new OwnGameInput($"{tag} heavy", 2, 4, 90, Weight: 3.5m), alex, TestContext.Current.CancellationToken);
        }

        var page = await (await app.Browser.NewContextAsync(MyPagesTests.Size(phone: true))).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + "/collection");
        await page.GetByRole(AriaRole.Button, new() { Name = "Dana Player" }).ClickAsync();
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        await ClaimStep.AnswerNoneAsync(page, app.BaseUrl);
        await page.GotoAsync(app.BaseUrl + $"/collection?name={tag}");
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();

        await page.GetByRole(AriaRole.Button, new() { NameRegex = new System.Text.RegularExpressions.Regex("^Filters") }).ClickAsync();
        var sheet = page.GetByRole(AriaRole.Dialog, new() { Name = "Filters" });
        return (page, sheet, sheet.GetByRole(AriaRole.Button, new() { NameRegex = new System.Text.RegularExpressions.Regex("^Show ") }));
    }
}
