using GameKnights.GameNights.Data;
using GameKnights.Host.Persistence;
using GameKnights.Selection.Data;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace GameKnights.Tests.Integration;

/// <summary>
/// #113: a database that requests arriving together left with someone twice on a waiting list, or a host with two games of one
/// number, is upgraded without losing a person or a game: each person keeps their first place, and the extra game takes the
/// lowest number that host has free.
/// </summary>
public sealed class DuplicatesBeforeUniqueIndexesTests : IDisposable
{
    private readonly string _file = Path.Combine(Path.GetTempPath(), $"duplicates-{Guid.NewGuid():N}.db");

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private GameNightsDbContext Nights() => new(new DbContextOptionsBuilder<GameNightsDbContext>()
        .UseSqlite($"Data Source={_file}", s => s.MigrationsHistoryTable("gamenights___Migrations")).Options);

    private SelectionDbContext Selection() => new(new DbContextOptionsBuilder<SelectionDbContext>()
        .UseSqlite($"Data Source={_file}", s => s.MigrationsHistoryTable("selection___Migrations")).Options);

    private static string Text(Guid id) => id.ToString().ToUpperInvariant();

    [Fact]
    public async Task Someone_twice_on_a_waiting_list_keeps_their_first_place_and_nobody_else_moves()
    {
        Guid night = Guid.NewGuid(), other = Guid.NewGuid(), ann = Guid.NewGuid(), ben = Guid.NewGuid(), cat = Guid.NewGuid();
        await using (var old = Nights())
        {
            await old.GetService<IMigrator>().MigrateAsync("AddWaitingList", Ct);
            foreach (var id in new[] { night, other })
            {
                await old.Database.ExecuteSqlRawAsync(
                    "INSERT INTO gamenights_GameNight (Id, Date, StartTime, ClosingTime, Venue, Status, Capacity) VALUES ({0}, '2026-12-31', '19:00:00', '23:00:00', 'Hall', 'Open', 1)", [Text(id)], Ct);
            }

            foreach (var (on, person, sequence) in new[] { (night, ann, 1), (night, ben, 1), (night, ann, 2), (night, cat, 2), (night, ben, 3), (other, ann, 1) })
            {
                await old.Database.ExecuteSqlRawAsync(
                    "INSERT INTO gamenights_WaitingListEntry (PersonId, AskedAt, Channel, Sequence, NightId) VALUES ({0}, '2026-12-20 18:00:00+00:00', 'OpenLink', {1}, {2})",
                    [Text(person), sequence, Text(on)], Ct);
            }
        }

        await using (var db = Nights())
        {
            await Database.PrepareAsync(db, Ct);
        }

        await using var after = Nights();
        var list = (await after.GameNights.AsNoTracking().SingleAsync(n => n.Id == new GameNightId(night), Ct)).WaitingInOrder.Select(w => w.PersonId.Value).ToArray();
        Assert.Equal([ann, ben, cat], list);
        Assert.Single((await after.GameNights.AsNoTracking().SingleAsync(n => n.Id == new GameNightId(other), Ct)).WaitingList);
    }

    [Fact]
    public async Task A_hosts_two_games_of_one_number_are_both_kept_with_a_number_each()
    {
        Guid night = Guid.NewGuid(), ann = Guid.NewGuid(), ben = Guid.NewGuid();
        // In the order they were made: Ann has 1, 1, 3, 3 and a withdrawn 2; Ben 2, 2, 2.
        (Guid Id, Guid Host, int Number, bool Withdrawn)[] made =
        [
            (Guid.NewGuid(), ann, 1, false), (Guid.NewGuid(), ann, 1, false), (Guid.NewGuid(), ann, 2, true),
            (Guid.NewGuid(), ann, 3, false), (Guid.NewGuid(), ann, 3, false),
            (Guid.NewGuid(), ben, 2, false), (Guid.NewGuid(), ben, 2, false), (Guid.NewGuid(), ben, 2, false),
        ];
        await using (var old = Selection())
        {
            await old.GetService<IMigrator>().MigrateAsync("AddAnyGameToBallot", Ct);
            foreach (var n in made)
            {
                await old.Database.ExecuteSqlRawAsync(
                    "INSERT INTO selection_Nomination (Id, GameNightId, HostPersonId, GameId, Number, Preferred, MinPlayers, MaxPlayers, CopyOwnerPersonId, Withdrawn, Expansions, Teaching) VALUES ({0}, {1}, {2}, {3}, {4}, 0, 2, 4, {2}, {5}, '[]', 'WatchVideo')",
                    [Text(n.Id), Text(night), Text(n.Host), Text(Guid.NewGuid()), n.Number, n.Withdrawn], Ct);
            }
        }

        await using (var db = Selection())
        {
            await Database.PrepareAsync(db, Ct);
        }

        await using var after = Selection();
        var numbers = await after.Nominations.AsNoTracking().ToDictionaryAsync(n => n.Id, n => n.Number, Ct);
        Assert.Equal([1, 2, 2, 3, 4, 2, 1, 3], made.Select(n => numbers[n.Id]).ToArray());
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        File.Delete(_file);
    }
}
