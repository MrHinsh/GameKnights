using GameKnights.Membership.Contracts;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// The public welcome (boards 23 and 23b, FR-001e, T246): an organiser writes the welcome text (markdown) and its
/// links in Club settings; a visitor on a desktop and a phone sees them as drawn: the opening line in the hero,
/// How to join with the first link as its button, About with the club's usual night, times and venue, the other
/// cards and Find us. HTML typed into the text is shown as typed. Set ORG_SHOTS to a folder to keep screenshots.
/// </summary>
public class WelcomeTests(OwnClubApp app) : IClassFixture<OwnClubApp>
{
    private const string Markdown = """
        A free board games night every Monday on the south side. Everyone welcome, new or experienced.

        ## How to join

        1. Ask to join the club's WhatsApp group. The link to each night is posted there.
        2. Open that link, give your name, and sign up for the night.
        3. Want to keep your picks? **Sign in** with Google, Microsoft or an email code.

        ## About

        We play mostly modern euros and party games. <script>window.injected = true</script>

        ## How a night works

        Sign up and say which games you'd like to play, *1st, 2nd and 3rd*. See [the rules](https://example.com/rules).
        """;

    /// <summary>The text as a textarea gives it back: one line break, whatever the file uses.</summary>
    private static readonly string Text = Markdown.Replace("\r\n", "\n");

    [Theory]
    [InlineData(1280, 900)]
    [InlineData(375, 812)]
    public async Task An_organiser_sets_the_welcome_text_and_links_and_a_visitor_sees_them_as_drawn(int width, int height)
    {
        var organiser = await app.OrganiserAtAsync("/organiser/club", "/organiser/club");
        await organiser.SetViewportSizeAsync(width, height);
        var panel = organiser.GetByRole(AriaRole.Region, new() { Name = "Welcome page" });
        var bar = organiser.GetByRole(AriaRole.Region, new() { Name = "Unsaved changes" });
        // First save a draft text no run has saved, so the real save below always differs from what is saved and the
        // save bar (board S1) always shows.
        await panel.GetByLabel("Welcome text (markdown)").FillAsync($"{Text} (draft {Guid.NewGuid():N})");
        await Assertions.Expect(bar).ToBeVisibleAsync();
        await bar.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).ClickAsync();
        await Assertions.Expect(organiser.Locator(".sr-status")).ToHaveTextAsync("Club settings saved.");
        await Assertions.Expect(bar).ToBeHiddenAsync();
        await panel.GetByLabel("Welcome text (markdown)").FillAsync(Text);
        // Start from no links: an earlier run may have saved some.
        var removes = panel.GetByRole(AriaRole.Button, new() { NameRegex = new System.Text.RegularExpressions.Regex("^Remove: link") });
        for (var left = await removes.CountAsync(); left > 0; left--)
        {
            await removes.First.ClickAsync();
            await Assertions.Expect(removes).ToHaveCountAsync(left - 1);
        }

        var links = new[] { ("Facebook group", "https://facebook.example/ssbg"), ("Ask to join on WhatsApp", "https://chat.whatsapp.example/ssbg") };
        for (var k = 0; k < links.Length; k++)
        {
            await panel.GetByRole(AriaRole.Button, new() { Name = "Add a link" }).ClickAsync();
            var row = panel.GetByRole(AriaRole.Group, new() { Name = $"Link {k + 1}", Exact = true });
            await row.GetByLabel("Label").FillAsync(links[k].Item1);
            await row.GetByLabel("Address").FillAsync(links[k].Item2);
        }

        await panel.GetByLabel("Cost").FillAsync("Free");
        await panel.GetByLabel("Map link").FillAsync("https://maps.example/hall");

