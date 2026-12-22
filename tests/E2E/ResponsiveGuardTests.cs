using System.Text.Json.Nodes;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// T055 to T058 (design canvas README rule 9, FR-101-1): the responsive guard. Every page in the AccessibilityTests lists opens at 320x568,
/// 390x844 and 1280x800 on the seeded club and fails on sideways scrolling, an empty page or an error notice, and at
/// 390 px on a page taller than its budget (night page, Members, Build tables 4 screens; every other page 6).
/// <see cref="StillOverBudget"/> names the exceptions the spec allows, each with its reason; a listed page that passes
/// fails too, so an exception no longer needed is removed.
/// </summary>
[Collection(AccessibilityAppCollection.Name)]
[Trait("Category", "E2E")]
public class ResponsiveGuardTests(AccessibilityApp app)
{
    internal static readonly int[] Widths = [320, 390, 1280];

    /// <summary>Phone pages with a four-screen budget (design canvas README rule 9); every other page has six.</summary>
    private static readonly string[] FourScreens = ["{night}", "{picks}", "/organiser/members", "/organiser/build-tables"];

    /// <summary>
    /// Named exceptions to the phone budget, each with its reason: "signed-in|signed-out path width wide|tall".
    /// </summary>
    internal static readonly IReadOnlyDictionary<string, string> StillOverBudget = new Dictionary<string, string>
    {
        ["signed-out {night} 390 tall"] = "built to its board (FR-305-10, SC-002)",
        ["signed-in {night} 390 tall"] = "built to its board (FR-305-10, SC-002)",
        ["signed-out {picks} 390 tall"] = "built to its board (FR-305-10, SC-002)",
        ["signed-in {picks} 390 tall"] = "built to its board (FR-305-10, SC-002)",
        ["signed-in /past-nights/{past} 390 tall"] = "board conflict (FR-101-10)",
        ["signed-in /organiser/nights/{id}/print 390 tall"] = "unchanged from main, no approved board (FR-101-10)",
        // Since the scenario's one-off (2026-12-19) passed, /host-call opens the Monday night the organiser hosts, so it
        // draws the Host games board's full game cards (Players, expansion and video rows each) and Find a game: 7.0 screens.
        ["signed-in /host-call 390 tall"] = "built to its board (Host games, HostGames.html): board conflict sent to the designer",
        ["signed-in /organiser/members 390 tall"] = "out of #101's scope (T306 removed 2026-12-19); unchanged layout",
        ["signed-in /organiser/club 390 tall"] = "approved over the phone height (design canvas register, Club settings: Martin 2026-12-21, design request 10)",
    };
    public static TheoryData<string, bool, int> Pages()
    {
        var data = new TheoryData<string, bool, int>();
        foreach (var width in Widths)
        {
            foreach (var path in AccessibilityTests.PublicPaths)
            {
                data.Add(path, false, width);
            }

            foreach (var path in AccessibilityTests.SignedInPaths)
            {
                data.Add(path, true, width);
            }
        }

        return data;
    }

    [Theory]
    [Trait("Category", "E2E")]
    [MemberData(nameof(Pages))]
    public async Task Every_page_fits_its_width_and_budget(string path, bool signedIn, int width)
    {
        var page = await OpenAsync(app, path, signedIn, width);
        var problems = await ProblemsAsync(page, width, BudgetOf(path));

        var who = signedIn ? "signed-in" : "signed-out";
        var failures = new List<string>();
        foreach (var kind in new[] { "wide", "tall" })
        {
            var key = $"{who} {path} {width} {kind}";
            var found = problems.FirstOrDefault(p => p.StartsWith(kind, StringComparison.Ordinal));
            var listed = StillOverBudget.ContainsKey(key);
            if (found is not null && !listed)
            {
                failures.Add($"{key}: {found}");
            }
            else if (found is null && listed)
            {
                failures.Add($"{key} now fits; remove it from StillOverBudget ({StillOverBudget[key]}).");
            }
        }

        failures.AddRange(problems.Where(p => !p.StartsWith("wide", StringComparison.Ordinal) && !p.StartsWith("tall", StringComparison.Ordinal)).Select(p => $"{who} {path} {width}: {p}"));
        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
    }

    // ---------- T057: the guard fails when a page slips ----------

