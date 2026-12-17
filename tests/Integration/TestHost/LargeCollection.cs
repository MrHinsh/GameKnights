using GameKnights.Library.Contracts;

namespace GameKnights.Tests.Integration;

/// <summary>
/// A large anonymised BGG collection for size tests (#56, US5): a made-up username and made-up catalogue ids and
/// names, the same every run. No real member's data.
/// </summary>
public static class LargeCollection
{
    public const string Username = "size-test-collector";

    public const int FirstId = 500_000;

    public static IReadOnlyList<CollectionItem> Items(int games = 2730) =>
        [.. Enumerable.Range(0, games).Select(i => new CollectionItem(FirstId + i, $"Catalogue game {i:D4}", i % 5 != 0, i % 5 == 0 || i % 9 == 0))];

    public static GameReferenceData Details(int bggId) =>
        new(bggId, $"Catalogue game {bggId - FirstId:D4}", null, 2, 4, 3, 45, 2.2m, 6.8m);
}
