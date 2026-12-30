using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// The shared save bar (board S1, T307, FR-307-1): hidden until something changes, then "n unsaved changes" with Cancel
/// and Save at the bottom of the screen; "Changed" beside each edited setting; Save shows "Saved ✓" and hides; leaving
/// with changes asks "Leave without saving?" with Cancel and Leave. Each page S1 lists uses it and keeps no Save of its
/// own. Set SAVEBAR_AUDIT to a folder to keep the build beside the board at 390, 1280 and 320 px.
/// </summary>
public class SaveBarJourneyTests(OwnClubApp app) : IClassFixture<OwnClubApp>
{
    private static ILocator Bar(IPage page) => page.GetByRole(AriaRole.Region, new() { Name = "Unsaved changes" });

    /// <summary>
    /// The browser has been told to ask before the page is left. The bar is drawn a moment before that, so leaving as soon as it
    /// shows could go without asking (#115). The page is padded for the bar in the same step.
    /// </summary>
    private static Task AsksBeforeLeavingAsync(IPage page) => Assertions.Expect(page.Locator("html.save-bar-on")).ToHaveCountAsync(1);

    /// <summary>The browser has been told there is nothing left to ask about.</summary>
    private static Task LeavesWithoutAskingAsync(IPage page) => Assertions.Expect(page.Locator("html.save-bar-on")).ToHaveCountAsync(0);

