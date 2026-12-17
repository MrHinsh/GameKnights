using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// Story 4: a new person opens the club link, chooses "Sign in instead", signs in (the development sign-in stands in for the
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

        // A new person with an account: the club link asks only for a name; they choose "Sign in instead", then join.
        var robin = await (await app.Browser.NewContextAsync()).NewPageAsync();
        await robin.GotoAsync(clubLink);
        await robin.GetByRole(AriaRole.Link, new() { Name = "Sign in instead" }).ClickAsync();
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
        var join = page.Locator(".nl-join");
        await join.GetByRole(AriaRole.Combobox, new() { Name = "Your name" }).FillAsync("tw");
        var names = join.GetByRole(AriaRole.Listbox, new() { Name = "Names in the club" }).GetByRole(AriaRole.Option);
        await Assertions.Expect(names.Filter(new() { HasText = "Twyla Amesbury" })).ToHaveCountAsync(1);
        Assert.InRange(await names.CountAsync(), 3, 6); // at most 5 names, then "I'm new: join as …"
        await Assertions.Expect(names.Last).ToContainTextAsync("I'm new: join as");
        foreach (var label in (await names.AllInnerTextsAsync()).SkipLast(1))
        {
            Assert.Matches(@"^\S.*?(\s*last came \d{1,2} [A-Z][a-z]{2,3})?$", label.Trim());
        }

        await names.Filter(new() { HasText = "Twyla Amesbury" }).ClickAsync();
        await Assertions.Expect(join.GetByRole(AriaRole.Group, new() { Name = "Join as Twyla Amesbury?" })).ToBeVisibleAsync();
        await join.GetByRole(AriaRole.Button, new() { Name = "That's me" }).ClickAsync();
        await Assertions.Expect(page.GetByText("You're Twyla Amesbury on this device.")).ToBeVisibleAsync();
        await page.ReloadAsync();
        await Assertions.Expect(page.GetByText("You're Twyla Amesbury on this device.")).ToBeVisibleAsync();
    }}
