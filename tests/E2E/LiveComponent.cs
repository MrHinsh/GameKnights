using System.Net;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.RenderTree;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.HtmlRendering.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

#pragma warning disable BL0006 // The framework's own renderer is the only one a test can ask to render a live component with no circuit.

namespace GameKnights.Tests.E2E;

/// <summary>A component rendered with no circuit, with everything inside it: a test can read its text and press its buttons.</summary>
internal sealed class LiveComponent(ServiceProvider services) : StaticHtmlRenderer(services, NullLoggerFactory.Instance), IAsyncDisposable
{
    private int _id;

    /// <summary>Starts it, without waiting for what it asks for.</summary>
    public Task StartAsync<TComponent>(Dictionary<string, object?> parameters) where TComponent : IComponent => Dispatcher.InvokeAsync(() =>
    {
        _id = AssignRootComponentId(InstantiateComponent(typeof(TComponent)));
        _ = RenderRootComponentAsync(_id, ParameterView.FromDictionary(parameters));
    });

    /// <summary>Gives it other parameters, as its page would.</summary>
    public Task SetAsync(Dictionary<string, object?> parameters) => Dispatcher.InvokeAsync(() => { _ = RenderRootComponentAsync(_id, ParameterView.FromDictionary(parameters)); });

    /// <summary>The frames of the component and of every component in it, each component's own together.</summary>
    private IEnumerable<RenderTreeFrame[]> Frames(int id)
    {
        var range = GetCurrentRenderTreeFrames(id);
        var frames = range.Array[..range.Count];
        return frames.Where(f => f.FrameType == RenderTreeFrameType.Component).SelectMany(f => Frames(f.ComponentId)).Prepend(frames);
    }

    /// <summary>What it says, in the order it shows.</summary>
    public string Text() => Text(_id);

    private string Text(int id)
    {
        var range = GetCurrentRenderTreeFrames(id);
        return string.Concat(range.Array[..range.Count].Select(f => f.FrameType switch
        {
            RenderTreeFrameType.Text => f.TextContent,
            RenderTreeFrameType.Markup => WebUtility.HtmlDecode(f.MarkupContent),
            RenderTreeFrameType.Component => Text(f.ComponentId),
            _ => "",
        }));
    }

    /// <summary>The text of the one element with this role; null when there is none.</summary>
    public string? Role(string role) => Frames(_id).SelectMany(frames => Enumerable.Range(0, frames.Length)
            .Where(i => frames[i].FrameType == RenderTreeFrameType.Element
                && frames[(i + 1)..(i + frames[i].ElementSubtreeLength)].TakeWhile(f => f.FrameType == RenderTreeFrameType.Attribute)
                    .Any(f => f.AttributeName == "role" && (string?)f.AttributeValue == role))
            .Select(i => string.Concat(frames[i..(i + frames[i].ElementSubtreeLength)].Select(f => f.FrameType switch
            {
                RenderTreeFrameType.Text => f.TextContent,
                RenderTreeFrameType.Markup => WebUtility.HtmlDecode(f.MarkupContent),
                _ => "",
            }))))
        .SingleOrDefault();

    /// <summary>The keys of its list items that are numbers.</summary>
    public int[] ItemKeys() => [.. Frames(_id).SelectMany(f => f).Where(f => f.FrameType == RenderTreeFrameType.Element && f.ElementName == "li" && f.ElementKey is int).Select(f => (int)f.ElementKey)];

    /// <summary>Lets everything already answered reach it.</summary>
    public Task SettleAsync() => Dispatcher.InvokeAsync(() => { });

    /// <summary>Presses the button with these words; waits for all it does, unless told not to.</summary>
    public Task ClickAsync(string button, bool wait = true) => Dispatcher.InvokeAsync(() =>
    {
        var element = Frames(_id).SelectMany(frames => Enumerable.Range(0, frames.Length)
                .Where(i => frames[i].FrameType == RenderTreeFrameType.Element && frames[i].ElementName == "button")
                .Select(i => frames[i..(i + frames[i].ElementSubtreeLength)]))
            .Single(f => f.Any(x => (x.FrameType == RenderTreeFrameType.Text && x.TextContent == button) || (x.FrameType == RenderTreeFrameType.Markup && x.MarkupContent == button)));
        var done = DispatchEventAsync(element.Single(x => x.FrameType == RenderTreeFrameType.Attribute && x.AttributeName == "onclick").AttributeEventHandlerId, null, new MouseEventArgs());
        return wait ? done : Task.CompletedTask;
    });

    async ValueTask IAsyncDisposable.DisposeAsync()
    {
        await DisposeAsync();
        await services.DisposeAsync();
    }
}
