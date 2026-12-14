using GameKnights.Seating.Data;
using GameKnights.SharedKernel;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace GameKnights.Tests.Integration;

/// <summary>
/// Opening Build tables on a night with no plan yet starts its plan. Several requests that do it at once (a page's
/// own load and its enhanced navigation, two organisers) all get the one plan, and none fails on the night's
/// unique plan.
/// </summary>
public sealed class SeatingPlanStartTests : IDisposable
{
    private readonly string _file = Path.Combine(Path.GetTempPath(), $"seating-start-{Guid.NewGuid():N}.db");

    [Fact]
    public async Task Requests_that_start_a_nights_plan_at_once_all_get_the_one_plan()
    {
        var ct = TestContext.Current.CancellationToken;
        await using (var db = Seating())
        {
            await db.Database.EnsureCreatedAsync(ct);
        }

        var night = GameNightId.New();
        using var go = new ManualResetEventSlim();
        var starts = Enumerable.Range(0, 8).Select(_ => Task.Run(async () =>
        {
            await using var db = Seating();
            go.Wait(ct);
            return (await new SeatingRepository(db).GetOrStartAsync(night, ct)).Id;
        }, ct)).ToList();
        go.Set();
        var ids = await Task.WhenAll(starts);

        await using var check = Seating();
        var saved = await check.Plans.Where(p => p.GameNightId == night).ToListAsync(ct);
        Assert.Single(saved);
        Assert.All(ids, id => Assert.Equal(saved[0].Id, id));
    }

    private SeatingDbContext Seating() =>
        new(new DbContextOptionsBuilder<SeatingDbContext>().UseSqlite($"Data Source={_file};Pooling=False").Options);

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        File.Delete(_file);
    }
}
