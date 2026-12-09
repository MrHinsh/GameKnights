namespace GameKnights.SharedKernel.LiveUpdates;

/// <summary>What changed (Kind, for example "RankedCounts") about which thing (Id, for example a game night).</summary>
public readonly record struct LiveTopic(string Kind, Guid Id);

/// <summary>
/// Port: pushes a change to everyone watching a topic, browsers and server-rendered screens alike.
/// Messages carry only what every watcher may see.
/// </summary>
public interface ILiveUpdates
{
    Task PublishAsync<T>(LiveTopic topic, T message, CancellationToken ct);

    /// <summary>Be told of each message on the topic in this process. Dispose to stop.</summary>
    IDisposable Watch<T>(LiveTopic topic, Action<T> onMessage);
}
