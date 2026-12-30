using System.Data.Common;
using GameKnights.Library.Application;
using GameKnights.Library.Contracts;
using GameKnights.Library.Data;
using GameKnights.Library.Domain;
using GameKnights.People.Contracts;
using GameKnights.SharedKernel;
using GameKnights.Tests.Fakes;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;

namespace GameKnights.Tests.Integration;

/// <summary>Finding a game in SQLite: the club's games by name and BGG id, what a search reads, and games saved from several places at once.</summary>
public sealed class GameSearchStorageTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static GameReferenceData Data(int id, string name) =>
        new(id, name, null, 2, 4, 3, 45, 2.1m, 7.5m, Expansions: [new(9000 + id, "An expansion")], Mechanisms: ["Drafting"], GameTypes: [GameTypes.Family]);

    private static Game Saved(int id, string name, bool addOn = false)
    {
        var game = Game.FromReference(Data(id, name), DateTimeOffset.UnixEpoch);
        if (addOn)
        {
            game.MarkAddOn();
        }

        return game;
    }

    /// <summary>Every command sent, as SQL.</summary>
    private sealed class Commands : DbCommandInterceptor
    {
        public List<string> All { get; } = [];

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            All.Add(command.CommandText);
            return ValueTask.FromResult(result);
        }

        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            All.Add(command.CommandText);
            return ValueTask.FromResult(result);
        }
    }

    private static async Task<GameStore> StoreAsync(params Game[] games)
    {
        var store = await GameStore.CreateAsync(Ct);
        await using var db = store.NewContext();
        db.Games.AddRange(games);
        await db.SaveChangesAsync(Ct);
        return store;
    }

    [Theory]
    [InlineData("azul", "AZUL: Duel|Azul")]
    [InlineData("AZ", "AZUL: Duel|Azul")]
    [InlineData("ÉLAN", "Élan|élan vital")]
    [InlineData("élan v", "élan vital")]
    [InlineData("100%", "100% Orange")]
    [InlineData("a_b", "a_b")]
    [InlineData(@"\", @"Back\slash")]
    [InlineData("ticket to ride", "Ticket to Ride")]
    [InlineData("ra in", "Era in Bloom")]
    public async Task The_clubs_games_are_found_in_any_letter_case_with_wildcards_as_typed(string typed, string found)
    {
        await using var store = await StoreAsync(Saved(1, "Azul"), Saved(2, "AZUL: Duel"), Saved(3, "Azul: Tiles", addOn: true), Saved(4, "Élan"), Saved(5, "élan vital"),
            Saved(6, "Elan"), Saved(7, "100% Orange"), Saved(8, "1000 Orange"), Saved(9, "a_b"), Saved(10, "axb"), Saved(11, @"Back\slash"),
            Saved(12, "Ticket to Ride"), Saved(13, "Ticket Stop to Joyride"), Saved(14, "Brain"), Saved(15, "Era in Bloom"));
        await using var db = store.NewContext();

        var repository = new GameRepository(db);
        var games = await repository.SearchByNameAsync(typed, 10, Ct);

        Assert.Equal(found.Split('|').Order(StringComparer.Ordinal), games.Select(g => g.Name).Order(StringComparer.Ordinal));
        Assert.Equal(games.Select(g => g.BggId), await repository.GetBggIdsByNameAsync(typed, 10, Ct));
    }

    [Fact]
    public async Task A_game_found_has_all_its_card_shows_and_the_first_come_back_by_name()
    {
        await using var store = await StoreAsync([.. Enumerable.Range(1, 15).Select(i => Saved(i, $"Élan {16 - i:D2}"))]);
        await using var db = store.NewContext();

        var games = await new GameRepository(db).SearchByNameAsync("élan", 10, Ct);

        Assert.Equal(Enumerable.Range(1, 10).Select(i => $"Élan {i:D2}"), games.Select(g => g.Name));
        Assert.Equal(["Drafting"], games[0].Mechanisms!);
        Assert.Equal([GameTypes.Family], games[0].GameTypes!);
        Assert.Equal((2, 4, 45, 2.1m, 7.5m), (games[0].MinPlayers, games[0].MaxPlayers, games[0].PlayingTimeMinutes, games[0].Weight, games[0].BggRating));
    }

    [Fact]
    public async Task No_search_reads_a_games_expansions_and_one_with_nothing_to_mark_writes_nothing()
    {
        await using var store = await StoreAsync(Saved(1, "Azul"), Saved(2, "Azul: Duel"));
        var sent = new Commands();
        await using var db = store.NewContext(sent);
        var bgg = new FakeGameReference { SearchHits = [new(1, "Azul", 2017), new(2, "Azul: Duel", null), new(77, "Azul: Promo", null, AddOn: true)] };
        var find = new FindAGame(new GameRepository(db), bgg, new MemoryRememberedBggSearches(), TimeProvider.System);

        foreach (var (text, clubOnly) in new[] { ("azul", false), ("azul", true), ("https://boardgamegeek.com/boardgame/1", false) })
        {
            Assert.All((await find.SearchAsync(text, clubOnly, false, Ct)).Value!, h => Assert.Null(h.Game!.Expansions));
        }

        Assert.NotEmpty(sent.All);
        Assert.All(sent.All, sql =>
        {
            Assert.DoesNotContain("Expansions", sql, StringComparison.OrdinalIgnoreCase);
            Assert.StartsWith("SELECT", sql.TrimStart(), StringComparison.Ordinal);
        });

        // Elsewhere a game still has them.
        Assert.Single((await new GameRepository(db).FindByBggIdAsync(1, Ct))!.Expansions);
    }

    [Fact]
    public async Task BGGs_other_games_alone_read_only_the_ids_of_the_clubs()
    {
        await using var store = await StoreAsync(Saved(1, "Azul"), Saved(2, "Azul: Duel"));
        var sent = new Commands();
        await using var db = store.NewContext(sent);
        var bgg = new FakeGameReference { SearchHits = [new(1, "Azul", 2017), new(2, "Azul: Duel", null)] };

        Assert.Empty((await new FindAGame(new GameRepository(db), bgg, new MemoryRememberedBggSearches(), TimeProvider.System).SearchAsync("azul", false, true, Ct)).Value!);

        Assert.DoesNotContain("Description", Assert.Single(sent.All), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task A_link_to_a_saved_game_without_BGGs_others_and_an_expansion_to_add_read_only_what_they_answer()
    {
        await using var store = await StoreAsync(Saved(1, "Azul"), Saved(2, "Azul: Tiles", addOn: true));
        var sent = new Commands();
        await using var db = store.NewContext(sent);
        var find = new FindAGame(new GameRepository(db), new FakeGameReference(), new MemoryRememberedBggSearches(), TimeProvider.System);

        Assert.Empty((await find.SearchAsync("https://boardgamegeek.com/boardgame/1", false, true, Ct)).Value!);
        Assert.Equal("game-not-found", (await find.SearchAsync("https://boardgamegeek.com/boardgame/2", false, true, Ct)).Refusal!.Code);
        Assert.Equal(new ExpansionInfoDto(2, "Azul: Tiles", 4), (await find.GetExpansionAsync(2, Ct)).Value);

        Assert.Equal(3, sent.All.Count);
        Assert.All(sent.All, sql => Assert.DoesNotContain("Description", sql, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Marking_takes_thousands_of_ids_and_changes_only_the_mark_of_saved_games()
    {
        await using var store = await StoreAsync(Saved(1, "Azul"), Saved(4000, "Azul: Tiles"));
        await using (var db = store.NewContext())
        {
            await new GameRepository(db).MarkAddOnsAsync([.. Enumerable.Range(2, 40_000)], Ct);
        }

        await using var after = store.NewContext();
        var games = await after.Games.AsNoTracking().OrderBy(g => g.BggId).ToListAsync(Ct);
        Assert.Equal([false, true], games.Select(g => g.AddOn));
        Assert.All(games, g => Assert.Null(g.BggAnsweredAt));
        Assert.All(games, g => Assert.Single(g.Expansions));
    }

    [Fact]
    public async Task The_games_BGG_has_not_answered_for_come_a_few_at_a_time_after_the_id_given()
    {
        var answered = Saved(3, "Answered");
        answered.MarkBggAnswered(DateTimeOffset.UnixEpoch);
        await using var store = await StoreAsync(Saved(5, "Five"), Saved(1, "One"), answered, Saved(4, "Four"),
            Game.NotOnBgg(new OwnGameInput("Homebrew", 2, 4, 30), PersonId.New(), DateTimeOffset.UnixEpoch));
        await using var db = store.NewContext();
        var games = new GameRepository(db);

        Assert.Equal([1, 4], await games.GetNotLoadedAsync(0, 2, Ct));
        Assert.Equal([5], await games.GetNotLoadedAsync(4, 2, Ct));
    }

    [Fact]
    public async Task A_search_that_marks_a_saved_expansion_and_saves_new_games_answers()
    {
        await using var store = await StoreAsync(Saved(1, "Azul"), Saved(2, "Azul: Tiles"));
        await using var db = store.NewContext();
        var bgg = new FakeGameReference { SearchHits = [new(1, "Azul", 2017), new(2, "Azul: Tiles", null, AddOn: true), new(3, "Azul: Duel", 2023)] };
        bgg.Games[3] = Data(3, "Azul: Duel");

        var hits = (await new FindAGame(new GameRepository(db), bgg, new MemoryRememberedBggSearches(), TimeProvider.System).SearchAsync("azul", false, false, Ct)).Value!;

        Assert.Equal(["Azul", "Azul: Duel"], hits.Select(h => h.Name));
        Assert.True((await db.Games.AsNoTracking().SingleAsync(g => g.BggId == 2, Ct)).AddOn);
    }

    private sealed class AlwaysLease : ILease
    {
        public Task<bool> TryAcquireAsync(string name, TimeSpan duration, CancellationToken ct) => Task.FromResult(true);
    }

    private sealed class NoAccounts : IMyAccount
    {
        public Task<MyAccountDto?> GetAsync(PersonId person, CancellationToken ct) => Task.FromResult<MyAccountDto?>(null);
        public Task<Result<MyAccountDto>> SaveAsync(PersonId person, string name, string? bggUsername, CancellationToken ct, string? bgaUsername = null) => throw new NotSupportedException();
        public Task<Result<MyAccountDto>> SetNotificationsEmailAsync(PersonId person, string? email, CancellationToken ct) => throw new NotSupportedException();
    }

    [Fact]
    public async Task A_search_a_collection_and_a_club_file_saving_the_same_games_at_once_each_finish_and_save_them_once()
    {
        await using var store = await StoreAsync();
        var bgg = new FakeGameReference { SearchHits = [.. Enumerable.Range(1, 8).Select(i => new ReferenceSearchHit(i, $"Azul {i}", null))] };
        for (var i = 1; i <= 8; i++)
        {
            bgg.Games[i] = Data(i, $"Azul {i}");
        }

        await using (var db = store.NewContext())
        {
            var collection = MemberCollection.Start(PersonId.New(), "daisy", DateTimeOffset.UtcNow);
            collection.Merge([.. Enumerable.Range(1, 8).Select(i => new CollectionItem(i, $"Azul {i}", true, false))], DateTimeOffset.UtcNow);
            db.MemberCollections.Add(collection);
            await db.SaveChangesAsync(Ct);
        }

        // Each has read that the club has none of them before any saves.
        var gate = bgg.Hold();
        var search = Task.Run(async () =>
        {
            await using var db = store.NewContext();
            return await new FindAGame(new GameRepository(db), bgg, new MemoryRememberedBggSearches(), TimeProvider.System).SearchAsync("azul", false, false, Ct);
        }, Ct);
        var sync = Task.Run(async () =>
        {
            await using var db = store.NewContext();
            return await new SyncMemberCollections(new MemberCollectionRepository(db), new GameRepository(db), new FakeBggCollections(), bgg, new AlwaysLease(),
                new MemoryGameLoadingProgress(), new NoAccounts(), TimeProvider.System, NullLogger<SyncMemberCollections>.Instance).RunDueAsync(5, Ct);
        }, Ct);
        var import = Task.Run(async () =>
        {
            await using var db = store.NewContext();
            var record = new RecordGames(new GameRepository(db), TimeProvider.System);
            for (var i = 1; i <= 8; i++)
            {
                await record.AddAsync(Data(i, $"Azul {i}"), PersonId.New(), Ct);
            }
        }, Ct);
        await Task.Delay(100, Ct);
        gate.SetResult();

        await Task.WhenAll(search, sync, import);

        Assert.Equal(8, (await search).Value!.Count);
        await using var after = store.NewContext();
        Assert.Equal(Enumerable.Range(1, 8), await after.Games.OrderBy(g => g.BggId).Select(g => g.BggId!.Value).ToListAsync(Ct));
    }

    [Fact]
    public async Task A_game_from_a_club_file_is_not_yet_answered_for_by_BGG()
    {
        await using var store = await StoreAsync();
        await using (var db = store.NewContext())
        {
            var record = new RecordGames(new GameRepository(db), TimeProvider.System);
            Assert.True((await record.AddAsync(Data(1, "Azul"), PersonId.New(), Ct)).Added);
            Assert.False((await record.AddAsync(Data(1, "Azul again"), PersonId.New(), Ct)).Added);
        }

        await using var after = store.NewContext();
        var game = await after.Games.AsNoTracking().SingleAsync(Ct);
        Assert.Equal(("Azul", null), (game.Name, game.BggAnsweredAt));
    }
}
