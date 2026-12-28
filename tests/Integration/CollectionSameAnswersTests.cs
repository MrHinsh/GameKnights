using GameKnights.Library.Application;
using GameKnights.Library.Contracts;
using GameKnights.Library.Data;
using GameKnights.Library.Domain;
using GameKnights.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace GameKnights.Tests.Integration;

/// <summary>
/// #45: for every filter, sort and page, the Collection's store gives the games, totals and counts worked out here by
/// hand from the same club, game by game.
/// </summary>
public sealed class CollectionSameAnswersTests : IAsyncLifetime
{
    private static readonly PersonId Ada = PersonId.New();
    private static readonly PersonId Ben = PersonId.New();
    private static readonly PersonId Cal = PersonId.New();
    private static readonly string[] AllMechanisms = ["Hand Management", "Tile Placement", "Trading"];
    private static readonly string[] SomeTypes = [GameTypes.Strategy, GameTypes.Party];

    private readonly string _file = Path.Combine(Path.GetTempPath(), $"collection-{Guid.NewGuid():N}.db");

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private GamesDbContext NewContext() => new(new DbContextOptionsBuilder<GamesDbContext>()
        .UseSqlite($"Data Source={_file}", s => s.MigrationsHistoryTable("games___Migrations"))
        .Options);

    /// <summary>
    /// 90 games on BGG, a sixth of them with no details yet, owned and wanted in different mixes, some named differently in
    /// their owners' lists, and 6 not on BGG.
    /// </summary>
    public async ValueTask InitializeAsync()
    {
        var now = DateTimeOffset.UtcNow;
        await using var db = NewContext();
        await db.Database.MigrateAsync(Ct);
        foreach (var i in Enumerable.Range(1, 90).Where(i => i % 6 != 0))
        {
            db.Games.Add(Game.FromReference(new GameReferenceData(i, Name(i), null, 1 + i % 3, 2 + i % 5, 3, 15 * (1 + i % 9), i % 11 * 0.45m, 7m,
                Mechanisms: [.. AllMechanisms.Where((_, m) => i % (m + 2) == 0)], GameTypes: [.. SomeTypes.Where((_, t) => i % (t + 3) == 0)]), now));
        }

        foreach (var i in Enumerable.Range(1, 6))
        {
            db.Games.Add(Game.NotOnBgg(new OwnGameInput($"{(char)('a' + i * 3)} club-made {i}", 2, 2 + i, 20 * i, Weight: i * 0.7m), i % 2 == 0 ? Ada : Cal, now));
        }

        foreach (var (person, n) in new[] { (Ada, 0), (Ben, 1), (Cal, 2) })
        {
            var mine = MemberCollection.Start(person, $"collector{n}", now);
            mine.Merge([.. Enumerable.Range(1, 90).Where(i => (i + n) % 4 != 0)
                .Select(i => new CollectionItem(i, i % 10 == 0 ? $"{Name(i)} as {n}" : Name(i), (i + n) % 3 != 0, i % (n + 2) == 0))], now);
            db.MemberCollections.Add(mine);
        }

        await db.SaveChangesAsync(Ct);
    }

    private static string Name(int i) => $"{(i % 2 == 0 ? "The " : "the ")}{(char)('A' + i * 7 % 26)} game {i:D2}";

