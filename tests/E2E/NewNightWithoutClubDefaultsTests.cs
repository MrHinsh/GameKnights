using System.Reflection;
using GameKnights.Api.Client;
using GameKnights.GameNights.Contracts;
using GameKnights.GameNights.Razor.Pages.Organiser;
using GameKnights.Membership.Contracts;
using GameKnights.SharedKernel;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.HtmlRendering.Infrastructure;
using Microsoft.AspNetCore.Components.RenderTree;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

#pragma warning disable BL0006 // The framework's own renderer is the only one a test can ask to render a live page with no circuit.

namespace GameKnights.Tests.E2E;

/// <summary>
/// New night when the club's defaults can't be read (#113): the page says why, and leaves the limit out, so the night takes the
/// club's, instead of saying there is none. Only a limit that was read and then emptied, or one given, is sent.
/// </summary>
public class NewNightWithoutClubDefaultsTests
{
    [Theory]
    [InlineData(false, null, null)]
    [InlineData(false, "12", 12)]
    [InlineData(true, null, 9)]
    [InlineData(true, "", 0)]
    public async Task The_limit_is_none_only_when_the_clubs_was_read_and_emptied(bool read, string? typed, int? sent)
    {
        var api = DispatchProxy.Create<IClubApi, Defaults>();
        var defaults = (Defaults)(object)api;
        defaults.Read = read;
        await using var services = new ServiceCollection().AddSingleton(api).AddSingleton<NavigationManager>(new Here())
            .AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance).BuildServiceProvider();
        await using var page = new LivePage(services);

        await page.OpenAsync<OneOffNight>();
        Assert.Equal(read ? 0 : 1, page.Texts().Count(t => t == Defaults.Why));
        await page.SetAsync("odate", "2030-05-06");
        await page.SetAsync("ostart", "19:00");
        if (typed is not null)
        {
            await page.SetAsync("ocap", typed);
        }

        await page.ClickAsync("Create night");

        Assert.Equal(sent, Assert.Single(defaults.Created).Capacity);
    }

    public class Defaults : DispatchProxy
    {
        public const string Why = "Only organisers can change the club's defaults.";

        public bool Read { get; set; }

        public List<OneOffNightRequest> Created { get; } = [];

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            switch (targetMethod!.Name)
            {
                case nameof(IClubApi.GetClubDefaultsAsync):
                    return Task.FromResult(Read
                        ? ApiResult<ClubDefaultsView>.Success(new("Club", "Hall", new(23, 0), null, 9, ""))
                        : ApiResult<ClubDefaultsView>.Fail("organisers-only", Why));
                case nameof(IClubApi.CreateOneOffNightAsync):
                    Created.Add((OneOffNightRequest)args![0]!);
                    return Task.FromResult(ApiResult<GameNightDto>.Fail("not-made", "Not made."));
                default:
                    throw new NotSupportedException(targetMethod.Name);
            }
        }
    }

    private sealed class Here : NavigationManager
    {
        public Here() => Initialize("http://localhost/", "http://localhost/organiser/nights/new");
    }

    /// <summary>A page rendered with no circuit, whose fields and buttons a test can use.</summary>
    private sealed class LivePage(IServiceProvider services) : StaticHtmlRenderer(services, NullLoggerFactory.Instance)
    {
        private int _id;

        protected override IComponent ResolveComponentForRenderMode(Type componentType, int? parentComponentId, IComponentActivator componentActivator, IComponentRenderMode renderMode) =>
            componentActivator.CreateInstance(componentType);

        public Task OpenAsync<T>() where T : IComponent => Dispatcher.InvokeAsync(async () =>
        {
            var component = InstantiateComponent(typeof(T));
            _id = AssignRootComponentId(component);
            await RenderRootComponentAsync(_id);
        });

        private RenderTreeFrame[] Frames()
        {
            var frames = GetCurrentRenderTreeFrames(_id);
            return frames.Array[..frames.Count];
        }

        public IEnumerable<string> Texts() => Frames().Where(f => f.FrameType == RenderTreeFrameType.Text).Select(f => f.TextContent);

        public Task SetAsync(string id, string value) => RaiseAsync("onchange", new ChangeEventArgs { Value = value },
            f => f.Any(x => x.FrameType == RenderTreeFrameType.Attribute && x.AttributeName == "id" && (string?)x.AttributeValue == id));

        public Task ClickAsync(string text) => RaiseAsync("onclick", new MouseEventArgs(),
            f => f.Any(x => (x.FrameType == RenderTreeFrameType.Text && x.TextContent == text) || (x.FrameType == RenderTreeFrameType.Markup && x.MarkupContent == text)));

        private Task RaiseAsync(string name, EventArgs args, Func<RenderTreeFrame[], bool> element) => Dispatcher.InvokeAsync(() =>
        {
            var frames = Frames();
            var handler = Enumerable.Range(0, frames.Length).Where(i => frames[i].FrameType == RenderTreeFrameType.Element)
                .Select(i => frames[i..(i + frames[i].ElementSubtreeLength)])
                .Where(f => f[0].ElementName is "input" or "button" && element(f))
                .Select(f => f.Single(x => x.FrameType == RenderTreeFrameType.Attribute && x.AttributeName == name).AttributeEventHandlerId).Single();
            return DispatchEventAsync(handler, null, args);
        });
    }
}
