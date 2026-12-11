using System.Collections.Concurrent;
using GameKnights.Library.Contracts;

namespace GameKnights.Games.Reference.Recorded;

/// <summary>
/// A recorded stand-in for BGG's collection API, used locally and in tests: collections are recorded by
/// username (a test records one from its own data); a username with none recorded has an empty collection.
/// </summary>
public sealed class RecordedCollections : IMemberCollectionImport
{
    private readonly ConcurrentDictionary<string, IReadOnlyList<CollectionItem>> _collections = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Record (or replace) what BGG returns for this username.</summary>
    public void Record(string bggUsername, IReadOnlyList<CollectionItem> items) => _collections[bggUsername.Trim()] = items;

    public Task<IReadOnlyList<CollectionItem>?> ReadAsync(string bggUsername, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<CollectionItem>?>(_collections.TryGetValue(bggUsername.Trim(), out var items) ? items : []);
}
