using GameKnights.Library.Application;
using GameKnights.Library.Contracts;

namespace GameKnights.Tests.Fakes;

/// <summary>Remembered searches for a test that asks one thing at a time.</summary>
public sealed class FakeRememberedBggSearches : IRememberedBggSearches
{
    private readonly List<(string Key, RememberedSearch Search)> _held = [];

    public IReadOnlyList<string> Keys => [.. _held.Select(h => h.Key)];

    public async Task<RememberedSearch> GetOrAskAsync(string key, Func<CancellationToken, Task<RememberedSearch>> ask, CancellationToken ct)
    {
        if (_held.FirstOrDefault(h => h.Key == key).Search is { } held)
        {
            return held;
        }

        var found = await ask(ct);
        _held.Add((key, found));
        if (_held.Count > IRememberedBggSearches.MaxSearches)
        {
            _held.RemoveAt(0);
        }

        return found;
    }

    public async Task<IReadOnlyList<GameReferenceData>> GetOrAskDetailsAsync(
        string key, IReadOnlyCollection<int> bggIds,
        Func<IReadOnlyCollection<int>, CancellationToken, Task<IReadOnlyList<GameReferenceData>>> ask, CancellationToken ct)
    {
        var details = await ask(bggIds, ct);
        if (_held.FindIndex(h => h.Key == key) is >= 0 and var i)
        {
            _held[i] = (key, _held[i].Search.With(bggIds, details));
        }

        return details;
    }
}

public sealed class FakeGameLoadingProgress : IGameLoadingProgress
{
    private readonly HashSet<int> _unknown = [];

    public IReadOnlyCollection<int> UnknownBggIds => _unknown;

    public void AddUnknown(IEnumerable<int> bggIds) => _unknown.UnionWith(bggIds);

    public int CarryOnAfterBggId { get; set; }
}

/// <summary>Members' BGG collections by username; how each read goes can be set.</summary>
public sealed class FakeBggCollections : IMemberCollectionImport
{
    public Dictionary<string, IReadOnlyList<CollectionItem>> Users { get; } = new(StringComparer.OrdinalIgnoreCase);
    public bool Queued { get; set; }
    /// <summary>How reading each username goes wrong, for those that do.</summary>
    public Dictionary<string, Func<Exception>> Breaks { get; } = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>What happens in the club while BGG is being read, once.</summary>
    public Func<Task>? Meanwhile { get; set; }

    public async Task<IReadOnlyList<CollectionItem>?> ReadAsync(string bggUsername, CancellationToken ct)
    {
        if (Meanwhile is { } meanwhile)
        {
            Meanwhile = null;
            await meanwhile();
        }

        if (Breaks.TryGetValue(bggUsername, out var broken))
        {
            throw broken();
        }

        return Queued ? throw new BggUnavailableException("BGG kept the request queued.") : Users.GetValueOrDefault(bggUsername);
    }
}