    [Fact]
    [Trait("Category", "E2E")]
    public async Task A_page_made_wider_than_the_phone_fails_the_guard()
    {
        var page = await OpenAsync(app, "/", signedIn: false, 390);
        Assert.Empty(await ProblemsAsync(page, 390, 6));

        await page.EvaluateAsync("() => { const d = document.createElement('div'); d.style.width = '900px'; d.textContent = 'wide'; document.querySelector('main').append(d); }");

        Assert.Contains(await ProblemsAsync(page, 390, 6), p => p.StartsWith("wide", StringComparison.Ordinal));
    }

    [Fact]
    [Trait("Category", "E2E")]
    public async Task An_empty_page_or_an_error_notice_fails_the_guard()
    {
        var page = await OpenAsync(app, "/", signedIn: false, 390);
        await page.EvaluateAsync("() => { document.querySelector('main').innerHTML = ''; }");
        Assert.Contains(await ProblemsAsync(page, 390, 6), p => p.StartsWith("empty", StringComparison.Ordinal));

        page = await OpenAsync(app, "/", signedIn: false, 390);
        await page.EvaluateAsync("() => { const p = document.createElement('p'); p.className = 'problem'; p.setAttribute('role', 'alert'); p.textContent = 'Something went wrong'; document.querySelector('main').prepend(p); }");
        Assert.Contains(await ProblemsAsync(page, 390, 6), p => p.StartsWith("error", StringComparison.Ordinal));
    }

    [Fact]
    [Trait("Category", "E2E")]
    public async Task A_phone_page_taller_than_its_budget_fails_the_guard()
    {
        var page = await OpenAsync(app, "/", signedIn: false, 390);
        await page.EvaluateAsync("() => { const d = document.createElement('div'); d.style.height = (844 * 7) + 'px'; document.querySelector('main').append(d); }");

        Assert.Contains(await ProblemsAsync(page, 390, 6), p => p.StartsWith("tall", StringComparison.Ordinal));
    }

    // ---------- shared ----------

    internal static int BudgetOf(string path) => FourScreens.Contains(path) ? 4 : 6;

    internal static int HeightOf(int width) => width switch { 320 => 568, 390 => 844, _ => 800 };

    /// <summary>The page at a width, signed in as the organiser (also a System admin) or signed out, once it has loaded.</summary>
    internal static async Task<IPage> OpenAsync(AccessibilityApp app, string path, bool signedIn, int width)
    {
        var phone = width < 768;
        var context = await app.Browser.NewContextAsync(new() { ViewportSize = new() { Width = width, Height = HeightOf(width) }, IsMobile = phone, HasTouch = phone });
        var page = await context.NewPageAsync();
        if (signedIn)
        {
            await page.GotoAsync(app.BaseUrl + "/sign-in");
            await page.GetByRole(AriaRole.Button, new() { Name = app.Organiser, Exact = true }).First.ClickAsync();
            await Assertions.Expect(page.Locator("#main")).ToBeAttachedAsync();
        }

        await page.GotoAsync(app.BaseUrl + AccessibilityTests.Resolve(app, path));
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        await Assertions.Expect(page.Locator("h1").First).ToBeAttachedAsync();
        if (await page.Locator("[data-live]").CountAsync() > 0)
        {
            await Assertions.Expect(page.Locator("[data-live=true]").First).ToBeAttachedAsync();
        }

        // Loading placeholders give way to the page's content before it is measured.
        await Assertions.Expect(page.Locator("[aria-busy=true]")).ToHaveCountAsync(0);
        // The club's own fonts wrap text differently from the stand-in, so a page is measured in them: Club settings is a line
        // taller, and passed or failed by whether they had arrived.
        await page.EvaluateAsync("() => Promise.all([...document.fonts].map(f => f.load().catch(() => null))).then(() => document.fonts.ready).then(() => null)");
        return page;
    }

