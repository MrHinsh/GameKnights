using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// FR-027b (T251, board 22 v3): My account shows the sign-in read only, and the member changes their
/// notifications email, clears it to see that they get no emails, and sets it again, at 1280 and 375.
/// </summary>
[Collection(AppCollection.Name)]
public class NotificationsEmailTests(RunningApp app)
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_member_sees_their_sign_in_and_changes_clears_and_sets_their_notifications_email(bool phone)
    {
        var page = await (await app.Browser.NewContextAsync(MyPagesTests.Size(phone))).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + "/me");
        await page.GetByRole(AriaRole.Button, new() { Name = "Dana Player" }).ClickAsync();
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();

        // The sign-in, read only: no field to change it.
        var signIn = page.GetByRole(AriaRole.Region, new() { Name = "Sign-in" });
        await Assertions.Expect(signIn.Locator("[data-signin]")).ToHaveTextAsync(new Regex("^Signed in with .+ as .+@.+$"));
        await Assertions.Expect(signIn.Locator("input")).ToHaveCountAsync(0);

        var form = page.GetByRole(AriaRole.Region, new() { Name = "Notifications email" });
        var field = form.GetByLabel("Send the club's emails to");
        var original = await field.InputValueAsync();
        var bar = page.GetByRole(AriaRole.Region, new() { Name = "Unsaved changes" });
        var save = bar.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true });
        await MyPagesTests.NoSideScrollAsync(page);
        await MyPagesTests.Shot(page, phone ? "me-v3-phone-375.png" : "me-v3-desktop-1280.png");

        try
        {
            // A malformed address is refused.
            await field.FillAsync("not an email");
            await save.ClickAsync();
            await Assertions.Expect(bar).ToContainTextAsync("Enter an email address");

            // Change it: kept after a reload.
            var changed = phone ? "dana.phone@example.net" : "dana.desk@example.net";
            await field.FillAsync(changed);
            await save.ClickAsync();
            await Assertions.Expect(page.Locator(".sr-status")).ToHaveTextAsync("Your account is saved.");
            await page.ReloadAsync();
            await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
            await Assertions.Expect(field).ToHaveValueAsync(changed);
            await Assertions.Expect(form.Locator("[data-state]")).ToContainTextAsync(changed);

            // Clear it: the page says no emails will come.
            await field.FillAsync("");
            await save.ClickAsync();
            var none = form.Locator("[data-state=none]");
            await Assertions.Expect(none).ToContainTextAsync("No notifications email.");
            await Assertions.Expect(none).ToContainTextAsync("You won't get any emails from the club until you add one.");
            await MyPagesTests.NoSideScrollAsync(page);
            await MyPagesTests.Shot(page, phone ? "me-v3-none-phone-375.png" : "me-v3-none-desktop-1280.png");

            // Set it again.
            await field.FillAsync(changed);
            await save.ClickAsync();
            await Assertions.Expect(form.Locator("[data-state=none]")).ToHaveCountAsync(0);
            await Assertions.Expect(form.Locator("[data-state]")).ToContainTextAsync(changed);
        }
        finally
        {
            await field.FillAsync(original);
            if (await save.IsVisibleAsync())
            {
                await save.ClickAsync();
                await Assertions.Expect(field).ToHaveValueAsync(original);
            }
        }
    }
}
