using System.Net;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.RenderTree;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.HtmlRendering.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.JSInterop;

#pragma warning disable BL0006 // The framework's own renderer is the only one a test can ask to render a live component with no circuit.

namespace GameKnights.Tests.E2E;

/// <summary>A browser that runs no script: a component that asks it to is refused.</summary>
internal sealed class NoScript : IJSRuntime
{
    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => throw new NotSupportedException(identifier);
    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) => throw new NotSupportedException(identifier);
}

/// <summary>A component rendered with no circuit, with everything inside it: a test can read its text and press its buttons.</summary>
internal sealed class LiveComponent(ServiceProvider services) : StaticHtmlRenderer(services, NullLoggerFactory.Instance), IAsyncDisposable
{
    private int _id;

    /// <summary>Whether it is the live page, or the first draw on the server, which nobody can press anything on.</summary>
    public bool Interactive { get; init; }

    protected override RendererInfo RendererInfo => new(Interactive ? "Server" : "Static", Interactive);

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

    /// <summary>What ended it: an exception nothing in it caught, which would take a live page down. Null while it goes on.</summary>
    public Exception? Ended { get; private set; }

    protected override void HandleException(Exception exception) => Ended = exception;

    /// <summary>Waits until this is so, or 10 seconds.</summary>
    public async Task UntilAsync(Func<bool> so)
    {
        for (var tries = 0; tries < 400 && !await Dispatcher.InvokeAsync(so); tries++)
        {
            await Task.Delay(25);
        }
    }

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

    /// <summary>A page that names its own render mode is rendered here like any other component.</summary>
    protected override IComponent ResolveComponentForRenderMode(Type componentType, int? parentComponentId, IComponentActivator componentActivator, IComponentRenderMode renderMode) =>
        componentActivator.CreateInstance(componentType);

    /// <summary>What the input with this id shows.</summary>
    public string? Value(string id) => Attribute("id", id, "value").AttributeValue?.ToString();

    /// <summary>Gives the input with this label a value, as typing or ticking would, and waits for all it does.</summary>
    public Task ChangeAsync(string label, object value) => Dispatcher.InvokeAsync(() =>
        DispatchEventAsync(Attribute("aria-label", label, "onchange").AttributeEventHandlerId, null, new ChangeEventArgs { Value = value }));

    /// <summary>An attribute of the one input whose other attribute has this value; an empty frame when it has none.</summary>
    private RenderTreeFrame Attribute(string by, string value, string name) => Frames(_id).SelectMany(frames => Enumerable.Range(0, frames.Length)
            .Where(i => frames[i].FrameType == RenderTreeFrameType.Element && frames[i].ElementName == "input")
            .Select(i => frames[(i + 1)..(i + frames[i].ElementSubtreeLength)].TakeWhile(f => f.FrameType == RenderTreeFrameType.Attribute).ToArray()))
        .Single(a => a.Any(f => f.AttributeName == by && (string?)f.AttributeValue == value))
        .FirstOrDefault(f => f.AttributeName == name);

    async ValueTask IAsyncDisposable.DisposeAsync()
    {
        await DisposeAsync();
        await services.DisposeAsync();
    }
}
