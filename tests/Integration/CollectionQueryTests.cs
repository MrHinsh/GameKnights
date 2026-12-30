using GameKnights.Library.Application;
using GameKnights.Library.Contracts;
using GameKnights.Library.Data;
using GameKnights.Library.Domain;
using GameKnights.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace GameKnights.Tests.Integration;

/// <summary>
/// The Collection (board 21) is filtered, counted, ordered and paged in the database: by name, complexity, owner,
/// mechanism and game type (types and mechanisms queried in SQL), through the migrated SQLite database. Games stored
/// before the change, as JSON written by the old converter, are still read and found.
/// </summary>
public sealed class CollectionQueryTests : IDisposable
{
    private readonly string _file = Path.Combine(Path.GetTempPath(), $"games-{Guid.NewGuid():N}.db");
    private static readonly PersonId Bella = PersonId.New();
    private static readonly PersonId Callum = PersonId.New();
    private static readonly PersonId Daisy = PersonId.New();

    private GamesDbContext NewContext() => new(new DbContextOptionsBuilder<GamesDbContext>()
        .UseSqlite($"Data Source={_file}", s => s.MigrationsHistoryTable("games___Migrations"))
        .Options);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task SeedAsync()
    {
        var now = DateTimeOffset.UtcNow;
        await using var db = NewContext();
        await db.Database.MigrateAsync(Ct);
        db.Games.Add(Game.FromReference(new GameReferenceData(5, "acquire", null, 2, 6, 4, 90, 2.5m, 7.1m,
            Mechanisms: ["Hand Management", "Stock Holding"], GameTypes: [GameTypes.Strategy]), now));
        db.Games.Add(Game.FromReference(new GameReferenceData(11, "Bohnanza", null, 2, 7, 5, 45, 1.6m, 7.0m,
            Mechanisms: ["Trading", "Hand Management"], GameTypes: [GameTypes.Family, GameTypes.Party]), now));
        db.Games.Add(Game.NotOnBgg(new OwnGameInput("Club-made game", 3, 6, 40), Daisy, now));
        var bella = MemberCollection.Start(Bella, "bella", now);
        bella.Merge([new CollectionItem(5, "Acquire", true, false), new CollectionItem(13, "Catan (details on the way)", true, false)], now);
        var callum = MemberCollection.Start(Callum, "callum", now);
        callum.Merge([new CollectionItem(5, "Acquire", true, true), new CollectionItem(11, "Bohnanza", true, false), new CollectionItem(822, "Carcassonne", false, true)], now);
        db.MemberCollections.AddRange(bella, callum);
        await db.SaveChangesAsync(Ct);

        // A game as the old converter stored it: types and mechanisms as plain JSON text.
        await db.Database.ExecuteSqlRawAsync(
            "INSERT INTO games_Game (Id, BggId, Name, MinPlayers, MaxPlayers, PlayingTimeMinutes, Weight, BggRating, FetchedAt, Expansions, Mechanisms, GameTypes) " +
            "VALUES ('6b7d9e1a-0000-4000-8000-000000000042', 42, 'Tigris & Euphrates', 2, 4, 90, '3.5', '7.9', '2026-12-01 00:00:00+00:00', '[]', '[\"Tile Placement\"]', '[\"Strategy\",\"Abstract\"]')",
            Ct);
        await db.Database.ExecuteSqlRawAsync("INSERT INTO games_CollectionEntry (PersonId, BggId, Name, Owned, WantToPlay) VALUES ({0}, 42, 'Tigris & Euphrates', 1, 0)", [Bella.Value], Ct);
    }

    private async Task<(CollectionSlice Slice, List<string> Names)> FindAsync(CollectionFilter filter, int skip = 0, int take = 24)
    {
        await using var db = NewContext();
        var slice = await new MemberCollectionRepository(db).FindAsync(ClubCollection.Query(filter, skip, take), Ct);
        var games = await db.Games.ToListAsync(Ct);
        var entries = await db.CollectionEntries.ToListAsync(Ct);
        var names = slice.Page.Select(k => k.BggId is { } id
            ? games.FirstOrDefault(g => g.BggId == id)?.Name ?? entries.First(e => e.BggId == id).Name
            : games.Single(g => g.Id == k.GameId).Name).ToList();
        return (slice, names);
    }

    [Fact]
    public async Task The_collection_is_owned_games_and_games_not_on_BGG_by_name_ignoring_case_with_its_owners_and_mechanisms()
    {
        await SeedAsync();

        var (all, names) = await FindAsync(new CollectionFilter());

        Assert.Equal(["acquire", "Bohnanza", "Catan (details on the way)", "Club-made game", "Tigris & Euphrates"], names);
        Assert.Equal((5, 5), (all.Total, all.Matching));
        await using var db = NewContext();
        var store = new MemberCollectionRepository(db);
        Assert.Equal(new[] { Bella, Callum, Daisy }.OrderBy(p => p.Value), (await store.GetCollectionOwnersAsync(Ct)).OrderBy(p => p.Value));
        Assert.Equal(["Hand Management", "Stock Holding", "Tile Placement", "Trading"], await store.GetCollectionMechanismsAsync(Ct));
    }