    [Theory]
    [InlineData(390, 844)]
    [InlineData(1280, 900)]
    public async Task The_bar_appears_on_a_change_counts_it_marks_it_and_goes_when_the_change_is_put_back(int width, int height)
    {
        var page = await app.OrganiserAtAsync("/organiser/policies", "/organiser/policies");
        await page.SetViewportSizeAsync(width, height);
        var bar = Bar(page);
        var rule = page.GetByLabel("Keep-apart pairs", new() { Exact = false }).First;

        await Assertions.Expect(bar).ToBeHiddenAsync();
        await Assertions.Expect(page.Locator(".changed-mark")).ToHaveCountAsync(0);

        var was = await rule.IsCheckedAsync();
        await rule.SetCheckedAsync(!was);
        await Assertions.Expect(bar).ToBeVisibleAsync();
        await Assertions.Expect(bar).ToContainTextAsync("1 unsaved change");
        await Assertions.Expect(page.Locator(".changed-mark")).ToHaveCountAsync(1);
        await Assertions.Expect(page.Locator(".changed-mark")).ToHaveTextAsync("Changed");
        await Assertions.Expect(bar.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true })).ToBeInViewportAsync();
        await Assertions.Expect(bar.GetByRole(AriaRole.Button, new() { Name = "Cancel" })).ToBeInViewportAsync();

        // Changing it back counts down, and the bar goes.
        await rule.SetCheckedAsync(was);
        await Assertions.Expect(bar).ToBeHiddenAsync();
        await Assertions.Expect(page.Locator(".changed-mark")).ToHaveCountAsync(0);

        // Cancel puts every change back.
        await rule.SetCheckedAsync(!was);
        await bar.GetByRole(AriaRole.Button, new() { Name = "Cancel" }).ClickAsync();
        await Assertions.Expect(bar).ToBeHiddenAsync();
        await Assertions.Expect(rule).ToBeCheckedAsync(new() { Checked = was });
        await NoSidewaysScrollAsync(page);
    }

    [Fact]
    public async Task Save_shows_saved_and_hides_and_the_change_is_kept()
    {
        var page = await app.OrganiserAtAsync("/admin/backups", "/admin/backups");
        await page.SetViewportSizeAsync(390, 844);
        var bar = Bar(page);
        var keep = page.GetByLabel("Keep for (days)", new() { Exact = false });
        var was = await keep.InputValueAsync();
        await keep.FillAsync(was == "21" ? "22" : "21");
        await Assertions.Expect(bar).ToContainTextAsync("1 unsaved change");

        await bar.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).ClickAsync();
        await Assertions.Expect(bar).ToContainTextAsync("Saved ✓");
        await Assertions.Expect(bar.GetByRole(AriaRole.Button)).ToHaveCountAsync(0);
        await Assertions.Expect(bar).ToBeHiddenAsync(new() { Timeout = 5000 });
        await page.ReloadAsync();
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        await Assertions.Expect(page.GetByLabel("Keep for (days)", new() { Exact = false })).Not.ToHaveValueAsync(was);
    }

    [Fact]
    public async Task On_a_phone_the_field_just_edited_stays_clear_of_the_bar()
    {
        var page = await app.OrganiserAtAsync("/admin/backups", "/admin/backups");
        await page.SetViewportSizeAsync(375, 667);
        var bar = Bar(page);
        var keep = page.GetByLabel("Keep for (days)", new() { Exact = false });
        var was = await keep.InputValueAsync();
        await keep.FillAsync(was == "21" ? "22" : "21");
        await Assertions.Expect(bar).ToBeVisibleAsync();

        // The page foot is padded by the bar's height while it shows (board S1: fields scroll clear of it).
        await page.WaitForFunctionAsync(
            "() => parseFloat(getComputedStyle(document.body).paddingBottom) >= document.querySelector('.save-bar').offsetHeight - 1",
            null, new() { Timeout = 5000 });

        // The field just edited is not under the bar.
        await page.WaitForFunctionAsync(
            "() => { const f = document.activeElement, b = document.querySelector('.save-bar'); return f && f.getBoundingClientRect().bottom <= b.getBoundingClientRect().top; }");
        await bar.GetByRole(AriaRole.Button, new() { Name = "Cancel" }).ClickAsync();
        await Assertions.Expect(bar).ToBeHiddenAsync();
    }

    [Fact]
    public async Task A_failed_save_keeps_the_bar_open_with_the_reason_and_nothing_is_lost()
    {
        var page = await app.OrganiserAtAsync("/admin/email", "/admin/email");
        await page.SetViewportSizeAsync(390, 844);
        var bar = Bar(page);
        await page.GetByLabel("Send from", new() { Exact = false }).FillAsync("not an address");
        await page.GetByLabel("Email is on", new() { Exact = false }).SetCheckedAsync(true);
        await bar.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).ClickAsync();

        await Assertions.Expect(bar).ToBeVisibleAsync();
        await Assertions.Expect(bar).Not.ToContainTextAsync("Saved");
        await Assertions.Expect(bar).Not.ToContainTextAsync("unsaved change");
        await Assertions.Expect(page.GetByLabel("Send from", new() { Exact = false })).ToHaveValueAsync("not an address");
        await Assertions.Expect(bar.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true })).ToBeVisibleAsync();
    }

    /// <summary>#113: Club settings' Default view is saved from the bar on its own, and the switch too.</summary>
    [Theory]
    [InlineData(390, 844)]
    [InlineData(1280, 900)]
    public async Task Changing_only_the_Default_view_is_saved_from_the_bar(int width, int height)
    {
        var page = await app.OrganiserAtAsync("/organiser/club", "/organiser/club");
        await page.SetViewportSizeAsync(width, height);
        var bar = Bar(page);
        var view = page.Locator("#cview");
        var was = await view.InputValueAsync();
        var other = was == "WholeNight" ? "Guided" : "WholeNight";
        try
        {
            await view.SelectOptionAsync(other);
            await Assertions.Expect(bar).ToContainTextAsync("1 unsaved change");
            await bar.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).ClickAsync();
            await Assertions.Expect(bar).ToContainTextAsync("Saved ✓");
            await page.ReloadAsync();
            await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
            await Assertions.Expect(page.Locator("#cview")).ToHaveValueAsync(other);

            var toggle = page.Locator("#cswitch");
            var on = await toggle.IsCheckedAsync();
            await toggle.SetCheckedAsync(!on);
            await Assertions.Expect(bar).ToContainTextAsync("1 unsaved change");
            await bar.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).ClickAsync();
            await Assertions.Expect(bar).ToContainTextAsync("Saved ✓");
            await page.ReloadAsync();
            await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
            Assert.Equal(!on, await page.Locator("#cswitch").IsCheckedAsync());
            await page.Locator("#cswitch").SetCheckedAsync(on);
        }
        finally
        {
            await page.Locator("#cview").SelectOptionAsync(was);
            if (await Bar(page).IsVisibleAsync())
            {
                await Bar(page).GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).ClickAsync();
                await Assertions.Expect(Bar(page)).ToContainTextAsync("Saved ✓");
            }
        }
    }

    [Theory]
    [InlineData(390, 844)]
    [InlineData(1280, 900)]
    public async Task Leaving_with_changes_asks_first(int width, int height)
    {
        var page = await app.OrganiserAtAsync("/organiser/club", "/organiser/club");
        await page.SetViewportSizeAsync(width, height);
        var bar = Bar(page);
        var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Leave without saving?" });
        var venue = page.Locator("#cvenue");
        var was = await venue.InputValueAsync();

        // Cancel keeps the page and the change.
        await venue.FillAsync(was + " (moved)");
        await Assertions.Expect(bar).ToContainTextAsync("1 unsaved change");
        await AsksBeforeLeavingAsync(page);
        await page.Locator("main a[href='/organiser/policies']").First.ClickAsync();
        await Assertions.Expect(dialog).ToBeVisibleAsync();
        await Assertions.Expect(dialog).ToContainTextAsync("Changes you made may not be saved.");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Cancel" }).ClickAsync();
        await Assertions.Expect(dialog).ToBeHiddenAsync();
        await Assertions.Expect(page).ToHaveURLAsync(new Regex("/organiser/club$"));
        await Assertions.Expect(page.Locator("#cvenue")).ToHaveValueAsync(was + " (moved)");

        // The browser's back asks too; Escape is the same as Cancel.
        await page.GoBackAsync();
        await Assertions.Expect(dialog).ToBeVisibleAsync();
        await page.Keyboard.PressAsync("Escape");
        await Assertions.Expect(dialog).ToBeHiddenAsync();
        await Assertions.Expect(page).ToHaveURLAsync(new Regex("/organiser/club$"));
        await Assertions.Expect(page.Locator("#cvenue")).ToHaveValueAsync(was + " (moved)");

        // Leave goes, and the change is not kept.
        await page.Locator("main a[href='/organiser/policies']").First.ClickAsync();
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Leave", Exact = true }).ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(new Regex("/organiser/policies$"));
        await page.GotoAsync(app.BaseUrl + "/organiser/club");
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        await Assertions.Expect(page.Locator("#cvenue")).ToHaveValueAsync(was);

    }

    /// <summary>Once clean again (Cancel), back leaves the page; a later edit asks again on back (a fresh history entry).</summary>
    [Fact]
    public async Task After_cancel_back_leaves_and_a_later_change_asks_again()
    {
        var page = await app.OrganiserAtAsync("/organiser/policies", "/organiser/policies");
        await page.GotoAsync(app.BaseUrl + "/organiser/club");
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        var bar = Bar(page);
        var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Leave without saving?" });
        var venue = page.Locator("#cvenue");
        var was = await venue.InputValueAsync();

        await venue.FillAsync(was + " (once)");
        await Assertions.Expect(bar).ToContainTextAsync("1 unsaved change");
        await bar.GetByRole(AriaRole.Button, new() { Name = "Cancel" }).ClickAsync();
        await Assertions.Expect(bar).ToBeHiddenAsync();
        await LeavesWithoutAskingAsync(page);

        // A later change pushes a fresh entry: back asks.
        await venue.FillAsync(was + " (twice)");
        await Assertions.Expect(bar).ToContainTextAsync("1 unsaved change");
        await AsksBeforeLeavingAsync(page);
        await page.GoBackAsync();
        await Assertions.Expect(dialog).ToBeVisibleAsync();
        await page.Keyboard.PressAsync("Escape");
        await bar.GetByRole(AriaRole.Button, new() { Name = "Cancel" }).ClickAsync();
        await Assertions.Expect(bar).ToBeHiddenAsync();
        await LeavesWithoutAskingAsync(page);

        // Clean: back leaves at once.
        await page.GoBackAsync();
        await Assertions.Expect(page).ToHaveURLAsync(new Regex("/organiser/policies$"));
        await Assertions.Expect(dialog).ToHaveCountAsync(0);
    }

    /// <summary>
    /// Changes a field and leaves in the same moment, before the page can have answered whether anything is unsaved (#115).
    /// </summary>
    private static async Task ChangeAndAsync(IPage page, string field, string value, string leave)
    {
        await GuardedAsync(page);
        await page.EvaluateAsync(
        """
        ([field, value, leave]) => {
          const f = document.querySelector(field);
          f.focus();
          f.value = value;
          f.dispatchEvent(new Event('input', { bubbles: true }));
          f.dispatchEvent(new Event('change', { bubbles: true }));
          if (leave === 'back') history.back();
          else if (leave === 'reload') location.reload();
          else document.querySelector(leave).click();
        }
        """, new[] { field, value, leave });
    }

    /// <summary>The save bar's script has loaded, so it sees what is done on the page from here on.</summary>
    private static Task GuardedAsync(IPage page) => Assertions.Expect(page.Locator(".save-bar[data-guarded=true]")).ToHaveCountAsync(1);

    private const string PoliciesLink = "main a[href='/organiser/policies']";

    [Theory]
    [InlineData(PoliciesLink)]
    [InlineData("back")]
    public async Task Leaving_the_moment_a_field_changes_still_asks(string leave)
    {
        var page = await app.OrganiserAtAsync("/organiser/policies", "/organiser/policies");
        await page.GotoAsync(app.BaseUrl + "/organiser/club");
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Leave without saving?" });
        var was = await page.Locator("#cvenue").InputValueAsync();

        await ChangeAndAsync(page, "#cvenue", was + " (at once)", leave);
        await Assertions.Expect(dialog).ToBeVisibleAsync();
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Cancel" }).ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(new Regex("/organiser/club$"));
        await Assertions.Expect(page.Locator("#cvenue")).ToHaveValueAsync(was + " (at once)");

        // Leave goes where the person was going.
        await ChangeAndAsync(page, "#cvenue", was + " (again)", leave);
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Leave", Exact = true }).ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(new Regex("/organiser/policies$"));
    }

    /// <summary>A field put back as it was leaves nothing unsaved: the link or back is only held for the answer, then goes on.</summary>
    [Theory]
    [InlineData(PoliciesLink)]
    [InlineData("back")]
    public async Task Leaving_the_moment_nothing_is_unsaved_goes_without_asking(string leave)
    {
        var page = await app.OrganiserAtAsync("/organiser/policies", "/organiser/policies");
        await page.GotoAsync(app.BaseUrl + "/organiser/club");
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();

        await ChangeAndAsync(page, "#cvenue", await page.Locator("#cvenue").InputValueAsync(), leave);
        await Assertions.Expect(page).ToHaveURLAsync(new Regex("/organiser/policies$"));
        await Assertions.Expect(page.GetByRole(AriaRole.Dialog)).ToHaveCountAsync(0);
    }

    /// <summary>A reload can't be held, so the browser asks its own question.</summary>
    [Fact]
    public async Task Reloading_the_moment_a_field_changes_still_asks()
    {
        var page = await app.OrganiserAtAsync("/organiser/club", "/organiser/club");
        var was = await page.Locator("#cvenue").InputValueAsync();
        await page.Locator("#cvenue").ClickAsync();
        var asked = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        page.Dialog += async (_, d) => { asked.TrySetResult(d.Type); await d.DismissAsync(); };

        await ChangeAndAsync(page, "#cvenue", was + " (at once)", "reload");
        Assert.Equal("beforeunload", await asked.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));
        await Assertions.Expect(page.Locator("#cvenue")).ToHaveValueAsync(was + " (at once)");
    }

    /// <summary>A change made with a button (Move down) is asked about at once too.</summary>
    [Fact]
    public async Task Leaving_the_moment_a_button_changes_something_still_asks()
    {
        var page = await app.OrganiserAtAsync("/organiser/policies", "/organiser/policies");
        await GuardedAsync(page);
        await page.EvaluateAsync("""
            () => {
              document.querySelector("main button[aria-label^='Move down']:not(:disabled)").click();
              document.querySelector("a[href='/organiser/club']").click();
            }
            """);
        await Assertions.Expect(page.GetByRole(AriaRole.Dialog, new() { Name = "Leave without saving?" })).ToBeVisibleAsync();
        await Assertions.Expect(page).ToHaveURLAsync(new Regex("/organiser/policies$"));
    }

    /// <summary>A reload straight after a button changes something asks the browser's own question too.</summary>
    [Fact]
    public async Task Reloading_the_moment_a_button_changes_something_still_asks()
    {
        var page = await app.OrganiserAtAsync("/organiser/policies", "/organiser/policies");
        await GuardedAsync(page);
        // The browser asks only once the person has used the page.
        await page.Locator("main h1").First.ClickAsync();
        var asked = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        page.Dialog += async (_, d) => { asked.TrySetResult(d.Type); await d.DismissAsync(); };

        await page.EvaluateAsync("""
            () => {
              document.querySelector("main button[aria-label^='Move down']:not(:disabled)").click();
              location.reload();
            }
            """);
        Assert.Equal("beforeunload", await asked.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));
        await Assertions.Expect(Bar(page)).ToContainTextAsync("unsaved change");
    }

    /// <summary>A second back, pressed as soon as the first is stopped, is stopped too: the question shows and the change is kept.</summary>
    [Fact]
    public async Task A_second_back_pressed_before_the_question_shows_does_not_leave()
    {
        var page = await app.OrganiserAtAsync("/organiser/policies", "/organiser/policies");
        // Listens before the save bar does: the first back is followed by another at once.
        await page.AddInitScriptAsync("addEventListener('popstate', () => { if (window.backAgain) { window.backAgain = false; setTimeout(() => history.back()); } }, true);");
        await page.GotoAsync(app.BaseUrl + "/organiser/club");
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        var was = await page.Locator("#cvenue").InputValueAsync();
        var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Leave without saving?" });

        await page.EvaluateAsync("() => { window.backAgain = true; }");
        await ChangeAndAsync(page, "#cvenue", was + " (twice)", "back");
        await Assertions.Expect(dialog).ToBeVisibleAsync();
        Assert.False(await page.EvaluateAsync<bool>("() => window.backAgain"));
        await Assertions.Expect(page).ToHaveURLAsync(new Regex("/organiser/club$"));
        await Assertions.Expect(page.Locator("#cvenue")).ToHaveValueAsync(was + " (twice)");

        // Leave still goes back to the page before.
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Leave", Exact = true }).ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(new Regex("/organiser/policies$"));
    }

    /// <summary>A page that has lost its connection can't say what is unsaved, so a link or back pressed after a change goes on.</summary>
    [Theory]
    [InlineData(PoliciesLink)]
    [InlineData("back")]
    public async Task Leaving_with_the_connection_lost_goes_on(string leave)
    {
        var page = await app.OrganiserAtAsync("/organiser/policies", "/organiser/policies");
        var connections = new System.Collections.Concurrent.ConcurrentBag<IWebSocketRoute>();
        var lost = false;
        await page.RouteWebSocketAsync(new Regex("/_blazor"), ws =>
        {
            if (Volatile.Read(ref lost))
            {
                _ = ws.CloseAsync();
                return;
            }

            ws.ConnectToServer();
            connections.Add(ws);
        });
        await page.GotoAsync(app.BaseUrl + "/organiser/club");
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        var was = await page.Locator("#cvenue").InputValueAsync();
        Assert.NotEmpty(connections);
        Volatile.Write(ref lost, true);
        foreach (var ws in connections)
        {
            await ws.CloseAsync();
        }

        await ChangeAndAsync(page, "#cvenue", was + " (lost)", leave);
        await Assertions.Expect(page).ToHaveURLAsync(new Regex("/organiser/policies$"));
    }

    /// <summary>Back straight after a button changes something is held for the answer, then asks.</summary>
    [Fact]
    public async Task Back_the_moment_a_button_changes_something_still_asks()
    {
        var page = await app.OrganiserAtAsync("/organiser/club", "/organiser/club");
        await page.GotoAsync(app.BaseUrl + "/organiser/policies");
        await GuardedAsync(page);
        await page.EvaluateAsync("""
            () => {
              document.querySelector("main button[aria-label^='Move down']:not(:disabled)").click();
              history.back();
            }
            """);
        await Assertions.Expect(page.GetByRole(AriaRole.Dialog, new() { Name = "Leave without saving?" })).ToBeVisibleAsync();
        await Assertions.Expect(page).ToHaveURLAsync(new Regex("/organiser/policies$"));
    }

    /// <summary>A reload while a field is still being typed in asks the browser's own question.</summary>
    [Fact]
    public async Task Reloading_while_still_typing_asks()
    {
        var page = await app.OrganiserAtAsync("/organiser/club", "/organiser/club");
        await GuardedAsync(page);
        // A field the page hears of only when it is left, so nothing but the typing says there may be a change.
        var newcomers = page.Locator("#cnew");
        await newcomers.ClickAsync();
        var asked = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        page.Dialog += async (_, d) => { asked.TrySetResult(d.Type); await d.DismissAsync(); };

        await page.Keyboard.TypeAsync("1");
        await Assertions.Expect(Bar(page)).ToBeHiddenAsync();
        await page.EvaluateAsync("() => { location.reload(); }");
        Assert.Equal("beforeunload", await asked.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));
    }

    /// <summary>A change made after the page is live, while the save bar's script still loads, is asked about once it has.</summary>
    [Fact]
    public async Task A_change_made_while_the_save_bar_starts_is_not_missed()
    {
        var page = await app.OrganiserAtAsync("/organiser/nights", "/organiser/nights");
        var asked = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var letGo = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await page.RouteAsync("**/SaveBar.razor*.js*", async route =>
        {
            asked.TrySetResult();
            await letGo.Task;
            await route.ContinueAsync();
        });
        await page.Locator("a[href='/organiser/club']").First.EvaluateAsync("a => a.click()");
        await asked.Task.WaitAsync(TimeSpan.FromSeconds(15), TestContext.Current.CancellationToken);
        var venue = page.Locator("#cvenue");
        await venue.FillAsync(await venue.InputValueAsync() + " (early)");
        await Assertions.Expect(Bar(page)).ToContainTextAsync("1 unsaved change");
        letGo.SetResult();
        await GuardedAsync(page);
        await AsksBeforeLeavingAsync(page);

        await page.Locator("a[href='/organiser/policies']").First.EvaluateAsync("a => a.click()");
        await Assertions.Expect(page.GetByRole(AriaRole.Dialog, new() { Name = "Leave without saving?" })).ToBeVisibleAsync();
        await Assertions.Expect(page).ToHaveURLAsync(new Regex("/organiser/club$"));
    }

    /// <summary>Leaving while the save bar's script is still loading leaves nothing behind: the next page works and never asks.</summary>
    [Fact]
    public async Task Leaving_while_the_save_bar_starts_leaves_no_question_behind()
    {
        var page = await app.OrganiserAtAsync("/organiser/nights", "/organiser/nights");
        var asked = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var letGo = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await page.RouteAsync("**/SaveBar.razor*.js*", async route =>
        {
            asked.TrySetResult();
            await letGo.Task;
            await route.ContinueAsync();
        });
        await page.Locator("a[href='/organiser/club']").First.EvaluateAsync("a => a.click()");
        await asked.Task.WaitAsync(TimeSpan.FromSeconds(15), TestContext.Current.CancellationToken);
        await page.Locator("a[href='/organiser/nights']").First.EvaluateAsync("a => a.click()");
        await Assertions.Expect(page).ToHaveURLAsync(new Regex("/organiser/nights$"));
        await Assertions.Expect(page.Locator(".save-bar")).ToHaveCountAsync(0);
        letGo.SetResult();

        // The next page with a save bar starts as usual, and an error never shows.
        await page.Locator("a[href='/organiser/policies']").First.EvaluateAsync("a => a.click()");
        await GuardedAsync(page);
        await Assertions.Expect(page.Locator("#blazor-error-ui")).ToBeHiddenAsync();
        await page.Locator("a[href='/organiser/nights']").First.EvaluateAsync("a => a.click()");
        await Assertions.Expect(page).ToHaveURLAsync(new Regex("/organiser/nights$"));
        await Assertions.Expect(page.GetByRole(AriaRole.Dialog)).ToHaveCountAsync(0);
    }

    /// <summary>A reload (or a script's location change, as the phone Admin selector does) asks the browser's own question while there are changes, and not once clean.</summary>
    [Fact]
    public async Task A_reload_with_changes_asks_first_and_not_once_clean()
    {
        var page = await app.OrganiserAtAsync("/organiser/club", "/organiser/club");
        var bar = Bar(page);
        var venue = page.Locator("#cvenue");
        var was = await venue.InputValueAsync();
        var asked = new List<string>();
        page.Dialog += async (_, d) => { asked.Add(d.Type); await d.DismissAsync(); };

        await venue.FillAsync(was + " (reload)");
        await Assertions.Expect(bar).ToContainTextAsync("1 unsaved change");
        await AsksBeforeLeavingAsync(page);
        try { await page.ReloadAsync(new() { Timeout = 3000 }); } catch (TimeoutException) { }
        Assert.Contains("beforeunload", asked);
        await Assertions.Expect(page.Locator("#cvenue")).ToHaveValueAsync(was + " (reload)");

        await bar.GetByRole(AriaRole.Button, new() { Name = "Cancel" }).ClickAsync();
        await Assertions.Expect(bar).ToBeHiddenAsync();
        await LeavesWithoutAskingAsync(page);
        asked.Clear();
        await page.ReloadAsync();
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        Assert.Empty(asked);
    }

    public static TheoryData<string, string, string, string> Pages => new()
    {
        { "Policies", "/organiser/policies", "#weightlimit", "Save" },
        { "Club settings", "/organiser/club", "#cvenue", "Save" },
        { "My account", "/me", "#bga", "Save" },
        { "Notifications", "/me/notifications", "table.nt-table input[type=checkbox]", "Save" },
        { "Theme", "/admin/theme", "input[name=theme]:not(:checked)", "Save" },
        { "Email", "/admin/email", "#email-host", "Save" },
        { "Backups", "/admin/backups", "#bk-keep", "Save" },
        { "Series", "/organiser/series", "#sname", "Save" },
    };

    [Theory]
    [MemberData(nameof(Pages))]
    public async Task Each_page_saves_only_from_the_bar_seen_without_scrolling_at_390_px(string name, string path, string field, string save)
    {
        var page = await app.OrganiserAtAsync(path, path);
        await page.SetViewportSizeAsync(390, 844);
        if (name == "Series")
        {
            await page.GetByRole(AriaRole.Button, new() { Name = "New series" }).ClickAsync();
        }

        // No Save of the page's own: the bar is the only one.
        await Assertions.Expect(page.Locator($"button:text-is('{save}'):not(.save-bar-save)")).ToHaveCountAsync(0);
        await Assertions.Expect(Bar(page)).ToBeHiddenAsync();

        await Change(page.Locator(field).First);
        var bar = Bar(page);
        await Assertions.Expect(bar).ToContainTextAsync("1 unsaved change");
        await Assertions.Expect(bar.GetByRole(AriaRole.Button, new() { Name = save, Exact = true })).ToBeInViewportAsync();
        await Assertions.Expect(page.Locator(".changed-mark").First).ToBeVisibleAsync();
        await NoSidewaysScrollAsync(page);
        await bar.GetByRole(AriaRole.Button, new() { Name = "Cancel" }).ClickAsync();
        await Assertions.Expect(bar).ToBeHiddenAsync();
    }

    private static async Task Change(ILocator field)
    {
        var type = await field.GetAttributeAsync("type");
        if (type is "checkbox" or "radio")
        {
            await field.ClickAsync();
            return;
        }

        var value = await field.InputValueAsync();
        await field.FillAsync(decimal.TryParse(value, System.Globalization.CultureInfo.InvariantCulture, out var n) ? (n + 1).ToString(System.Globalization.CultureInfo.InvariantCulture) : value + "x");
        await field.DispatchEventAsync("change");
    }

    private static async Task NoSidewaysScrollAsync(IPage page)
    {
        var wider = await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth > window.innerWidth + 1");
        Assert.False(wider, "The page scrolls sideways.");
    }

    /// <summary>
    /// The build beside the board for each state S1 draws, at 390 and 1280 px and 320 px for overflow. Runs only where
    /// SAVEBAR_AUDIT names a folder.
    /// </summary>
    [Fact]
    public async Task Audit_the_build_beside_the_board()
    {
        var folder = Environment.GetEnvironmentVariable("SAVEBAR_AUDIT");
        if (string.IsNullOrEmpty(folder))
        {
            return;
        }

        Directory.CreateDirectory(folder);
        // Each page draws its own save bar on its own board (shared/SaveBar.dc.html is the pattern only).
        var boards = new Dictionary<string, string>
        {
            ["Policies"] = "seating/core/Policies.html",
            ["Club settings"] = "game-nights/core/ClubSettings.dc.html",
            ["My account"] = "hosts/core/MyAccount.dc.html",
            ["Notifications"] = "notifications/core/Notifications.html",
            ["Theme"] = "hosts/core/AdminTheme.dc.html",
            ["Email"] = "notifications/core/AdminEmail.dc.html",
            ["Backups"] = "membership/core/AdminBackups.dc.html",
            ["Series"] = "game-nights/core/Series.dc.html",
        };
        var board = await (await app.Browser.NewContextAsync(new() { ViewportSize = new() { Width = 1800, Height = 1100 } })).NewPageAsync();

        async Task<byte[]> BoardShot(string name, bool phone, string state)
        {
            await board.GotoAsync(new Uri(Path.Combine(FindRepo(), "docs", "design-canvas", boards[name])).AbsoluteUri);
            var root = board.Locator(phone ? ".gk-phone:has(.gk-savebar)" : ".gk-desktop:has(.gk-savebar)").First;
            if (state != "hidden")
            {
                // Change the board's first field, as a person would, so its own script shows the bar.
                await root.EvaluateAsync(@"f => {
                    const e = [...f.querySelectorAll('.gk-main input, .gk-main select, .gk-main textarea')].find(x => x.offsetParent && !x.readOnly && !x.disabled && !x.matches('[data-gk-admin]'));
                    if (!e) return;
                    if (e.type === 'checkbox' || e.type === 'radio') e.click();
                    else if (e.tagName === 'SELECT') { e.selectedIndex = (e.selectedIndex + 1) % e.options.length; }
                    else e.value = e.type === 'number' ? '4' : e.value + 'x';
                    e.dispatchEvent(new Event('input', { bubbles: true })); e.dispatchEvent(new Event('change', { bubbles: true }));
                }");
                if (state == "saved")
                {
                    await root.Locator("[data-gk-save]").DispatchEventAsync("click");
                }
                else if (state == "dialog")
                {
                    await root.EvaluateAsync("f => { const o = f.querySelector(':scope > .gk-ov[data-gk-k=\"leave\"]'); if (o) o.hidden = false; }");
                }
            }

            await board.WaitForTimeoutAsync(300);
            return await root.ScreenshotAsync();
        }
        var states = new[] { "hidden", "changed", "saved", "dialog" };
        var only = Environment.GetEnvironmentVariable("SAVEBAR_AUDIT_PAGE");
        foreach (var row in Pages)
        {
            var data = ((ITheoryDataRow)row).GetData();
            var (name, path, field) = ((string)data[0]!, (string)data[1]!, (string)data[2]!);
            if (!string.IsNullOrEmpty(only) && only != name)
            {
                continue;
            }

            foreach (var width in new[] { 390, 1280, 320 })
            {
            foreach (var state in states)
            {
                var page = await app.OrganiserAtAsync(path, path);
                await page.SetViewportSizeAsync(width, 844);
                if (name == "Series")
                {
                    await page.GetByRole(AriaRole.Button, new() { Name = "New series" }).ClickAsync();
                }

                var bar = Bar(page);
                if (state != "hidden")
                {
                    await Change(page.Locator(field).First);
                    await Assertions.Expect(bar).ToContainTextAsync("unsaved change");
                    if (state == "saved")
                    {
                        await bar.Locator(".save-bar-save").ClickAsync();
                        await Assertions.Expect(bar).ToContainTextAsync("Saved ✓");
                    }
                    else if (state == "dialog")
                    {
                        await AsksBeforeLeavingAsync(page);
                        await page.GoBackAsync();
                        await Assertions.Expect(page.GetByRole(AriaRole.Dialog)).ToBeVisibleAsync();
                    }
                }

                await page.WaitForTimeoutAsync(400); // the bar slides up in .18s
                var build = await page.ScreenshotAsync();
                var drawn = await BoardShot(name, width < 768, state);
                await SideBySide(Path.Combine(folder, $"S1-{name.Replace(' ', '-')}-{state}-{width}.png"), build, drawn);
                if (state == "saved")
                {
                    // Put the value back so the next shot starts from the same page.
                    await page.ReloadAsync();
                    await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
                }

                await page.Context.CloseAsync();
            }
            }
        }
    }

    private async Task SideBySide(string file, byte[] build, byte[] board)
    {
        var page = await (await app.Browser.NewContextAsync(new() { ViewportSize = new() { Width = 2400, Height = 1000 } })).NewPageAsync();
        await page.SetContentAsync($"""
            <body style="margin:0;display:flex;gap:24px;align-items:flex-start;padding:12px;background:#ddd;font:14px sans-serif">
              <figure style="margin:0"><figcaption>Build</figcaption><img src="data:image/png;base64,{Convert.ToBase64String(build)}"></figure>
              <figure style="margin:0"><figcaption>Board S1</figcaption><img src="data:image/png;base64,{Convert.ToBase64String(board)}"></figure>
            </body>
            """);
        await page.Locator("body").ScreenshotAsync(new() { Path = file });
        await page.Context.CloseAsync();
    }

    private static string FindRepo()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "docs", "design-canvas")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? Environment.GetEnvironmentVariable("SAVEBAR_REPO") ?? throw new InvalidOperationException("Set SAVEBAR_REPO to the repository.");
    }
}
