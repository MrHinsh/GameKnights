using GameKnights.Api.Client.Screens;
using GameKnights.Screens;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.JSInterop;
using Microsoft.Playwright;
using GameKnights.SharedKernel;

namespace GameKnights.Tests.E2E;

/// <summary>
/// The #101 shared parts (T004 to T007): the save bar in each state, the compact list's empty state, paging and a
/// page past the end, the remembered-choice key and its blocked-storage fallback, and the sheet's focus, Escape and
/// Close in a real browser. Rendered with ASP.NET Core's own HtmlRenderer; the sheet's dialog runs in Chromium.
/// </summary>
[Trait("Category", "E2E")]
public class SharedComponentsTests(OwnClubApp app) : IClassFixture<OwnClubApp>
{
    // ---------- Remembered choice (T005) ----------

    [Fact]
    [Trait("Category", "E2E")]
    public void The_remembered_choice_key_is_per_club_and_page_not_per_night()
    {
        Assert.Equal("gk:ssbg.example:night:view", RememberedChoice.Key("ssbg.example", "night", "view"));
    }

    [Fact]
    [Trait("Category", "E2E")]
    public void An_unreadable_stored_value_gives_the_defaults()
    {
        Assert.Equal(new View("games"), RememberedChoice.Parse("{not json", new View("games")));
        Assert.Equal(new View("games"), RememberedChoice.Parse(null, new View("games")));
        Assert.Equal(new View("people"), RememberedChoice.Parse(RememberedChoice.Serialize(new View("people")), new View("games")));
    }

    [Fact]
    [Trait("Category", "E2E")]
    public async Task Blocked_storage_gives_the_defaults_and_writing_does_not_throw()
    {
        var blocked = new FakeJs(blocked: true);

        Assert.Equal(new View("games"), await RememberedChoice.ReadAsync(blocked, "gk:c:p:v", new View("games")));
        await RememberedChoice.WriteAsync(blocked, "gk:c:p:v", new View("people"));
    }

    [Fact]
    [Trait("Category", "E2E")]
    public async Task A_written_choice_is_read_back()
    {
        var js = new FakeJs();
        await RememberedChoice.WriteAsync(js, "gk:c:p:v", new View("people"));

        Assert.Equal(new View("people"), await RememberedChoice.ReadAsync(js, "gk:c:p:v", new View("games")));
    }

    // ---------- Save bar (T006) ----------

    [Theory]
    [Trait("Category", "E2E")]
    [InlineData(0, "", false)]
    [InlineData(1, "1 unsaved change", true)]
    [InlineData(2, "2 unsaved changes", true)]
    public async Task The_save_bar_is_hidden_until_something_changes_and_then_counts_the_changes(int changes, string text, bool shown)
    {
        await using var r = new Rendering(new FakeJs());
        var html = System.Net.WebUtility.HtmlDecode(await r.RenderAsync<SaveBar>(new Dictionary<string, object?>
        {
            [nameof(SaveBar.Changes)] = changes,
            [nameof(SaveBar.PageName)] = "Policies",
        }));

        Assert.Contains($"aria-live=\"polite\">{text}</span>", html);
        Assert.Equal(shown, html.Contains("class=\"save-bar show\""));
        Assert.Contains("role=\"region\" aria-label=\"Unsaved changes\"", html);
        Assert.Contains(">Cancel</button>", html);
        Assert.Contains(">Save</button>", html);
        Assert.DoesNotContain("Discard", html);
        Assert.Contains("Leave without saving?", html);
        Assert.Contains("Changes you made may not be saved.", html);
        Assert.Contains(">Leave</button>", html);
        Assert.DoesNotContain("Save and leave", html);
    }

    [Theory]
    [Trait("Category", "E2E")]
    [InlineData(false, "")]
    [InlineData(true, "Changed")]
    public async Task The_changed_mark_shows_only_beside_an_edited_setting(bool changed, string text)
    {
        await using var r = new Rendering(new FakeJs());
        var html = await r.RenderAsync<ChangedMark>(new Dictionary<string, object?> { [nameof(ChangedMark.When)] = changed });

        Assert.Equal(text, System.Text.RegularExpressions.Regex.Replace(html, "<[^>]+>", "").Trim());
    }

    // ---------- Compact list (T007) ----------

    private static readonly IReadOnlyList<CompactListFilter> AuditFilters =
        [new("all", "All"), new("nights", "Nights"), new("members", "Members")];

