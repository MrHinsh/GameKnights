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
}
