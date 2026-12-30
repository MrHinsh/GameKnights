using GameKnights.Library.Application;
using GameKnights.Library.Contracts;

namespace GameKnights.Library.Data;

/// <summary>Remembered searches in memory: one for the life of the site.</summary>
public sealed class MemoryRememberedBggSearches : IRememberedBggSearches
{
    private readonly Lock _lock = new();
    private readonly Dictionary<string, RememberedSearch> _held = new(StringComparer.Ordinal);
    private readonly Queue<string> _oldestFirst = new();
    private readonly Dictionary<string, Task<RememberedSearch>> _asking = new(StringComparer.Ordinal);
    private readonly Dictionary<string, DetailsAsk> _askingDetails = new(StringComparer.Ordinal);

    private sealed record DetailsAsk(IReadOnlyCollection<int> BggIds, Task<IReadOnlyList<GameReferenceData>> Answer);

    public Task<RememberedSearch> GetOrAskAsync(string key, Func<CancellationToken, Task<RememberedSearch>> ask, CancellationToken ct)
    {
        lock (_lock)
        {
            if (_held.TryGetValue(key, out var held))
            {
                return Task.FromResult(held);
            }

            if (!_asking.TryGetValue(key, out var asking))
            {
                asking = _asking[key] = Alone(() => AskAsync(key, ask));
            }

            return asking.WaitAsync(ct);
        }
    }

    public Task<IReadOnlyList<GameReferenceData>> GetOrAskDetailsAsync(
        string key, IReadOnlyCollection<int> bggIds,
        Func<IReadOnlyCollection<int>, CancellationToken, Task<IReadOnlyList<GameReferenceData>>> ask, CancellationToken ct)
    {
        lock (_lock)
        {
            // Another caller's call will do when it asks for all of these: one that found some of them saved asks for fewer.
            if (!_askingDetails.TryGetValue(key, out var asking) || bggIds.Except(asking.BggIds).Any())
            {
                asking = _askingDetails[key] = new DetailsAsk(bggIds, Alone(() => AskDetailsAsync(key, bggIds, ask)));
            }

            return asking.Answer.WaitAsync(ct);
        }
    }

    private async Task<RememberedSearch> AskAsync(string key, Func<CancellationToken, Task<RememberedSearch>> ask)
    {
        try
        {
            var found = await ask(CancellationToken.None).ConfigureAwait(false);
            lock (_lock)
            {
                if (_held.TryAdd(key, found))
                {
                    _oldestFirst.Enqueue(key);
                }

                while (_held.Count > IRememberedBggSearches.MaxSearches)
                {
                    _held.Remove(_oldestFirst.Dequeue());
                }
            }

            return found;
        }
        finally
        {
            lock (_lock)
            {
                _asking.Remove(key);
            }
        }
    }

    private async Task<IReadOnlyList<GameReferenceData>> AskDetailsAsync(
        string key, IReadOnlyCollection<int> bggIds, Func<IReadOnlyCollection<int>, CancellationToken, Task<IReadOnlyList<GameReferenceData>>> ask)
    {
        try
        {
            var details = await ask(bggIds, CancellationToken.None).ConfigureAwait(false);
            lock (_lock)
            {
                if (_held.TryGetValue(key, out var held))
                {
                    _held[key] = held.With(bggIds, details);
                }
            }

            return details;
        }
        finally
        {
            lock (_lock)
            {
                if (_askingDetails.TryGetValue(key, out var asking) && ReferenceEquals(asking.BggIds, bggIds))
                {
                    _askingDetails.Remove(key);
                }
            }
        }
    }

    /// <summary>
    /// Runs the ask apart from the caller that started it, who may leave while others wait: not on its page's thread, and
    /// with a failure nobody is left to see taken as seen.
    /// </summary>
    private static Task<T> Alone<T>(Func<Task<T>> ask)
    {
        var running = Task.Run(ask);
        _ = running.ContinueWith(t => _ = t.Exception, CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);
        return running;
    }
}