    /// <summary>#45: a member's own status and want-to-play names are read without loading their collection.</summary>
    [Fact]
    public async Task A_members_status_and_wanted_names_are_the_same_as_their_whole_collection_gives_and_load_none_of_it()
    {
        await SeedAsync();
        await using var whole = NewContext();
        await using var db = NewContext();
        var store = new MemberCollectionRepository(db);
        foreach (var person in new[] { Bella, Callum })
        {
            var mine = await whole.MemberCollections.Include(c => c.Entries).SingleAsync(c => c.PersonId == person, Ct);
            Assert.Equal(mine.ToDto(), await store.GetStatusAsync(person, Ct));
            Assert.Equal(mine.Entries.Where(e => e.WantToPlay).Select(e => e.Name).Order(), (await store.GetWantedNamesAsync(person, Ct)).Order());
        }

        Assert.Null(await store.GetStatusAsync(Daisy, Ct));
        Assert.Empty(await store.GetWantedNamesAsync(Daisy, Ct));
        Assert.Empty(db.ChangeTracker.Entries());
    }

    /// <summary>#113: owned or not, most wanted first and then by name ignoring case, a page at a time, narrowed by name.</summary>
    [Fact]
    public async Task Wanted_games_are_ordered_counted_and_paged_in_the_database()
    {
        await SeedAsync();
        await using (var db = NewContext())
        {
            var daisy = MemberCollection.Start(Daisy, "daisy", DateTimeOffset.UtcNow);
            daisy.Merge([new CollectionItem(822, "Carcassonne", false, true), new CollectionItem(42, "Tigris & Euphrates", false, true), new CollectionItem(11, "Bohnanza", true, false)], DateTimeOffset.UtcNow);
            db.MemberCollections.Add(daisy);
            await db.SaveChangesAsync(Ct);
        }

        await using var read = NewContext();
        var games = new MemberCollectionRepository(read);
        var first = await games.FindWantedAsync(null, 0, 2, Ct);
        Assert.Equal((3, 822, 5), (first.Total, first.Page[0], first.Page[1]));
        Assert.Equal([42], (await games.FindWantedAsync(null, 2, 2, Ct)).Page);
        Assert.Equal([42], (await games.FindWantedAsync("& EU", 0, 24, Ct)).Page);
        Assert.Equal(0, (await games.FindWantedAsync("100%", 0, 24, Ct)).Total);
    }

    [Fact]
    public async Task Weights_are_read_with_the_ids_and_nothing_else_of_the_games_and_a_game_the_club_does_not_have_is_left_out()
    {
        await SeedAsync();
        await using var seeded = NewContext();
        var games = await seeded.Games.ToListAsync(Ct);
        var (acquire, own) = (games.Single(g => g.BggId == 5).Id, games.Single(g => g.BggId is null).Id);
        List<string> sql = [];
        await using var db = new GamesDbContext(new DbContextOptionsBuilder<GamesDbContext>().UseSqlite($"Data Source={_file}")
            .LogTo(sql.Add, [Microsoft.EntityFrameworkCore.Diagnostics.RelationalEventId.CommandExecuted]).Options);

        var weights = await new GameQueries(new GameRepository(db)).GetWeightsAsync([acquire, own, acquire, GameId.New()], Ct);

        Assert.Equal(new Dictionary<GameId, decimal> { [acquire] = 2.5m, [own] = 0m }, weights);
        Assert.Contains("SELECT \"g\".\"Id\", \"g\".\"Weight\"", Assert.Single(sql), StringComparison.Ordinal);
        Assert.Empty(db.ChangeTracker.Entries());
    }

    [Fact]
    public async Task Each_filter_runs_in_the_database()
    {
        await SeedAsync();

        Assert.Equal(["Bohnanza"], (await FindAsync(new CollectionFilter(Name: "BOHN"))).Names);
        Assert.Equal(["Tigris & Euphrates"], (await FindAsync(new CollectionFilter(Name: "& eu"))).Names);
        Assert.Equal(["Bohnanza"], (await FindAsync(new CollectionFilter(Complexities: ["Light"]))).Names);
        Assert.Equal(["acquire"], (await FindAsync(new CollectionFilter(Complexities: ["Medium"]))).Names);
        Assert.Equal(["Catan (details on the way)", "Club-made game"], (await FindAsync(new CollectionFilter(Complexities: [WeightBands.NotRated]))).Names);
        Assert.Empty((await FindAsync(new CollectionFilter(Complexities: ["Enormous"]))).Names);
        Assert.Equal(["acquire", "Catan (details on the way)", "Tigris & Euphrates"], (await FindAsync(new CollectionFilter(Owners: [Bella]))).Names);
        Assert.Equal(["Club-made game"], (await FindAsync(new CollectionFilter(Owners: [Daisy]))).Names);
        Assert.Equal(["acquire", "Bohnanza"], (await FindAsync(new CollectionFilter(Mechanisms: ["Hand Management"]))).Names);
        Assert.Equal(["Tigris & Euphrates"], (await FindAsync(new CollectionFilter(Mechanisms: ["Tile Placement"]))).Names);
        // Several in one filter: any of them; across filters: all.
        Assert.Equal(["acquire", "Bohnanza"], (await FindAsync(new CollectionFilter(Complexities: ["Light", "Medium"]))).Names);
        Assert.Equal(["acquire", "Bohnanza", "Tigris & Euphrates"], (await FindAsync(new CollectionFilter(Mechanisms: ["Hand Management", "Tile Placement"]))).Names);
        Assert.Equal(["acquire", "Catan (details on the way)", "Club-made game", "Tigris & Euphrates"], (await FindAsync(new CollectionFilter(Owners: [Bella, Daisy]))).Names);
        Assert.Equal(["acquire"], (await FindAsync(new CollectionFilter(Complexities: ["Light", "Medium"], Owners: [Bella, Daisy]))).Names);
    }