    private static Func<CompactListQuery, Task<PagedResult<string>>> Rows(int count, List<CompactListQuery>? asked = null) => q =>
    {
        asked?.Add(q);
        var all = Enumerable.Range(1, count).Select(i => $"Row {i}")
            .Where(r => q.Search.Length == 0 || r.Contains(q.Search, StringComparison.OrdinalIgnoreCase))
            .Where(_ => q.Filter is "all" or "")
            .ToList();
        var p = Paging.Page(all, q.Page, q.PageSize).Value!;
        return Task.FromResult(new PagedResult<string>(p.Items, p.Total, p.Page, p.PageSize));
    };

    [Fact]
    [Trait("Category", "E2E")]
    public async Task The_list_shows_25_rows_the_count_and_Show_more()
    {
        await using var r = new Rendering(new FakeJs());
        var (html, _) = await r.RenderListAsync(Rows(60), AuditFilters);

        Assert.Contains("Showing 25 of 60", html);
        Assert.Contains("<li>Row 25</li>", html);
        Assert.DoesNotContain("<li>Row 26</li>", html);
        Assert.Contains("Show more</button>", html);
        Assert.Contains("aria-pressed=\"true\">All</button>", html);
    }

    [Fact]
    [Trait("Category", "E2E")]
    public async Task Show_more_adds_the_next_page_and_stops_at_the_end()
    {
        await using var r = new Rendering(new FakeJs());
        var (_, list) = await r.RenderListAsync(Rows(60), AuditFilters);

        var html = await r.ActAsync(list, l => l.ShowMoreAsync());
        Assert.Contains("Showing 50 of 60", html);
        html = await r.ActAsync(list, l => l.ShowMoreAsync());
        Assert.Contains("Showing 60 of 60", html);
        Assert.DoesNotContain("Show more", html);
    }

