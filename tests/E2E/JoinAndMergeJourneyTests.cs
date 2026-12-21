using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// Story 4: a new person opens the club link, chooses "Sign in", signs in (the development sign-in stands in for the
/// identity provider's email code) and joins; an organiser adds a name-only member and merges them into
/// that account.
/// </summary>
[Collection(AppCollection.Name)]
public class JoinAndMergeJourneyTests(RunningApp app)
{
    [Fact]
    public async Task A_new_person_joins_through_the_club_link_and_an_organiser_merges_a_name_only_member_into_them()
    {
        var organiser = await (await app.Browser.NewContextAsync()).NewPageAsync();
        await organiser.GotoAsync(app.BaseUrl + "/organiser/members");
        await organiser.GetByRole(AriaRole.Button, new() { Name = "Alex Organiser" }).ClickAsync();
        await Assertions.Expect(organiser.Locator("[data-live=true]")).ToBeAttachedAsync();
        var clubLink = await organiser.GetByRole(AriaRole.Textbox, new() { Name = "Club link", Exact = true }).InputValueAsync();

        // A new person with an account: the club link asks only for a name; they choose "Sign in", then join.
        var robin = await (await app.Browser.NewContextAsync()).NewPageAsync();
        await robin.GotoAsync(clubLink);
        await robin.GetByText("Already have an account?").GetByRole(AriaRole.Link, new() { Name = "Sign in" }).ClickAsync();
        await robin.GetByLabel("Email").FillAsync("robin@example.com");
        await robin.GetByLabel("Name").FillAsync("Robin Rookie");
        await robin.GetByRole(AriaRole.Button, new() { Name = "Sign in" }).ClickAsync();
        await Assertions.Expect(robin.GetByText("Welcome, you've joined the club.")).ToBeVisibleAsync();
        await Assertions.Expect(robin.GetByRole(AriaRole.Link, new() { Name = "Host games" })).ToBeVisibleAsync();

        // The organiser adds a name-only member, then merges them into Robin's account.
        await organiser.ReloadAsync();
        await Assertions.Expect(organiser.Locator("[data-live=true]")).ToBeAttachedAsync();
        await organiser.GetByLabel("Add a name-only member").FillAsync("Mo Merge");
        await organiser.GetByRole(AriaRole.Button, new() { Name = "Add", Exact = true }).ClickAsync();
        var nameOnly = organiser.GetByRole(AriaRole.List, new() { Name = "Name-only members" });
        await Assertions.Expect(nameOnly).ToContainTextAsync("Mo Merge");

        await organiser.GetByLabel("Account to merge Mo Merge into").SelectOptionAsync(new SelectOptionValue { Label = "Robin Rookie" });
        await organiser.GetByRole(AriaRole.Button, new() { Name = "Merge Mo Merge" }).ClickAsync();
        await Assertions.Expect(organiser.GetByRole(AriaRole.Group, new() { Name = "Confirm merge" })).ToContainTextAsync("This can't be undone.");
        await organiser.GetByRole(AriaRole.Button, new() { Name = "Yes, merge" }).ClickAsync();

        await Assertions.Expect(nameOnly).Not.ToContainTextAsync("Mo Merge");
        await Assertions.Expect(organiser.GetByRole(AriaRole.List, new() { Name = "Account holders" })).ToContainTextAsync(new System.Text.RegularExpressions.Regex("Robin Rookie\\s*(New)?\\s*Member"));
    }

    [Fact]
    public async Task Joining_with_one_name_field_suggests_club_names_from_two_letters_and_one_tap_joins_the_right_person()
    {
        // Board 17d (FR-314-1, FR-101-4): two letters list at most 5 club names, each with "last came {date}" if they came before;
        // picking one and confirming joins as that person, by id, so two whose names start alike stay distinct.
        var link = app.ClubLinkPath.Split('/')[^1];
        using (var http = new HttpClient { BaseAddress = new Uri(app.BaseUrl) })
        {
            foreach (var name in new[] { "Twyla Ames", "Twyla Amesbury" })
            {
                using var _ = await http.PostAsync(new Uri($"/api/n/{link}/people", UriKind.Relative), System.Net.Http.Json.JsonContent.Create(new { name }), TestContext.Current.CancellationToken);
            }
        }

        var page = await (await app.Browser.NewContextAsync(MyPagesTests.Size(phone: true))).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + app.ClubLinkPath);
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        var join = await JoinStep.NightsSheetAsync(page);
        var field = join.GetByRole(AriaRole.Combobox, new() { Name = "Your name" });
        await Assertions.Expect(field).ToHaveAttributeAsync("placeholder", "e.g. Sam P");

        // One letter: no list yet, just "Keep typing…" (board 17d).
        await field.FillAsync("t");
        await Assertions.Expect(join.GetByText("Keep typing…")).ToBeVisibleAsync();
        await Assertions.Expect(join.GetByRole(AriaRole.Listbox)).ToHaveCountAsync(0);

