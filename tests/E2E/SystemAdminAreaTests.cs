using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// T191, T192, T212, T229 (FR-050; NM-1, NM-3): the System admin area. The person who ran first run (Alex)
/// sees "Admin" in the header and reaches Theme and Email setup at /admin/theme and /admin/email. Another
/// organiser (Blair) sees no Admin link and is refused there. Email is not in the Organise menu.
/// </summary>
[Collection(AppCollection.Name)]
public class SystemAdminAreaTests(RunningApp app)
{
    [Fact]
    public async Task The_system_admin_opens_Theme_and_Email_from_the_Admin_link()
    {
        var page = await (await app.Browser.NewContextAsync()).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + "/organiser");
        await page.GetByRole(AriaRole.Button, new() { Name = "Alex Organiser" }).ClickAsync();
        var header = page.GetByRole(AriaRole.Navigation, new() { Name = "Main" });
        await Assertions.Expect(header.GetByRole(AriaRole.Link, new() { Name = "Admin" })).ToBeVisibleAsync();

        var organise = page.GetByRole(AriaRole.Navigation, new() { Name = "Organise" });
        await Assertions.Expect(organise.GetByRole(AriaRole.Link, new() { Name = "Email" })).ToHaveCountAsync(0);

        await header.GetByRole(AriaRole.Link, new() { Name = "Admin" }).ClickAsync();
        var admin = page.GetByRole(AriaRole.Navigation, new() { Name = "Admin" });
        await admin.GetByRole(AriaRole.Link, new() { Name = "Email" }).ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(new System.Text.RegularExpressions.Regex("/admin/email$"));
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Email", Level = 1 })).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Alert)).ToHaveCountAsync(0);

        await admin.GetByRole(AriaRole.Link, new() { Name = "Theme" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Club theme" })).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Group, new() { Name = "Theme for", Exact = false })).ToBeVisibleAsync();
    }

    [Fact]
    public async Task Another_organiser_has_no_Admin_link_and_is_refused_in_the_area()
    {
        var page = await (await app.Browser.NewContextAsync()).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + "/admin/theme");
        await page.GetByRole(AriaRole.Button, new() { Name = "Blair Organiser" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Not for you" })).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Club theme" })).ToHaveCountAsync(0);
        await Assertions.Expect(page.GetByRole(AriaRole.Navigation, new() { Name = "Main" }).GetByRole(AriaRole.Link, new() { Name = "Admin" })).ToHaveCountAsync(0);
        await Assertions.Expect(page.GetByRole(AriaRole.Navigation, new() { Name = "Main" }).GetByRole(AriaRole.Link, new() { Name = "Organise" })).ToHaveCountAsync(1);
    }
}
