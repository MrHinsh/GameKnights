using System.Reflection;
using GameKnights.Api.Client;
using GameKnights.Library.Contracts;
using GameKnights.Selection.Modes.Democracy.Razor;
using GameKnights.SharedKernel;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.HtmlRendering.Infrastructure;
using Microsoft.AspNetCore.Components.RenderTree;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.JSInterop;

#pragma warning disable BL0006 // The framework's own renderer is the only one a test can ask to render a live column with no circuit.

namespace GameKnights.Tests.E2E;

/// <summary>
/// Sheet view's Useful links (#113) when what it reads is not what it hoped for: a member's own list that can't be fetched
/// or that BoardGameGeek could not give, and lists read again while someone presses "Show more".
/// </summary>
public class UsefulLinksReadingTests
{
    private const string Add = "Add your BGG username on My account.";
    private const string Change = "To change your list:";

    [Fact]
    public async Task A_member_whose_own_list_doesnt_load_is_told_so_and_not_asked_for_a_username()
    {
        await using var column = await OpenAsync(ApiResult<MyWantToPlayView>.Fail("http-500", "Internal Server Error"), [[1]]);

        Assert.Contains("Your list didn't load.", column.Text());
        Assert.DoesNotContain("Internal Server Error", column.Text());
        Assert.True(column.Text().IndexOf("Try again", StringComparison.Ordinal) < column.Text().IndexOf(Change, StringComparison.Ordinal));
        Assert.Contains(Change, column.Text());
        Assert.Equal([1], column.Games());
        Assert.DoesNotContain(Add, column.Text());
    }

    [Fact]
    public async Task A_member_whose_list_BoardGameGeek_could_not_give_is_told_why()
    {
        const string why = "BoardGameGeek has no user called \"fake-user\". Check your BGG username on My account.";
        await using var column = await OpenAsync(ApiResult<MyWantToPlayView>.Success(new("fake-user", [], "Failed", null, why)), [[1]]);

        Assert.Contains(why, column.Text());
        Assert.DoesNotContain("Try again", column.Text());
        Assert.Contains(Change, column.Text());
    }

    [Fact]
    public async Task Show_more_shows_each_game_once_when_one_moves_to_the_next_page()
    {
        // Between the two reads game 6 dropped a place, so the second page starts with it again.
        await using var column = await OpenAsync(ApiResult<MyWantToPlayView>.Success(new(null, [], null, null, null)), [[1, 2, 3, 4, 5, 6], [6, 7]]);
        Assert.Contains(Add, column.Text());

        await column.ClickAsync("Show more");

        Assert.Equal([1, 2, 3, 4, 5, 6, 7], column.Games());
        Assert.DoesNotContain("Show more", column.Text());
    }

    private static async Task<Column> OpenAsync(ApiResult<MyWantToPlayView> mine, int[][] pages)
    {
        var api = DispatchProxy.Create<IClubApi, Lists>();
        ((Lists)(object)api).Mine = mine;
        ((Lists)(object)api).Pages = pages;
        var services = new ServiceCollection().AddSingleton(api).AddSingleton<NavigationManager>(new Here()).AddSingleton<IJSRuntime>(new NoScript())
            .AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance).BuildServiceProvider();
        var column = new Column(services);
        await column.OpenAsync();
        return column;
    }

    /// <summary>What members want to play in the pages given, six to a page, and the member's own list.</summary>
    public class Lists : DispatchProxy
    {
        public ApiResult<MyWantToPlayView> Mine { get; set; } = null!;
        public int[][] Pages { get; set; } = [];

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            switch (targetMethod!.Name)
            {
                case nameof(IClubApi.GetMyWantToPlayAsync):
                    return Task.FromResult(Mine);
                case nameof(IClubApi.GetClubWantToPlayAsync):
                    var page = (int)args![Array.FindIndex(targetMethod.GetParameters(), p => p.Name == "page")]!;
                    return Task.FromResult(ApiResult<ClubWantToPlayView>.Success(new(
                        [.. Pages[page - 1].Select(id => new WantToPlayGameView(id, $"Game {id}", null, ["Bella"]))], Pages.Sum(p => p.Length), page, 6)));
                default:
                    throw new NotSupportedException(targetMethod.Name);
            }
        }
    }

    private sealed class Here : NavigationManager
    {
        public Here() => Initialize("http://localhost/", "http://localhost/n/club");
    }

    private sealed class NoScript : IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => throw new NotSupportedException(identifier);
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) => throw new NotSupportedException(identifier);
    }

    /// <summary>The column rendered with no circuit, whose text a test can read and whose buttons it can press.</summary>
    private sealed class Column(ServiceProvider services) : StaticHtmlRenderer(services, NullLoggerFactory.Instance), IAsyncDisposable
    {
        private int _id;

        public Task OpenAsync() => Dispatcher.InvokeAsync(async () =>
        {
            var component = InstantiateComponent(typeof(UsefulLinks));
            _id = AssignRootComponentId(component);
            await RenderRootComponentAsync(_id, ParameterView.FromDictionary(new Dictionary<string, object?> { ["Link"] = "club", ["SignedIn"] = true }));
        });

        private RenderTreeFrame[] Frames()
        {
            var frames = GetCurrentRenderTreeFrames(_id);
            return frames.Array[..frames.Count];
        }

        public string Text() => string.Concat(Frames().Select(f => f.FrameType switch
        {
            RenderTreeFrameType.Text => f.TextContent,
            RenderTreeFrameType.Markup => f.MarkupContent,
            _ => "",
        }));

        public int[] Games() => [.. Frames().Where(f => f.FrameType == RenderTreeFrameType.Element && f.ElementName == "li" && f.ElementKey is int).Select(f => (int)f.ElementKey)];

        public Task ClickAsync(string button) => Dispatcher.InvokeAsync(() =>
        {
            var frames = Frames();
            var element = Enumerable.Range(0, frames.Length).Where(i => frames[i].FrameType == RenderTreeFrameType.Element && frames[i].ElementName == "button")
                .Select(i => frames[i..(i + frames[i].ElementSubtreeLength)])
                .Single(f => f.Any(x => (x.FrameType == RenderTreeFrameType.Text && x.TextContent == button) || (x.FrameType == RenderTreeFrameType.Markup && x.MarkupContent == button)));
            return DispatchEventAsync(element.Single(x => x.FrameType == RenderTreeFrameType.Attribute && x.AttributeName == "onclick").AttributeEventHandlerId, null, new MouseEventArgs());
        });

        async ValueTask IAsyncDisposable.DisposeAsync()
        {
            await DisposeAsync();
            await services.DisposeAsync();
        }
    }
}