        await field.FillAsync("tw");
        var names = join.GetByRole(AriaRole.Listbox, new() { Name = "Names in the club" }).GetByRole(AriaRole.Option);
        await Assertions.Expect(names.Filter(new() { HasText = "Twyla Amesbury" })).ToHaveCountAsync(1);
        Assert.InRange(await names.CountAsync(), 3, 6); // at most 5 names, then "I'm new: join as …"
        await Assertions.Expect(names.Last).ToContainTextAsync("I'm new: join as");
        foreach (var label in (await names.AllInnerTextsAsync()).SkipLast(1))
        {
            Assert.Matches(@"^\S.*?(\s*last came \d{1,2} [A-Z][a-z]{2,3})?$", label.Trim());
        }

        await Assertions.Expect(join.GetByText(new System.Text.RegularExpressions.Regex(@"^\d names? in the club match$"))).ToBeVisibleAsync();

        // The board's text shows once, and nothing undrawn.
        await Assertions.Expect(page.GetByText("No account needed. Start typing your name; if you've been before, pick it.")).ToHaveCountAsync(1);
        await Assertions.Expect(page.GetByText("Signing in only protects")).ToHaveCountAsync(0);

        // Escape closes the list.
        await field.PressAsync("Escape");
        await Assertions.Expect(join.GetByRole(AriaRole.Listbox)).ToHaveCountAsync(0);

        // An exact existing name with "I'm new" does not add a second one: it asks.
        await field.FillAsync("Twyla Ames");
        await names.Last.ClickAsync();
        await Assertions.Expect(join.GetByText("There's already a Twyla Ames.", new() { Exact = false })).ToBeVisibleAsync();
        await join.GetByRole(AriaRole.Button, new() { Name = "I'll change my name" }).ClickAsync();
        await Assertions.Expect(field).ToBeFocusedAsync();

        // Picking a name asks once; "Not me" goes back to the field.
        await field.FillAsync("tw");
        await names.Filter(new() { HasText = "Twyla Amesbury" }).ClickAsync();
        await Assertions.Expect(join.GetByText("Join as Twyla Amesbury?")).ToBeVisibleAsync();
        await join.GetByRole(AriaRole.Button, new() { Name = "Not me" }).ClickAsync();
        await Assertions.Expect(field).ToBeFocusedAsync();
        await field.FillAsync("tw");
        await names.Filter(new() { HasText = "Twyla Amesbury" }).ClickAsync();
        await join.GetByRole(AriaRole.Button, new() { Name = "That's me" }).ClickAsync();
        await Assertions.Expect(page.GetByText("You're Twyla Amesbury on this device.")).ToBeVisibleAsync();
        await page.ReloadAsync();
        await Assertions.Expect(page.GetByText("You're Twyla Amesbury on this device.")).ToBeVisibleAsync();
    }

    /// <summary>Board 17d at 320, 390 and 1280: every drawn state stays inside the viewport. Set ORG_SHOTS to keep screenshots.</summary>
    [Theory]
    [InlineData(320, 700)]
    [InlineData(390, 844)]
    [InlineData(1280, 900)]
    public async Task Join_name_matches_board_17d_without_overflow(int width, int height)
    {
        var link = app.ClubLinkPath.Split('/')[^1];
        using (var http = new HttpClient { BaseAddress = new Uri(app.BaseUrl) })
        {
            using var _ = await http.PostAsync(new Uri($"/api/n/{link}/people", UriKind.Relative), System.Net.Http.Json.JsonContent.Create(new { name = "Twyla Ames" }), TestContext.Current.CancellationToken);
        }

        var page = await (await app.Browser.NewContextAsync(new() { ViewportSize = new() { Width = width, Height = height } })).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + app.ClubLinkPath);
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        var join = await JoinStep.NightsSheetAsync(page);
        var field = join.GetByRole(AriaRole.Combobox, new() { Name = "Your name" });
        var options = join.GetByRole(AriaRole.Option);

        async Task Shot(string state)
        {
            var overflow = await page.EvaluateAsync<string[]>("() => [...document.querySelectorAll('body *')].filter(e => e.getBoundingClientRect().right > document.documentElement.clientWidth + 0.5).map(e => e.tagName + '.' + e.className)");
            Assert.True(overflow.Length == 0, $"{state}: past the right edge: {string.Join(", ", overflow)}");
            if (Environment.GetEnvironmentVariable("ORG_SHOTS") is { Length: > 0 } folder)
            {
                await page.ScreenshotAsync(new() { Path = Path.Combine(folder, $"JoinName-{state}-{width}.png"), FullPage = true });
            }
        }

        await Shot("empty");
        await field.FillAsync("t");
        await Assertions.Expect(join.GetByText("Keep typing…")).ToBeVisibleAsync();
        await Shot("one-letter");
        await field.FillAsync("Twyla Ames");
        await Assertions.Expect(join.GetByText(new System.Text.RegularExpressions.Regex(@"in the club match$"))).ToBeVisibleAsync();
        await Shot("suggestions");
        await options.Last.ClickAsync();
        await Assertions.Expect(join.GetByText("There's already a Twyla Ames.", new() { Exact = false })).ToBeVisibleAsync();
        await Shot("already");
        await field.FillAsync("Twyla Ames");
        await options.Filter(new() { HasTextRegex = new System.Text.RegularExpressions.Regex("^Twyla Ames(\\s*last came.*)?$") }).First.ClickAsync();
        await Assertions.Expect(join.GetByText("Join as Twyla Ames?")).ToBeVisibleAsync();
        await Shot("confirm");
    }}