    /// <summary>
    /// What is wrong with the page as it stands: "wide" (sideways scrolling, with the widest elements), "tall" (at
    /// 390 px, more screens than the budget), "empty" (no content in main) or "error" (an error notice is showing).
    /// </summary>
    internal static async Task<IReadOnlyList<string>> ProblemsAsync(IPage page, int width, int budget)
    {
        var problems = new List<string>();
        var (scroll, widest) = await PhoneWidthTests.WidthAsync(page);
        var client = await page.EvaluateAsync<int>("() => document.documentElement.clientWidth");
        if (scroll > client)
        {
            problems.Add($"wide: {scroll}px across a {client}px screen; widest: {widest}; text spilling: {await PhoneWidthTests.SpillsAsync(page)}");
        }

        if (width == 390)
        {
            var height = await page.EvaluateAsync<int>("() => document.documentElement.scrollHeight");
            var screens = (double)height / HeightOf(width);
            if (screens > budget)
            {
                problems.Add($"tall: {screens:0.0} screens, budget {budget}");
            }
        }

        var text = await page.EvaluateAsync<string>("() => (document.querySelector('main')?.innerText ?? '').trim()");
        if (text.Length == 0)
        {
            problems.Add("empty: nothing in main");
        }

        var error = await page.EvaluateAsync<string?>("""
            () => {
              const shown = e => e && e.offsetParent !== null && e.innerText.trim().length > 0;
              const ui = document.getElementById('blazor-error-ui');
              if (ui && getComputedStyle(ui).display !== 'none') return 'the app failed';
              const p = [...document.querySelectorAll('.problem[role=alert]')].find(shown);
              return p ? p.innerText.trim() : null;
            }
            """);
        if (error is not null)
        {
            problems.Add($"error: {error}");
        }

        return problems;
    }
}

/// <summary>
/// T056 (FR-101-1, FR-101-2): the scenario club made large: 120 coming to the night, 40-character names and
/// 60-character game titles, for the sideways check on the night page and Build tables.
/// </summary>
public sealed class LargeClubApp : AccessibilityApp
{
    private string? _file;

    protected override string SeedFile()
    {
        var source = Path.Combine(AppContext.BaseDirectory, "assets", "senario-democracy-01.json");
        var club = JsonNode.Parse(File.ReadAllText(source))!.AsObject();
        var members = club["members"]!.AsArray();
        var ballots = club["current"]!["ballots"]!.AsArray();
        var existing = ballots.Select(b => b!.DeepClone()).ToList();
        for (var i = ballots.Count; i < 120; i++)
        {
            var name = Fit($"Maximiliana-Josephine Featherstonehaugh-{i:D3}", 40);
            members.Add(name);
            var ballot = existing[i % existing.Count]!.AsObject();
            ballot["voter"] = name;
            ballots.Add(ballot.DeepClone());
        }

        foreach (var game in club["games"]!.AsArray())
        {
            game!["name"] = Fit(game["name"]!.GetValue<string>() + ": The Extraordinarily Long Collector's Edition", 60);
        }

        _file = Path.Combine(Path.GetTempPath(), $"bgc-large-{Guid.NewGuid():N}.json");
        File.WriteAllText(_file, club.ToJsonString());
        return _file;
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        if (_file is not null)
        {
            try { File.Delete(_file); } catch (IOException) { }
        }
    }

    private static string Fit(string text, int length) => text.Length >= length ? text[..length] : text.PadRight(length, 'x');
}

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class LargeClubAppCollection : ICollectionFixture<LargeClubApp>
{
    public const string Name = "large-club-app";
}

/// <summary>T056: on the large club, the night page and Build tables still never scroll sideways.</summary>
[Collection(LargeClubAppCollection.Name)]
[Trait("Category", "E2E")]
public class ResponsiveGuardLargeClubTests(LargeClubApp app)
{
    public static TheoryData<string, int> Pages()
    {
        var data = new TheoryData<string, int>();
        foreach (var width in ResponsiveGuardTests.Widths)
        {
            data.Add("{night}", width);
            data.Add("/organiser/build-tables", width);
        }

        return data;
    }

    [Theory]
    [Trait("Category", "E2E")]
    [MemberData(nameof(Pages))]
    public async Task The_page_never_scrolls_sideways_with_120_people_and_long_names(string path, int width)
    {
        var page = await ResponsiveGuardTests.OpenAsync(app, path, signedIn: true, width);
        var key = $"signed-in {path} {width} wide";
        var problems = (await ResponsiveGuardTests.ProblemsAsync(page, width, int.MaxValue)).Where(p => !p.StartsWith("tall", StringComparison.Ordinal)).ToList();
        var wide = problems.Any(p => p.StartsWith("wide", StringComparison.Ordinal));
        var listed = StillWideOnTheLargeClub.ContainsKey(key);

        Assert.True(wide == listed && !problems.Any(p => !p.StartsWith("wide", StringComparison.Ordinal)),
            listed && !wide ? $"{key} now fits; remove it from StillWideOnTheLargeClub." : string.Join(Environment.NewLine, problems));
    }

    /// <summary>Large-club pages that scroll sideways today, with the rider that fixes each (T058).</summary>
    internal static readonly IReadOnlyDictionary<string, string> StillWideOnTheLargeClub = new Dictionary<string, string>
    {
    };
}
