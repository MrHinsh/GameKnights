using GameKnights.SharedKernel.LiveUpdates;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.SharedKernel.LiveUpdates.SignalR;

/// <summary>
/// The live-updates hub. Clients call Watch(id) and then receive Kind(id, message) for every topic
/// about that id; for example RankedCounts(gameNightId, [{ gameId, count }]) (FR-018).
/// </summary>
public sealed class LiveUpdatesHub : Hub
{
    public static string Group(Guid id) => $"live-{id:N}";

    public Task Watch(Guid id) => Groups.AddToGroupAsync(Context.ConnectionId, Group(id));

    public Task Unwatch(Guid id) => Groups.RemoveFromGroupAsync(Context.ConnectionId, Group(id));
}

/// <summary>
/// Adapter for <see cref="ILiveUpdates"/>: sends to hub clients, and to in-process watchers (server-rendered
/// screens whose circuit already runs on the server, so they need no second SignalR connection).
/// </summary>
public sealed class SignalRLiveUpdates(IHubContext<LiveUpdatesHub> hub) : ILiveUpdates
{
    private readonly Lock _gate = new();
    private readonly List<(LiveTopic Topic, Action<object?> OnMessage)> _watchers = [];

    public async Task PublishAsync<T>(LiveTopic topic, T message, CancellationToken ct)
    {
        await hub.Clients.Group(LiveUpdatesHub.Group(topic.Id)).SendAsync(topic.Kind, topic.Id, message, ct);
        await PublishToPagesAsync(topic, message, ct);
    }

    public Task PublishToPagesAsync<T>(LiveTopic topic, T message, CancellationToken ct)
    {
        List<Action<object?>> targets;
        lock (_gate)
        {
            targets = _watchers.Where(w => w.Topic == topic).Select(w => w.OnMessage).ToList();
        }

        foreach (var target in targets)
        {
            target(message);
        }

        return Task.CompletedTask;
    }

    public IDisposable Watch<T>(LiveTopic topic, Action<T> onMessage)
    {
        (LiveTopic, Action<object?>) entry = (topic, m =>
        {
            if (m is T typed)
            {
                onMessage(typed);
            }
        });
        lock (_gate)
        {
            _watchers.Add(entry);
        }

        return new Unwatch(() =>
        {
            lock (_gate)
            {
                _watchers.Remove(entry);
            }
        });
    }

    private sealed class Unwatch(Action action) : IDisposable
    {
        public void Dispose() => action();
    }
}

public static class SignalRLiveUpdatesSetup
{
    public static IServiceCollection AddSignalRLiveUpdates(this IServiceCollection services)
    {
        services.AddSignalR();
        services.AddSingleton<ILiveUpdates, SignalRLiveUpdates>();
        return services;
    }

    /// <summary>Maps the hub at <paramref name="path"/> (the app has always used /hubs/votes).</summary>
    public static IEndpointRouteBuilder MapLiveUpdates(this IEndpointRouteBuilder app, string path)
    {
        app.MapHub<LiveUpdatesHub>(path);
        return app;
    }
}
