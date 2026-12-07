using BoardGameClub.Selection.Application;
using BoardGameClub.SharedKernel;
using Microsoft.AspNetCore.SignalR;

namespace BoardGameClub.Infrastructure.SignalR;

/// <summary>
/// Hub at /hubs/votes. Clients join a game night's group and receive
/// RankedCounts(gameNightId, [{ gameId, count }]): counts only, never who ranked what (FR-018).
/// </summary>
public sealed class VotesHub : Hub
{
    public const string Path = "/hubs/votes";
    public const string RankedCountsMethod = "RankedCounts";

    public static string Group(Guid gameNightId) => $"night-{gameNightId:N}";

    public Task Watch(Guid gameNightId) => Groups.AddToGroupAsync(Context.ConnectionId, Group(gameNightId));

    public Task Unwatch(Guid gameNightId) => Groups.RemoveFromGroupAsync(Context.ConnectionId, Group(gameNightId));
}

public sealed record RankedCountMessage(Guid GameId, int Count);

/// <summary>
/// In-process subscribers to ranked counts, for server-rendered pages whose circuit already
/// runs on the server and so don't need a second SignalR connection.
/// </summary>
public sealed class RankedCountsFeed
{
    private readonly Lock _gate = new();
    private readonly List<(Guid Night, Action<IReadOnlyDictionary<Guid, int>> OnChange)> _watchers = [];

    public IDisposable Watch(Guid night, Action<IReadOnlyDictionary<Guid, int>> onChange)
    {
        var entry = (night, onChange);
        lock (_gate)
        {
            _watchers.Add(entry);
        }

        return new Unsubscribe(() =>
        {
            lock (_gate)
            {
                _watchers.Remove(entry);
            }
        });
    }

    public void Publish(Guid night, IReadOnlyDictionary<Guid, int> counts)
    {
        List<Action<IReadOnlyDictionary<Guid, int>>> targets;
        lock (_gate)
        {
            targets = _watchers.Where(w => w.Night == night).Select(w => w.OnChange).ToList();
        }

        foreach (var target in targets)
        {
            target(counts);
        }
    }

    private sealed class Unsubscribe(Action action) : IDisposable
    {
        public void Dispose() => action();
    }
}

/// <summary>Adapter for <see cref="ILiveVotes"/>: sends to hub clients and to in-process watchers.</summary>
public sealed class SignalRLiveVotes(IHubContext<VotesHub> hub, RankedCountsFeed feed) : ILiveVotes
{
    public async Task RankedCountsChangedAsync(GameNightId night, IReadOnlyList<RankedCount> counts, CancellationToken ct)
    {
        var message = counts.Select(c => new RankedCountMessage(c.GameId.Value, c.Count)).ToList();
        await hub.Clients.Group(VotesHub.Group(night.Value)).SendAsync(VotesHub.RankedCountsMethod, night.Value, message, ct);
        feed.Publish(night.Value, message.ToDictionary(m => m.GameId, m => m.Count));
    }
}