        // The WhatsApp link goes first: it is How to join's button.
        await panel.GetByRole(AriaRole.Button, new() { Name = "Up: link 2" }).ClickAsync();
        await Assertions.Expect(panel.GetByLabel("Label").First).ToHaveValueAsync("Ask to join on WhatsApp");
        await Assertions.Expect(bar).ToBeVisibleAsync();
        await bar.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).ClickAsync();
        await Assertions.Expect(organiser.GetByRole(AriaRole.Alert)).ToHaveCountAsync(0);
        await Assertions.Expect(organiser.Locator(".sr-status")).ToHaveTextAsync("Club settings saved.");
        await Assertions.Expect(bar).ToBeHiddenAsync();
        await organiser.ReloadAsync();
        await Assertions.Expect(organiser.Locator(".sr-status[data-live=true]")).ToHaveCountAsync(1);
        await Assertions.Expect(panel.GetByLabel("Label").First).ToHaveValueAsync("Ask to join on WhatsApp");
        await Assertions.Expect(panel.GetByLabel("Welcome text (markdown)")).ToHaveValueAsync(Text);
        await Assertions.Expect(panel.GetByLabel("Cost")).ToHaveValueAsync("Free");
        await Assertions.Expect(panel.GetByLabel("Map link")).ToHaveValueAsync("https://maps.example/hall");
        await NoSidewaysScrollAsync(organiser);
        await Shot(organiser, $"welcome-settings-{width}.png");

        // A map link that isn't a web address is refused.
        await panel.GetByLabel("Map link").FillAsync("mailto:hall@example.com");
        await organiser.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).ClickAsync();
        await Assertions.Expect(organiser.GetByRole(AriaRole.Region, new() { Name = "Unsaved changes" })).ToContainTextAsync("map link needs a web address");
        await organiser.ReloadAsync();
        await Assertions.Expect(organiser.Locator(".sr-status[data-live=true]")).ToHaveCountAsync(1);

        // A link that isn't a web or mail address is refused.
        await panel.GetByLabel("Address").First.FillAsync("javascript:alert(1)");
        await organiser.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).ClickAsync();
        await Assertions.Expect(organiser.GetByRole(AriaRole.Region, new() { Name = "Unsaved changes" })).ToContainTextAsync("needs a web address");

        var visitor = await (await app.Browser.NewContextAsync(new() { ViewportSize = new() { Width = width, Height = height } })).NewPageAsync();
        await visitor.GotoAsync(app.BaseUrl + "/");

        await Assertions.Expect(visitor.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Sample Board Game Club");
        await Assertions.Expect(visitor.Locator(".wl-hero")).ToContainTextAsync("A free board games night every Monday");

        var join = visitor.GetByRole(AriaRole.Region, new() { Name = "How to join" });
        await Assertions.Expect(join.Locator("ol > li")).ToHaveCountAsync(3);
        await Assertions.Expect(join.Locator("strong")).ToHaveTextAsync("Sign in");
        await Assertions.Expect(join.GetByRole(AriaRole.Link, new() { Name = "Ask to join on WhatsApp" })).ToHaveAttributeAsync("href", "https://chat.whatsapp.example/ssbg");

        var about = visitor.GetByRole(AriaRole.Region, new() { Name = "About" });
        await Assertions.Expect(about).ToContainTextAsync("<script>window.injected = true</script>");
        await Assertions.Expect(about.Locator(".fact")).ToHaveTextAsync(["Mondays 19:00–23:00", "Free", "The Community Hall, 1 High Street"]);
        await Assertions.Expect(about.GetByRole(AriaRole.Link, new() { Name = "Map" })).ToHaveAttributeAsync("href", "https://maps.example/hall");

        // A visitor sees no nights: only the next night's date, with no link.
        DateOnly? next;
        using (var scope = app.Services.CreateScope())
        {
            next = await scope.ServiceProvider.GetRequiredService<IClubCurrentNight>().GetCurrentNightDateAsync(TestContext.Current.CancellationToken);
        }

        Assert.NotNull(next);
        var nextLine = visitor.Locator(".wl-next");
        await Assertions.Expect(nextLine).ToHaveTextAsync("Next night: " + next.Value.ToString("dddd d MMMM", System.Globalization.CultureInfo.GetCultureInfo("en-GB")));
        await Assertions.Expect(nextLine.GetByRole(AriaRole.Link)).ToHaveCountAsync(0);
        await Assertions.Expect(visitor.Locator("a[href*='/nights/']")).ToHaveCountAsync(0);
        Assert.False(await visitor.EvaluateAsync<bool>("() => window.injected === true"), "HTML typed in the welcome text ran.");

        var how = visitor.GetByRole(AriaRole.Region, new() { Name = "How a night works" });
        await Assertions.Expect(how.Locator("em")).ToHaveTextAsync("1st, 2nd and 3rd");
        await Assertions.Expect(how.GetByRole(AriaRole.Link, new() { Name = "the rules" })).ToHaveAttributeAsync("href", "https://example.com/rules");

        var findUs = visitor.GetByRole(AriaRole.Region, new() { Name = "Find us" });
        await Assertions.Expect(findUs.GetByRole(AriaRole.Link, new() { Name = "Facebook group" })).ToHaveAttributeAsync("href", "https://facebook.example/ssbg");
        if (width < 640)
        {
            // The phone (board 23b): How to join has only its button; Find us leaves out the link that is the button.
            await Assertions.Expect(join.GetByRole(AriaRole.Link, new() { Name = "Sign in" })).ToBeHiddenAsync();
            await Assertions.Expect(findUs.GetByRole(AriaRole.Link, new() { Name = "Ask to join on WhatsApp" })).ToBeHiddenAsync();
        }
        else
        {
            await Assertions.Expect(join.GetByRole(AriaRole.Link, new() { Name = "Sign in" })).ToHaveAttributeAsync("href", "/sign-in");
            await Assertions.Expect(findUs.GetByRole(AriaRole.Link, new() { Name = "Ask to join on WhatsApp" })).ToBeVisibleAsync();
        }

        await NoSidewaysScrollAsync(visitor);
        await Shot(visitor, $"welcome-{width}.png");
    }

    private static async Task NoSidewaysScrollAsync(IPage page)
    {
        var wider = await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth > window.innerWidth + 1");
        Assert.False(wider, "The page scrolls sideways.");
    }

    private static async Task Shot(IPage page, string name)
    {
        if (Environment.GetEnvironmentVariable("ORG_SHOTS") is { Length: > 0 } folder)
        {
            Directory.CreateDirectory(folder);
            await page.ScreenshotAsync(new() { Path = Path.Combine(folder, name), FullPage = true });
        }
    }
}
