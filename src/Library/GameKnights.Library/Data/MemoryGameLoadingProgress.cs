using GameKnights.Library.Application;

namespace GameKnights.Library.Data;

/// <summary>Loading progress in memory: one for the life of the site.</summary>
public sealed class MemoryGameLoadingProgress : IGameLoadingProgress
{
    private readonly Lock _lock = new();
    private readonly HashSet<int> _unknown = [];
    private int _carryOnAfter;

    public IReadOnlyCollection<int> UnknownBggIds
    {
        get
        {
            lock (_lock)
            {
                return [.. _unknown];
            }
        }
    }

    public void AddUnknown(IEnumerable<int> bggIds)
    {
        lock (_lock)
        {
            _unknown.UnionWith(bggIds);
        }
    }

    public int CarryOnAfterBggId
    {
        get => Volatile.Read(ref _carryOnAfter);
        set => Volatile.Write(ref _carryOnAfter, value);
    }
}
