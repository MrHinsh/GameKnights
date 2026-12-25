using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// T217, T218, T229: navigation layout C (docs/design-canvas/shared/Navigation.dc.html). A short header
/// (Nights, Organise for organisers, Admin for system admins, the person's name as a Me menu), a side
/// menu inside Organise and Admin, and on a phone at most three bottom tabs with Admin under Me. Items
/// are hidden, not disabled, without the role, and the organiser and System admin pages refuse anyone
/// without it even when the address is typed.
/// </summary>
[Collection(AppCollection.Name)]
public class NavigationTests(RunningApp app)
{
    private static readonly (string Name, string Path, string Heading)[] OrganiseItems =
    [
        ("Organise", "/organiser", ""),
        ("Night control", "/organiser/nights", ""),
        ("Series", "/organiser/series", ""),
        ("Build tables", "/organiser/build-tables", ""),
        ("Members", "/organiser/members", "Members"),
        ("Policies", "/organiser/policies", ""),
        ("Club settings", "/organiser/club", ""),
        ("Audit trail", "/organiser/audit", ""),
    ];

    private async Task<IPage> SignInAsync(string who, string path, bool phone = false)
    {
        var options = phone
            ? new BrowserNewContextOptions { ViewportSize = new() { Width = 375, Height = 812 }, HasTouch = true, IsMobile = true }
            : new BrowserNewContextOptions { ViewportSize = new() { Width = 1280, Height = 900 } };
        var page = await (await app.Browser.NewContextAsync(options)).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + path);
        await page.GetByRole(AriaRole.Button, new() { Name = who }).ClickAsync();
        await Assertions.Expect(page.Locator("#main")).ToBeAttachedAsync();
        return page;
    }

    private static ILocator Header(IPage page) => page.GetByRole(AriaRole.Navigation, new() { Name = "Main" });

    private static ILocator Organise(IPage page) => page.GetByRole(AriaRole.Navigation, new() { Name = "Organise" });

    private static ILocator Tabs(IPage page) => page.GetByRole(AriaRole.Navigation, new() { Name = "Tabs" });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_signed_in_member_opens_Nights_and_is_never_asked_to_join_the_club(bool phone)
    {
        // Martin, 2026-12-10: Nights went to the night page and asked a signed-in person to "Join the club".
        // A signed-in account is already a member with a name (17.2, FR-055a).
        var page = await SignInAsync("Alex Organiser", "/organiser", phone);
        var nights = phone ? Tabs(page).GetByRole(AriaRole.Link, new() { Name = "Nights" }) : Header(page).GetByRole(AriaRole.Link, new() { Name = "Nights" });
        await nights.ClickAsync();
        await page.WaitForURLAsync(new System.Text.RegularExpressions.Regex("/n/"));
        await Assertions.Expect(page.Locator("#main")).ToBeAttachedAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Join name" })).ToHaveCountAsync(0);

        var first = page.Locator("a[href*='/nights/']:not([href*='#']):not([href*='/picks/'])").First;
        await first.ClickAsync();
        await page.WaitForURLAsync(new System.Text.RegularExpressions.Regex("/nights/"));
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Join name" })).ToHaveCountAsync(0);
        await Assertions.Expect(page.GetByText("on this device")).ToHaveCountAsync(0);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_person_who_picked_their_name_opens_a_night_as_you_and_is_never_asked_again(bool phone)
    {
        // Martin, 2026-12-10: "even after selecting 'this is me' to enter, it asked who I am again on the night page".
        var options = phone
            ? new BrowserNewContextOptions { ViewportSize = new() { Width = 375, Height = 812 }, HasTouch = true, IsMobile = true }
            : new BrowserNewContextOptions { ViewportSize = new() { Width = 1280, Height = 900 } };
        var page = await (await app.Browser.NewContextAsync(options)).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + app.ClubLinkPath);
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        // One name field (board 17d): two letters suggest club names; pick one and confirm it.
        await JoinStep.PickAsync(await JoinStep.NightsSheetAsync(page), phone ? "Gu" : "Ha", phone ? "Gus" : "Harper");
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Join name" })).ToHaveCountAsync(0);

        foreach (var reload in new[] { false, true })
        {
            if (reload)
            {
                // The night's page has no list of nights (board 1): the list is the club link (board 17).
                await page.GotoAsync(app.BaseUrl + app.ClubLinkPath);
            }

            var night = page.Locator("a[href*='/nights/']:not([href*='#']):not([href*='/picks/'])").First;
            var href = await night.GetAttributeAsync("href");
            if (reload)
            {
                await page.GotoAsync(app.BaseUrl + href);
            }
            else
            {
                await night.ClickAsync();
                await page.WaitForURLAsync(new System.Text.RegularExpressions.Regex("/nights/"));
            }

            await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
            await JoinStep.ShowPeopleAsync(page);
            await Assertions.Expect(page.Locator(".np-seg button").Filter(new() { HasTextRegex = new System.Text.RegularExpressions.Regex(@"^Who's coming \(\d+\)$") })).ToBeAttachedAsync();
            await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Join name" })).ToHaveCountAsync(0);
            await Assertions.Expect(page.Locator("#newname")).ToHaveCountAsync(0);
            await Assertions.Expect(page.Locator("#known")).ToHaveCountAsync(0);
            await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "That's me" })).ToHaveCountAsync(0);
            await Assertions.Expect(page.GetByText("on this device")).ToBeVisibleAsync();
        }

        // A night they aren't coming to yet: one click, and their row is marked "(you)".
        await page.GotoAsync(app.BaseUrl + app.ClubLinkPath);
        var other = await page.Locator("article").Filter(new() { Has = page.Locator(".nl-im-coming") }).Locator("a.nl-open").First.GetAttributeAsync("href");
        await page.GotoAsync(app.BaseUrl + other);
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        await Assertions.Expect(page.Locator("#newname")).ToHaveCountAsync(0);
        // Spec 101: "I'm coming" is always a button; it stays on the Night page and shows "You're coming ✓".
        var coming = page.Locator(".np-hero").GetByRole(AriaRole.Button, new() { Name = "I'm coming" });
        await Assertions.Expect(page.Locator(".np-hero").GetByRole(AriaRole.Link, new() { Name = "I'm coming" })).ToHaveCountAsync(0);
        await coming.ClickAsync();
        await Assertions.Expect(page.GetByText("You're coming ✓").First).ToBeVisibleAsync();
        Assert.DoesNotContain("/picks/", page.Url);

        await page.GotoAsync(app.BaseUrl + other);
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        await Assertions.Expect(page.Locator(".np-me:visible").First).ToContainTextAsync("You · ");
        await Assertions.Expect(coming).ToHaveCountAsync(0);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task With_two_active_nights_the_club_link_Home_and_Nights_show_the_list(bool phone)
    {
        // T230: the sample club has two active nights (voting on one, the Host call on the next), so every way in
        // shows the nights list rather than one night. One and none are covered in CurrentNightTests.
        var page = await SignInAsync("Dana Player", "/sign-in", phone);
        var nights = phone ? Tabs(page).GetByRole(AriaRole.Link, new() { Name = "Nights" }) : Header(page).GetByRole(AriaRole.Link, new() { Name = "Nights" });
        await nights.ClickAsync();
        await page.WaitForURLAsync(new System.Text.RegularExpressions.Regex("/n/[^/]+$"));
        await Assertions.Expect(page.GetByRole(AriaRole.List, new() { Name = "Open now" }).GetByRole(AriaRole.Article)).ToHaveCountAsync(2);

        var options = phone
            ? new BrowserNewContextOptions { ViewportSize = new() { Width = 375, Height = 812 }, HasTouch = true, IsMobile = true }
            : new BrowserNewContextOptions { ViewportSize = new() { Width = 1280, Height = 900 } };
        var visitor = await (await app.Browser.NewContextAsync(options)).NewPageAsync();
        await visitor.GotoAsync(app.BaseUrl + app.ClubLinkPath);
        await Assertions.Expect(visitor).ToHaveURLAsync(new System.Text.RegularExpressions.Regex("/n/[^/]+$"));
        await visitor.GotoAsync(app.BaseUrl + "/");
        await visitor.WaitForURLAsync(new System.Text.RegularExpressions.Regex("/n/[^/]+$"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Once_a_name_is_picked_the_club_link_shows_the_nights_with_nothing_left_loading(bool phone)
    {
        var options = phone
            ? new BrowserNewContextOptions { ViewportSize = new() { Width = 375, Height = 812 }, HasTouch = true, IsMobile = true }
            : new BrowserNewContextOptions { ViewportSize = new() { Width = 1280, Height = 900 } };
        var page = await (await app.Browser.NewContextAsync(options)).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + app.ClubLinkPath);
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();

        // Board 17 has no account tiles: sign-in is offered under the list.
        Assert.Contains("signin=1", await page.GetByText("Already have an account?").GetByRole(AriaRole.Link, new() { Name = "Sign in" }).GetAttributeAsync("href"));

        await JoinStep.PickAsync(await JoinStep.NightsSheetAsync(page), "Fr", "Frankie");
        await Assertions.Expect(page.GetByText("on this device")).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByText("Loading…")).ToHaveCountAsync(0);
        await page.ReloadAsync();
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        await Assertions.Expect(page.GetByText("Loading…")).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task A_plain_member_sees_Nights_and_Me_only_and_is_refused_on_organiser_and_admin_pages()
    {
        var page = await SignInAsync("Dana Player", "/sign-in");
        await Assertions.Expect(Header(page).GetByRole(AriaRole.Link)).ToHaveTextAsync(["Nights"]);
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Dana Player" })).ToBeVisibleAsync();
        await Assertions.Expect(Organise(page)).ToHaveCountAsync(0);

        foreach (var path in new[] { "/organiser", "/organiser/members", "/organiser/build-tables", "/organiser/club", "/organiser/audit", "/admin/theme", "/admin/email", "/admin/import", "/admin/export", "/admin/backups", "/admin/people" })
        {
            await page.GotoAsync(app.BaseUrl + path);
            await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Not for you" })).ToBeVisibleAsync();
            await Assertions.Expect(page.Locator("[data-refused=role]")).ToBeVisibleAsync();
        }

        // Nothing links the AI assistant page from a menu or a home tile (T218).
        await page.GotoAsync(app.BaseUrl + "/");
        await Assertions.Expect(page.Locator("a[href*='ai-assistant']")).ToHaveCountAsync(0);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_member_reaches_Collection_under_Nights_and_a_visitor_needs_the_club_link_or_to_sign_in(bool phone)
    {
        var page = await SignInAsync("Dana Player", "/sign-in", phone);
        var collection = phone
            ? page.GetByRole(AriaRole.Navigation, new() { Name = "Me" }).GetByRole(AriaRole.Link, new() { Name = "Collection" })
            : page.Locator("header.topbar a.areas-sub", new() { HasText = "Collection" });
        if (phone)
        {
            await Tabs(page).GetByRole(AriaRole.Button, new() { Name = "Me" }).TapAsync();
            await Assertions.Expect(page.Locator("header.topbar a.areas-sub", new() { HasText = "Collection" })).ToBeHiddenAsync();
        }

        await Assertions.Expect(collection).ToBeVisibleAsync();
        await Assertions.Expect(collection).ToHaveAttributeAsync("href", "/collection");
        await collection.ClickAsync();
        await page.WaitForURLAsync(new System.Text.RegularExpressions.Regex("/collection$"));
        if (!phone)
        {
            await Assertions.Expect(page.Locator("header.topbar a.areas-sub.active")).ToHaveTextAsync("Collection");
        }

        Assert.True(await page.EvaluateAsync<bool>("document.documentElement.scrollWidth <= innerWidth"), "The page scrolls sideways.");

        var visitor = await (await app.Browser.NewContextAsync(new() { ViewportSize = phone ? new() { Width = 375, Height = 812 } : new() { Width = 1280, Height = 900 } })).NewPageAsync();
        await visitor.GotoAsync(app.BaseUrl + "/");
        await Assertions.Expect(visitor.Locator("a[href='/collection']")).ToHaveCountAsync(0);
        await visitor.GotoAsync(app.BaseUrl + "/collection");
        await Assertions.Expect(visitor).ToHaveURLAsync(new System.Text.RegularExpressions.Regex("/sign-in"));

        // #113: once they hold the club link, Collection is in their menu and opens, and signing in goes by the link.
        await visitor.GotoAsync(app.BaseUrl + app.ClubLinkPath);
        await Assertions.Expect(visitor.Locator("[data-live=true]")).ToBeAttachedAsync();
        if (phone)
        {
            await Tabs(visitor).GetByRole(AriaRole.Button, new() { Name = "Me" }).ClickAsync();
        }

        var menu = phone ? visitor.GetByRole(AriaRole.Navigation, new() { Name = "Me" }) : visitor.Locator("header.topbar");
        await Assertions.Expect(menu.GetByRole(AriaRole.Link, new() { Name = "Sign in" })).ToHaveAttributeAsync("href", new System.Text.RegularExpressions.Regex("^/join/.+signin=1$"));
        await menu.GetByRole(AriaRole.Link, new() { Name = "Collection" }).ClickAsync();
        await visitor.WaitForURLAsync(new System.Text.RegularExpressions.Regex("/collection$"));
        await Assertions.Expect(visitor.GetByRole(AriaRole.Heading, new() { Name = "Collection", Level = 1 })).ToBeVisibleAsync();
        await Assertions.Expect(visitor.Locator("[role=alert]")).ToHaveCountAsync(0);

        // Signing in from that menu joins them to the club.
        if (phone)
        {
            await Tabs(visitor).GetByRole(AriaRole.Button, new() { Name = "Me" }).ClickAsync();
        }

        await menu.GetByRole(AriaRole.Link, new() { Name = "Sign in" }).ClickAsync();
        await visitor.GetByLabel("Email").FillAsync($"menu{phone}@example.test");
        await visitor.GetByLabel("Name").FillAsync($"Menu{phone}");
        await visitor.GetByRole(AriaRole.Button, new() { Name = "Sign in" }).ClickAsync();
        await Assertions.Expect(visitor.GetByText("Welcome, you've joined the club.")).ToBeVisibleAsync();
    }

    [Fact]
    public async Task Signing_in_by_an_old_club_link_signs_in_and_joins_nobody()
    {
        var page = await (await app.Browser.NewContextAsync()).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + "/join/an-old-link?signin=1");
        await page.GetByLabel("Email").FillAsync("old.link@example.test");
        await page.GetByLabel("Name").FillAsync("Old Link");
        await page.GetByRole(AriaRole.Button, new() { Name = "Sign in" }).ClickAsync();
        await page.WaitForURLAsync(new System.Text.RegularExpressions.Regex("^" + System.Text.RegularExpressions.Regex.Escape(app.BaseUrl) + "/?$"));
        await Assertions.Expect(page.GetByText("Welcome, you've joined the club.")).ToHaveCountAsync(0);
        Assert.Equal(403, (await page.APIRequest.GetAsync(app.BaseUrl + "/api/collection")).Status);
    }

    [Fact]
    public async Task An_organiser_who_is_not_a_system_admin_is_refused_on_admin_pages_and_has_no_Admin_link()
    {
        var page = await SignInAsync("Blair Organiser", "/admin/theme");
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Not for you" })).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("[data-refused=role]")).ToContainTextAsync("system admins only");
        await Assertions.Expect(Header(page).GetByRole(AriaRole.Link)).ToHaveTextAsync(["Nights", "Organise"]);
    }

    [Fact]
    public async Task An_organiser_reaches_every_Organise_page_from_the_side_menu_with_the_current_one_marked()
    {
        var page = await SignInAsync("Alex Organiser", "/organiser");
        await Assertions.Expect(Header(page).GetByRole(AriaRole.Link)).ToHaveTextAsync(["Nights", "Organise", "Admin"]);
        await Assertions.Expect(Organise(page).GetByRole(AriaRole.Link)).ToHaveTextAsync(OrganiseItems.Select(i => i.Name).ToArray());
        await Assertions.Expect(Tabs(page)).ToBeHiddenAsync();

        foreach (var (name, path, heading) in OrganiseItems)
        {
            await Organise(page).GetByRole(AriaRole.Link, new() { Name = name, Exact = true }).ClickAsync();
            await page.WaitForURLAsync(app.BaseUrl + path);
            // Organise itself draws only "← Back to Home"; the pages under it carry the crumb.
            if (path == "/organiser") { await Assertions.Expect(page.Locator(".crumb")).ToHaveCountAsync(0); } else { await Assertions.Expect(page.Locator(".crumb")).ToHaveTextAsync("Organise › " + name); }
            await Assertions.Expect(Organise(page).GetByRole(AriaRole.Link, new() { Name = name, Exact = true })).ToHaveClassAsync(new System.Text.RegularExpressions.Regex("active"));
            if (heading != "")
            {
                await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = heading, Exact = true })).ToBeVisibleAsync();
            }
        }

        // Outside Organise the side menu is not shown.
        await page.GotoAsync(app.BaseUrl + "/me/channels");
        await Assertions.Expect(Organise(page)).ToBeHiddenAsync();
    }

    [Fact]
    public async Task The_system_admin_reaches_Theme_and_Email_from_the_Admin_side_menu()
    {
        var page = await SignInAsync("Alex Organiser", "/organiser");
        await Header(page).GetByRole(AriaRole.Link, new() { Name = "Admin" }).ClickAsync();
        await page.WaitForURLAsync(app.BaseUrl + "/admin/theme");
        var admin = page.GetByRole(AriaRole.Navigation, new() { Name = "Admin" });
        await Assertions.Expect(admin.GetByRole(AriaRole.Link)).ToHaveTextAsync(["Theme", "Email", "Import", "Export", "Backups", "System admins"]);
        await admin.GetByRole(AriaRole.Link, new() { Name = "Email" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Email", Level = 1 })).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator(".crumb")).ToHaveTextAsync("Admin › Email");
    }

    [Fact]
    public async Task On_a_phone_a_plain_member_has_two_tabs_and_signs_out_from_Me()
    {
        var page = await SignInAsync("Dana Player", "/sign-in", phone: true);
        var tabs = Tabs(page);
        await Assertions.Expect(tabs.Locator("a, button")).ToHaveTextAsync(["Nights", "Me"]);
        await Assertions.Expect(Header(page)).ToBeHiddenAsync();
        Assert.True(await page.EvaluateAsync<bool>("document.documentElement.scrollWidth <= innerWidth"));

        await tabs.GetByRole(AriaRole.Button, new() { Name = "Me" }).TapAsync();
        var me = page.GetByRole(AriaRole.Navigation, new() { Name = "Me" });
        await Assertions.Expect(me.GetByRole(AriaRole.Button, new() { Name = "Sign out" })).ToBeInViewportAsync();
        await Assertions.Expect(me.GetByRole(AriaRole.Link, new() { Name = "Admin" })).ToBeHiddenAsync();
    }

    /// <summary>
    /// Signing out lands on the plain home page, even on a browser that came through the club link before:
    /// it is not sent on to the club's nights (hand test of 445c13e).
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Signing_out_lands_on_the_plain_home_page_not_the_club_link(bool phone)
    {
        var page = await SignInAsync("Dana Player", "/sign-in", phone);
        await page.GotoAsync(app.BaseUrl + app.ClubLinkPath);
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();

        if (phone)
        {
            await Tabs(page).GetByRole(AriaRole.Button, new() { Name = "Me" }).TapAsync();
        }
        else
        {
            await page.Locator(".me-toggle").First.ClickAsync();
        }

        await page.GetByRole(AriaRole.Navigation, new() { Name = "Me" }).GetByRole(AriaRole.Button, new() { Name = "Sign out" }).ClickAsync();
        await page.WaitForURLAsync(app.BaseUrl + "/");
        await Assertions.Expect(page.GetByRole(AriaRole.Link, new() { Name = "Sign in" }).First).ToBeVisibleAsync();
        await page.WaitForTimeoutAsync(1000);
        Assert.Equal(app.BaseUrl + "/", page.Url);
        await page.ReloadAsync();
        await page.WaitForTimeoutAsync(1000);
        Assert.Equal(app.BaseUrl + "/", page.Url);
    }

    [Fact]
    public async Task On_a_phone_an_organiser_has_three_tabs_every_Organise_item_can_be_tapped_and_Admin_is_under_Me()
    {
        var page = await SignInAsync("Alex Organiser", "/organiser", phone: true);
        var tabs = Tabs(page);
        await Assertions.Expect(tabs.Locator("a, button")).ToHaveTextAsync(["Nights", "Organise", "Me"]);
        await Assertions.Expect(Organise(page)).ToBeHiddenAsync();

        foreach (var (name, path, _) in OrganiseItems)
        {
            await tabs.GetByRole(AriaRole.Button, new() { Name = "Organise" }).TapAsync();
            var link = Organise(page).GetByRole(AriaRole.Link, new() { Name = name, Exact = true });
            await Assertions.Expect(link).ToBeInViewportAsync();
            var box = await link.BoundingBoxAsync();
            Assert.True(box is { Height: >= 44 }, $"{name} is {box?.Height}px tall; a tap target needs 44px.");
            await link.TapAsync();
            await page.WaitForURLAsync(app.BaseUrl + path);
            await Assertions.Expect(Organise(page)).ToBeHiddenAsync();
        }

        await tabs.GetByRole(AriaRole.Button, new() { Name = "Me" }).TapAsync();
        await page.GetByRole(AriaRole.Navigation, new() { Name = "Me" }).GetByRole(AriaRole.Link, new() { Name = "Admin" }).TapAsync();
        await page.WaitForURLAsync(app.BaseUrl + "/admin/theme");
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Club theme" })).ToBeVisibleAsync();
    }

    [Fact]
    public async Task After_series_and_then_one_off_night_the_menu_links_and_back_still_work()
    {
        var page = await SignInAsync("Alex Organiser", "/organiser/nights", phone: true);
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();

        await page.Locator(".page-head").GetByRole(AriaRole.Link, new() { Name = "Series" }).TapAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Game night series" })).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();

        await page.Locator(".page-head").GetByRole(AriaRole.Link, new() { Name = "New night" }).TapAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "New night" })).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();

        // The form's fields sit under each other at their own height, not 12rem apart.
        var name = await page.GetByLabel("Name").BoundingBoxAsync();
        var date = await page.GetByLabel("Date", new() { Exact = true }).BoundingBoxAsync();
        Assert.True(date!.Y - name!.Y < 120, $"Name and Date are {date.Y - name.Y}px apart.");

        await Tabs(page).GetByRole(AriaRole.Button, new() { Name = "Organise" }).TapAsync();
        await Organise(page).GetByRole(AriaRole.Link, new() { Name = "Members", Exact = true }).TapAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Members", Exact = true })).ToBeVisibleAsync();

        await page.GoBackAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "New night" })).ToBeVisibleAsync();
        await page.GoBackAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Game night series" })).ToBeVisibleAsync();
    }
}
