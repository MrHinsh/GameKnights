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
/// New night when the club's defaults can't be read (#113): the page says why, and no night can be made, as its empty fields are
/// not the club's settings. Once they are read, the limit is the club's until it is changed, and emptied it is none.
/// </summary>
public class NewNightWithoutClubDefaultsTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("12")]
    public async Task No_night_can_be_made_while_the_clubs_settings_are_unread(string? typed)
    {
        var (page, _, services) = await FilledInAsync(read: false, typed);
        await using var closing = services;
        await using var closingPage = page;

        Assert.Single(page.Texts(), t => t == Defaults.Why);
        Assert.True(page.IsDisabled("Create night"));
    }

    [Theory]
    [InlineData(null, 9)]
    [InlineData("", 0)]
    [InlineData("12", 12)]
    public async Task The_limit_is_the_clubs_until_it_is_changed_and_none_once_emptied(string? typed, int sent)
    {
        var (page, defaults, services) = await FilledInAsync(read: true, typed);
        await using var closing = services;
        await using var closingPage = page;

        Assert.DoesNotContain(Defaults.Why, page.Texts());
        Assert.False(page.IsDisabled("Create night"));
        await page.ClickAsync("Create night");

        Assert.Equal(sent, Assert.Single(defaults.Created).Capacity);
    }

    /// <summary>New night with a date and a start, and a limit when one is typed.</summary>
    private static async Task<(LivePage Page, Defaults Club, ServiceProvider Services)> FilledInAsync(bool read, string? typed)
    {
        var api = DispatchProxy.Create<IClubApi, Defaults>();
        var defaults = (Defaults)(object)api;
        defaults.Read = read;
        var services = new ServiceCollection().AddSingleton(api).AddSingleton<NavigationManager>(new Here())
            .AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance).BuildServiceProvider();
        var page = new LivePage(services);
        await page.OpenAsync<OneOffNight>();
        await page.SetAsync("odate", "2030-05-06");
        // As a browser's time field gives it to the page: with its seconds.
        await page.SetAsync("ostart", "19:00:00");
        if (typed is not null)
        {
            await page.SetAsync("ocap", typed);
        }

        return (page, defaults, services);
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
            f => Says(f, text));

        public bool IsDisabled(string button) => Element(f => Says(f, button))
            .Any(x => x.FrameType == RenderTreeFrameType.Attribute && x.AttributeName == "disabled" && x.AttributeValue is not false);

        private static bool Says(RenderTreeFrame[] element, string text) =>
            element.Any(x => (x.FrameType == RenderTreeFrameType.Text && x.TextContent == text) || (x.FrameType == RenderTreeFrameType.Markup && x.MarkupContent == text));

        /// <summary>The one field or button that fits.</summary>
        private RenderTreeFrame[] Element(Func<RenderTreeFrame[], bool> fits)
        {
            var frames = Frames();
            return Enumerable.Range(0, frames.Length).Where(i => frames[i].FrameType == RenderTreeFrameType.Element)
                .Select(i => frames[i..(i + frames[i].ElementSubtreeLength)])
                .Single(f => f[0].ElementName is "input" or "button" && fits(f));
        }

        private Task RaiseAsync(string name, EventArgs args, Func<RenderTreeFrame[], bool> element) => Dispatcher.InvokeAsync(() =>
            DispatchEventAsync(Element(element).Single(x => x.FrameType == RenderTreeFrameType.Attribute && x.AttributeName == name).AttributeEventHandlerId, null, args));
    }
}