    [Fact]
    public async Task Game_types_match_any_chosen_and_Unclassified_matches_a_game_with_none_including_stored_ones()
    {
        await SeedAsync();

        Assert.Equal(["acquire", "Tigris & Euphrates"], (await FindAsync(new CollectionFilter(GameTypes: [GameTypes.Strategy]))).Names);
        Assert.Equal(["Bohnanza", "Tigris & Euphrates"], (await FindAsync(new CollectionFilter(GameTypes: [GameTypes.Abstract, GameTypes.Party]))).Names);
        Assert.Equal(["Catan (details on the way)", "Club-made game"], (await FindAsync(new CollectionFilter(GameTypes: [GameTypes.Unclassified]))).Names);

        await using var db = NewContext();
        var kept = await db.Games.SingleAsync(g => g.BggId == 42, Ct);
        Assert.Equal([GameTypes.Strategy, "Abstract"], kept.GameTypes);
        Assert.Equal(["Tile Placement"], kept.Mechanisms);
    }

    [Fact]
    public async Task Pages_are_taken_in_the_database_after_the_count()
    {
        await SeedAsync();

        var (second, names) = await FindAsync(new CollectionFilter(), skip: 2, take: 2);

        Assert.Equal(["Catan (details on the way)", "Club-made game"], names);
        Assert.Equal((5, 5), (second.Total, second.Matching));
    }

    [Fact]
    public async Task Sorts_run_in_the_database_most_wanted_by_host_or_by_name_then_by_name()
    {
        await SeedAsync();
        CollectionFilter all = new();

        Assert.Equal(["acquire", "Bohnanza", "Catan (details on the way)", "Club-made game", "Tigris & Euphrates"],
            (await FindSortedAsync(all with { Sort = GameSorts.ByName })).Names);
        Assert.Equal(["acquire", "Bohnanza", "Catan (details on the way)", "Club-made game", "Tigris & Euphrates"],
            (await FindSortedAsync(all with { Sort = GameSorts.MostWanted })).Names);
        Assert.Equal(["Club-made game", "acquire", "Bohnanza", "Catan (details on the way)", "Tigris & Euphrates"],
            (await FindSortedAsync(all with { Sort = GameSorts.ByHost }, [Daisy, Callum, Bella])).Names);
        Assert.Equal(["acquire", "Catan (details on the way)", "Tigris & Euphrates", "Bohnanza", "Club-made game"],
            (await FindSortedAsync(all with { Sort = GameSorts.ByHost }, [Bella, Callum, Daisy])).Names);

        // A sort pages like any other order: the second page of most wanted, after the one game wanted.
        var (_, page2) = await FindSortedAsync(all with { Sort = GameSorts.MostWanted }, skip: 1, take: 2);
        Assert.Equal(["Bohnanza", "Catan (details on the way)"], page2);
    }

    [Fact]
    public void A_sort_not_offered_falls_back_to_A_to_Z()
    {
        Assert.Equal(GameSorts.MostWanted, GameSorts.Parse(" WANTED "));
        Assert.Equal(GameSorts.ByName, GameSorts.Parse("rating"));
        Assert.Equal(GameSorts.ByName, CollectionQuery.Filter(null, null, null, null, null, gameTypes: null, sort: null).Sort);
    }

    private async Task<(CollectionSlice Slice, List<string> Names)> FindSortedAsync(
        CollectionFilter filter, IReadOnlyList<PersonId>? hostOrder = null, int skip = 0, int take = 24)
    {
        await using var db = NewContext();
        var slice = await new MemberCollectionRepository(db).FindAsync(
            ClubCollection.Query(filter, skip, take) with { Sort = GameSorts.Parse(filter.Sort), HostOrder = hostOrder }, Ct);
        var games = await db.Games.ToListAsync(Ct);
        var entries = await db.CollectionEntries.ToListAsync(Ct);
        return (slice, slice.Page.Select(k => k.BggId is { } id
            ? games.FirstOrDefault(g => g.BggId == id)?.Name ?? entries.First(e => e.BggId == id).Name
            : games.Single(g => g.Id == k.GameId).Name).ToList());
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        File.Delete(_file);
    }
}