    public static TheoryData<string, CollectionFilter> Filters()
    {
        (string Name, CollectionFilter Filter)[] each =
        [
            ("none", new()),
            ("name", new(Name: "THE c")),
            ("no such name", new(Name: "zzz")),
            ("light", new(Complexities: [WeightBands.Light])),
            ("medium or not rated", new(Complexities: [WeightBands.Medium, WeightBands.NotRated])),
            ("unknown band", new(Complexities: ["Enormous"])),
            ("owner", new(Owners: [Ada])),
            ("two owners", new(Owners: [Ben, Cal])),
            ("mechanism", new(Mechanisms: ["Trading"])),
            ("two mechanisms", new(Mechanisms: ["Trading", "Hand Management"])),
            ("type", new(GameTypes: [GameTypes.Party])),
            ("unclassified", new(GameTypes: [GameTypes.Unclassified])),
            ("type or unclassified", new(GameTypes: [GameTypes.Strategy, GameTypes.Unclassified])),
            ("players", new(Players: 5)),
            ("minutes", new(MaxMinutes: 60)),
            ("all of them", new(Name: "game", Complexities: [WeightBands.Light, WeightBands.Medium], Owners: [Ada, Ben], Mechanisms: ["Hand Management", "Tile Placement"],
                GameTypes: [GameTypes.Strategy, GameTypes.Unclassified], Players: 3, MaxMinutes: 120)),
        ];
        var data = new TheoryData<string, CollectionFilter>();
        foreach (var (name, filter) in each)
        {
            foreach (var (sort, _) in GameSorts.All)
            {
                data.Add($"{name}, by {sort}", filter with { Sort = sort });
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Filters), DisableDiscoveryEnumeration = true)]
    public async Task Every_page_has_the_same_games_in_the_same_order_and_the_same_counts(string what, CollectionFilter filter)
    {
        PersonId[] hosts = [Cal, Ada, Ben];
        await using var db = NewContext();
        var (total, expected) = await ByHandAsync(db, filter, hosts);
        var store = new MemberCollectionRepository(db);
        const int size = 20;
        List<string> shown = [];
        for (var skip = 0; skip <= expected.Count; skip += size)
        {
            var slice = await store.FindAsync(ClubCollection.Query(filter, skip, size) with { Sort = GameSorts.Parse(filter.Sort), HostOrder = hosts }, Ct);
            Assert.Equal((what, total, expected.Count), (what, slice.Total, slice.Matching));
            shown.AddRange(slice.Page.Select(k => k.BggId?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? k.GameId!.Value.ToString()));
        }

        Assert.Equal(expected, shown);
        Assert.Equal(expected.Count, await store.CountMatchingAsync(ClubCollection.Query(filter, 0, 0), Ct));
    }

    /// <summary>How many games there are, and those the filter leaves, in order: by BGG id, or game id for one not on BGG.</summary>
    private static async Task<(int Total, List<string> Games)> ByHandAsync(GamesDbContext db, CollectionFilter f, PersonId[] hosts)
    {
        var entries = await db.CollectionEntries.AsNoTracking().ToListAsync(Ct);
        var games = await db.Games.AsNoTracking().ToListAsync(Ct);
        var all = entries.Where(e => e.Owned).GroupBy(e => e.BggId)
            .Select(g => (Id: (int?)g.Key, Game: games.FirstOrDefault(x => x.BggId == g.Key), Name: g.Min(e => e.Name)!, Owners: g.Select(e => e.PersonId).ToList()))
            .Concat(games.Where(g => g.BggId is null).Select(g => (Id: (int?)null, Game: (Game?)g, g.Name, Owners: new List<PersonId> { g.AddedBy!.Value })))
            .Select(r => r with { Name = r.Game?.Name ?? r.Name }).ToList();
        var matching = all.Where(r =>
            (f.Name is null || r.Name.Contains(f.Name, StringComparison.OrdinalIgnoreCase))
            && (f.Complexities is null || f.Complexities.Contains(WeightBands.Of(r.Game?.Weight ?? 0m)))
            && (f.Owners is null || f.Owners.Any(r.Owners.Contains))
            && (f.Mechanisms is null || f.Mechanisms.Any(m => r.Game?.Mechanisms.Contains(m) == true))
            && (f.GameTypes is null || (r.Game?.GameTypes ?? []).Any(f.GameTypes.Contains) || (f.GameTypes.Contains(GameTypes.Unclassified) && (r.Game?.GameTypes ?? []).Count == 0))
            && (f.Players is null || r.Game?.MaxPlayers >= f.Players)
            && (f.MaxMinutes is null || r.Game?.PlayingTimeMinutes <= f.MaxMinutes));
        var ordered = matching
            .OrderBy(r => f.Sort == GameSorts.MostWanted ? -entries.Count(e => e.WantToPlay && e.BggId == r.Id) : 0)
            .ThenBy(r => f.Sort == GameSorts.ByHost ? r.Owners.Min(o => Array.IndexOf(hosts, o)) : 0)
            .ThenBy(r => r.Name, StringComparer.OrdinalIgnoreCase);
        return (all.Count, [.. ordered.Select(r => r.Id?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? r.Game!.Id.ToString())]);
    }

    public ValueTask DisposeAsync()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        File.Delete(_file);
        return ValueTask.CompletedTask;
    }
}
