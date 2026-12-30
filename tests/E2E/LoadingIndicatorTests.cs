using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// Martin, 2026-12-10: "When I click something and it takes a while to load there is no indication that it's
/// loading". With the API slowed, a page load shows the thin bar under the header and a button that waits
/// on the server is disabled with a spinner; both clear when the response arrives. Its own app, so the
/// slowing touches no other test; in the app collection so it never runs beside it.
/// </summary>
[Collection(AppCollection.Name)]
public sealed class LoadingIndicatorTests : IAsyncLifetime
{
    private static volatile bool _slow;
    private readonly string _db = Path.Combine(Path.GetTempPath(), $"bgc-e2e-slow-{Guid.NewGuid():N}.db");
    private WebApplicationFactory<Program> _factory = null!;
    private IPlaywright _playwright = null!;
    private IBrowser _browser = null!;
    private string _baseUrl = "";

    /// <summary>Holds every API call for a moment while <see cref="_slow"/> is set.</summary>
    private sealed class SlowApi : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use(async (context, go) =>
            {
                if (_slow && context.Request.Path.StartsWithSegments("/api"))
                {
                    await Task.Delay(700);
                }

                await go(context);
            });
            next(app);
        };
    }

    public async ValueTask InitializeAsync()
    {
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b
            .UseEnvironment("Development")
            .UseSetting("urls", "http://127.0.0.1:0")
            .UseSetting("Database:Sqlite", $"Data Source={_db}")
            .ConfigureTestServices(s => s.AddSingleton<IStartupFilter, SlowApi>()));
        _factory.UseKestrel(0);
        _factory.StartServer();
        _baseUrl = _factory.ClientOptions.BaseAddress.ToString().TrimEnd('/');
        _playwright = await Playwright.CreateAsync();
        _browser = await _playwright.Chromium.LaunchAsync();
    }

    public async ValueTask DisposeAsync()
    {
        _slow = false;
        await _browser.DisposeAsync();
        _playwright.Dispose();
        await _factory.DisposeAsync();
        try
        {
            File.Delete(_db);
        }
        catch (IOException)
        {
        }
    }

    private static string Shots => Environment.GetEnvironmentVariable("LOADING_SHOTS") ?? "";

    private static async Task ShotAsync(IPage page, string name)
    {
        if (Shots != "")
        {
            await page.ScreenshotAsync(new() { Path = Path.Combine(Shots, name + ".png") });
        }
    }

    /// <summary>#45: the script is loaded once, so what it watches must still be there on a page reached by a link.</summary>
    [Fact]
    public async Task A_slow_button_shows_its_spinner_on_a_page_reached_by_a_link()
    {
        var page = await _browser.NewPageAsync();
        _slow = false;
        await page.GotoAsync(_baseUrl + "/organiser/policies");
        await page.GetByRole(AriaRole.Button, new() { Name = "Alex Organiser" }).ClickAsync();
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync(new() { Timeout = 15000 });

        await page.EvaluateAsync("() => { window.firstPage = true; }");
        await page.EvaluateAsync("() => document.querySelector(\"a[href$='/organiser/members']\").click()");
        await page.WaitForURLAsync("**/organiser/members");
        var button = page.Locator("button[aria-label^='Mark new: '], button[aria-label^='Not new: ']").First;
        await Assertions.Expect(button).ToBeVisibleAsync(new() { Timeout = 15000 });
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync(new() { Timeout = 15000 });
        Assert.True(await page.EvaluateAsync<bool>("() => window.firstPage === true"), "The link loaded the whole page again, so this proves nothing.");

        var held = await button.ElementHandleAsync();
        _slow = true;
        await held.ClickAsync();
        await page.WaitForFunctionAsync("b => b.disabled && b.getAttribute('aria-busy') === 'true'", held, new() { Timeout = 5000 });
        _slow = false;
        await page.WaitForFunctionAsync("b => !b.disabled && !b.hasAttribute('aria-busy')", held, new() { Timeout = 20000 });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_slow_page_load_shows_the_bar_and_a_slow_button_is_disabled_with_a_spinner_until_the_answer_comes(bool phone)
    {
        var options = phone
            ? new BrowserNewContextOptions { ViewportSize = new() { Width = 375, Height = 812 }, HasTouch = true, IsMobile = true }
            : new BrowserNewContextOptions { ViewportSize = new() { Width = 1280, Height = 900 } };
        var page = await (await _browser.NewContextAsync(options)).NewPageAsync();
        var size = phone ? "phone" : "desktop";
        _slow = false;
        await page.GotoAsync(_baseUrl + "/organiser/members");
        await page.GetByRole(AriaRole.Button, new() { Name = "Alex Organiser" }).ClickAsync();
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync(new() { Timeout = 15000 });

        // The bar is there but hidden while nothing loads.
        var bar = page.Locator(".nav-progress");
        await Assertions.Expect(bar).ToHaveCountAsync(1);
        await Assertions.Expect(bar).ToBeHiddenAsync();

        // A button that waits on the server: disabled, with aria-busy and its spinner, then enabled again.
        var button = await page.Locator("button[aria-label^='Mark new: '], button[aria-label^='Not new: ']").First.ElementHandleAsync();
        _slow = true;
        await button.ClickAsync();
        await page.WaitForFunctionAsync("b => b.disabled && b.getAttribute('aria-busy') === 'true'", button, new() { Timeout = 5000 });
        var spinner = await button.EvaluateAsync<string>("b => getComputedStyle(b, '::after').animationName");
        Assert.Equal("busy-spin", spinner);
        await ShotAsync(page, $"busy-button-{size}");
        await page.WaitForFunctionAsync("b => !b.disabled && !b.hasAttribute('aria-busy')", button, new() { Timeout = 20000 });

        // A slow page load: the bar shows under the header, and clears when the page arrives.
        if (phone)
        {
            await page.GetByRole(AriaRole.Navigation, new() { Name = "Tabs" }).GetByRole(AriaRole.Button, new() { Name = "Organise" }).ClickAsync();
        }

        await page.GetByRole(AriaRole.Navigation, new() { Name = "Organise" }).GetByRole(AriaRole.Link, new() { Name = "Audit trail" }).ClickAsync();
        await Assertions.Expect(bar).ToBeVisibleAsync(new() { Timeout = 2000 });
        await Assertions.Expect(page.Locator("#main")).ToHaveAttributeAsync("aria-busy", "true");
        var colours = await page.EvaluateAsync<string[]>(@"() => {
            const probe = document.createElement('div');
            probe.style.background = 'var(--accent)';
            document.body.appendChild(probe);
            const want = getComputedStyle(probe).backgroundColor;
            probe.remove();
            return [getComputedStyle(document.querySelector('.nav-progress'), '::before').backgroundColor, want];
        }");
        Assert.Equal(colours[1], colours[0]);
        await ShotAsync(page, $"nav-progress-{size}");
        await page.WaitForURLAsync("**/organiser/audit", new() { Timeout = 20000 });
        await Assertions.Expect(bar).ToBeHiddenAsync(new() { Timeout = 20000 });
        await Assertions.Expect(page.Locator("#main")).Not.ToHaveAttributeAsync("aria-busy", "true");
        _slow = false;
    }

    [Fact]
    public async Task With_reduced_motion_nothing_moves()
    {
        var page = await (await _browser.NewContextAsync(new() { ReducedMotion = ReducedMotion.Reduce })).NewPageAsync();
        await page.GotoAsync(_baseUrl + "/organiser/members");
        await page.GetByRole(AriaRole.Button, new() { Name = "Alex Organiser" }).ClickAsync();
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync(new() { Timeout = 15000 });
        var names = await page.EvaluateAsync<string[]>(@"() => {
            const b = document.createElement('button'); b.setAttribute('aria-busy', 'true'); document.body.appendChild(b);
            const s = document.createElement('p'); s.className = 'skeleton'; document.body.appendChild(s);
            const bar = document.querySelector('.nav-progress'); bar.classList.add('on');
            const r = [getComputedStyle(b, '::after').animationName, getComputedStyle(s).animationName, getComputedStyle(bar, '::before').animationName];
            b.remove(); s.remove(); bar.classList.remove('on');
            return r;
        }");
        Assert.All(names, n => Assert.Equal("none", n));
    }
}