    [Fact]
    [Trait("Category", "E2E")]
    public async Task A_page_past_the_end_adds_nothing_twice()
    {
        await using var r = new Rendering(new FakeJs());
        var (_, list) = await r.RenderListAsync(Rows(30), AuditFilters);
        await r.ActAsync(list, l => l.ShowMoreAsync());

        // Asked again past the end, the server gives the last page back; its rows are not added again.
        var html = await r.ActAsync(list, l => l.ShowMoreAsync());

        Assert.Contains("Showing 30 of 30", html);
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(html, "<li>Row 30</li>"));
    }

    [Fact]
    [Trait("Category", "E2E")]
    public async Task Show_more_answered_after_a_reload_is_dropped()
    {
        // PR #133 review: Show more's late answer must not add rows to a list that was reloaded meanwhile.
        var held = new TaskCompletionSource();
        var rows = Rows(60);
        Func<CompactListQuery, Task<PagedResult<string>>> load = async q =>
        {
            if (q.Page > 1)
            {
                await held.Task;
            }

            return await rows(q);
        };
        await using var r = new Rendering(new FakeJs());
        var (_, list) = await r.RenderListAsync(load, AuditFilters);

        var more = r.ActAsync(list, l => l.ShowMoreAsync());
        await r.ActAsync(list, l => l.ChooseFilterAsync("nights"));
        held.SetResult();
        var html = await more;

        Assert.DoesNotContain("<li>Row 26</li>", html);
        Assert.Contains("Nothing matches", html);
    }

    [Fact]
    [Trait("Category", "E2E")]
    public async Task Fifty_at_a_time_on_request()
    {
        var asked = new List<CompactListQuery>();
        await using var r = new Rendering(new FakeJs());
        var (_, list) = await r.RenderListAsync(Rows(120, asked), AuditFilters);

        var html = await r.ActAsync(list, l => l.ShowFiftyAsync());

        Assert.Equal(50, asked[^1].PageSize);
        Assert.Contains("Showing 50 of 120", html);
    }

    [Fact]
    [Trait("Category", "E2E")]
    public async Task A_filter_that_hides_every_row_says_Nothing_matches_and_Clear_filters_brings_them_back()
    {
        await using var r = new Rendering(new FakeJs());
        var (_, list) = await r.RenderListAsync(Rows(60), AuditFilters);

        var html = await r.ActAsync(list, l => l.ChooseFilterAsync("members"));
        Assert.Contains("Nothing matches.", html);
        Assert.Contains("Clear filters</button>", html);

        html = await r.ActAsync(list, l => l.ClearAsync());
        Assert.Contains("Showing 25 of 60", html);
    }

    [Fact]
    [Trait("Category", "E2E")]
    public async Task The_search_runs_on_the_server_over_every_row()
    {
        var asked = new List<CompactListQuery>();
        await using var r = new Rendering(new FakeJs());
        var (_, list) = await r.RenderListAsync(Rows(60, asked), AuditFilters);

        var html = await r.ActAsync(list, l => l.SearchAsync("Row 5"));

        Assert.Equal("Row 5", asked[^1].Search);
        Assert.Contains("Showing 11 of 11", html);
        Assert.Contains("<li>Row 50</li>", html);
    }

    [Fact]
    [Trait("Category", "E2E")]
    public async Task An_empty_list_says_so_without_offering_to_clear()
    {
        await using var r = new Rendering(new FakeJs());
        var (html, _) = await r.RenderListAsync(Rows(0), AuditFilters, empty: "No changes yet.");

        Assert.Contains("No changes yet.", html);
        Assert.DoesNotContain("Clear filters", html);
        Assert.DoesNotContain("Show more", html);
    }

    [Fact]
    [Trait("Category", "E2E")]
    public async Task The_chosen_filter_is_remembered_under_its_key()
    {
        var js = new FakeJs();
        await using var r = new Rendering(js);
        var (_, list) = await r.RenderListAsync(Rows(60), AuditFilters, remember: "gk:club:audit:filter");

        await r.ActAsync(list, l => l.ChooseFilterAsync("nights"));

        Assert.Contains("nights", js.Stored["gk:club:audit:filter"]);
    }

    // ---------- Sheet (T004) ----------

    [Fact]
    [Trait("Category", "E2E")]
    public async Task The_sheet_keeps_focus_inside_and_Escape_or_Close_dismisses_it()
    {
        string markup;
        await using (var r = new Rendering(new FakeJs()))
        {
            markup = await r.RenderAsync<BottomSheet>(new Dictionary<string, object?>
            {
                [nameof(BottomSheet.Title)] = "Filters",
                [nameof(BottomSheet.ChildContent)] = (RenderFragment)(b => b.AddMarkupContent(0, "<label>Players <input id=\"players\"></label>")),
            });
        }

        var page = await (await app.Browser.NewContextAsync(MyPagesTests.Size(phone: true))).NewPageAsync();
        // A plain file from the app, so nothing else on the page changes the DOM under the sheet; the module comes from the same place pages load it.
        await page.GotoAsync(app.BaseUrl + "/_content/GameKnights.Screens/BottomSheet.razor.js");
        await page.EvaluateAsync("""
            async markup => {
              document.body.innerHTML = '<button id="behind">Behind</button>' + markup;
              window.sheet = await import('/_content/GameKnights.Screens/BottomSheet.razor.js');
              window.closes = 0;
              window.dialogEl = document.querySelector('dialog.sheet');
              window.dialogEl.querySelector('.sheet-close').addEventListener('click', () => window.sheet.close(window.dialogEl));
              window.openSheet = () => window.sheet.open(window.dialogEl, { invokeMethodAsync: () => { window.closes++; return Promise.resolve(); } });
              window.openSheet();
            }
            """, markup);

        var sheet = page.GetByRole(AriaRole.Dialog, new() { Name = "Filters" });
        await Assertions.Expect(sheet).ToBeVisibleAsync();
        // Focus never leaves the sheet: tabbing through it never reaches the button behind it.
        for (var i = 0; i < 4; i++)
        {
            await page.Keyboard.PressAsync("Tab");
            Assert.True(await page.EvaluateAsync<bool>("() => !document.activeElement || document.activeElement === document.body || window.dialogEl.contains(document.activeElement)"));
        }

        await page.Keyboard.PressAsync("Escape");
        await Assertions.Expect(sheet).ToBeHiddenAsync();
        await page.WaitForFunctionAsync("() => window.closes === 1");

        await page.EvaluateAsync("() => window.openSheet()");
        await Assertions.Expect(sheet).ToBeVisibleAsync();
        await sheet.GetByRole(AriaRole.Button, new() { Name = "Close" }).ClickAsync();
        await Assertions.Expect(sheet).ToBeHiddenAsync();
        await page.WaitForFunctionAsync("() => window.closes === 2");
    }

    // ---------- helpers ----------

    private sealed record View(string Show);

    /// <summary>localStorage as the helper reaches it, or storage that throws (private mode, blocked cookies).</summary>
    private sealed class FakeJs(bool blocked = false) : IJSRuntime
    {
        public Dictionary<string, string> Stored { get; } = [];

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => InvokeAsync<TValue>(identifier, CancellationToken.None, args);

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
        {
            if (blocked)
            {
                throw new JSException("SecurityError: storage is blocked");
            }

            switch (identifier)
            {
                case "localStorage.getItem":
                    return ValueTask.FromResult((TValue)(object?)Stored.GetValueOrDefault((string)args![0]!)!);
                case "localStorage.setItem":
                    Stored[(string)args![0]!] = (string)args[1]!;
                    return ValueTask.FromResult(default(TValue)!);
                default:
                    throw new InvalidOperationException(identifier);
            }
        }
    }

    /// <summary>A compact list of strings inside a host that hands back the list, so a test can act on it.</summary>
    private sealed class ListHost : ComponentBase
    {
        [Parameter] public Func<CompactListQuery, Task<PagedResult<string>>> Load { get; set; } = default!;
        [Parameter] public IReadOnlyList<CompactListFilter> Filters { get; set; } = [];
        [Parameter] public string? RememberKey { get; set; }
        [Parameter] public string EmptyText { get; set; } = "Nothing here yet.";
        [Parameter] public Action<CompactList<string>> Captured { get; set; } = default!;

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<CompactList<string>>(0);
            builder.AddAttribute(1, nameof(CompactList<string>.Load), Load);
            builder.AddAttribute(2, nameof(CompactList<string>.Row), (RenderFragment<string>)(row => b => b.AddContent(0, row)));
            builder.AddAttribute(3, nameof(CompactList<string>.Filters), Filters);
            builder.AddAttribute(4, nameof(CompactList<string>.RememberKey), RememberKey);
            builder.AddAttribute(5, nameof(CompactList<string>.EmptyText), EmptyText);
            builder.AddComponentReferenceCapture(6, c => Captured((CompactList<string>)c));
            builder.CloseComponent();
        }
    }

    private sealed class TestNavigation : NavigationManager
    {
        public TestNavigation() => Initialize("http://club.test/", "http://club.test/");
    }

    private sealed class Rendering : IAsyncDisposable
    {
        private readonly ServiceProvider _services;
        private readonly HtmlRenderer _renderer;
        private Microsoft.AspNetCore.Components.Web.HtmlRendering.HtmlRootComponent _root;

        public Rendering(IJSRuntime js)
        {
            _services = new ServiceCollection().AddSingleton(js).AddSingleton<NavigationManager>(new TestNavigation()).AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance).BuildServiceProvider();
            _renderer = new HtmlRenderer(_services, NullLoggerFactory.Instance);
        }

        public Task<string> RenderAsync<T>(IDictionary<string, object?> parameters) where T : IComponent =>
            _renderer.Dispatcher.InvokeAsync(async () =>
            {
                _root = await _renderer.RenderComponentAsync<T>(ParameterView.FromDictionary(parameters));
                await _root.QuiescenceTask;
                return _root.ToHtmlString();
            });

        public async Task<(string Html, CompactList<string> List)> RenderListAsync(
            Func<CompactListQuery, Task<PagedResult<string>>> load, IReadOnlyList<CompactListFilter> filters, string? remember = null, string empty = "Nothing here yet.")
        {
            CompactList<string>? list = null;
            var html = await RenderAsync<ListHost>(new Dictionary<string, object?>
            {
                [nameof(ListHost.Load)] = load,
                [nameof(ListHost.Filters)] = filters,
                [nameof(ListHost.RememberKey)] = remember,
                [nameof(ListHost.EmptyText)] = empty,
                [nameof(ListHost.Captured)] = (Action<CompactList<string>>)(c => list = c),
            });
            return (html, list ?? throw new InvalidOperationException("The list did not render."));
        }

        public Task<string> ActAsync(CompactList<string> list, Func<CompactList<string>, Task> act) =>
            _renderer.Dispatcher.InvokeAsync(async () =>
            {
                await act(list);
                return _root.ToHtmlString();
            });

        public async ValueTask DisposeAsync()
        {
            await _renderer.DisposeAsync();
            await _services.DisposeAsync();
        }
    }
}
