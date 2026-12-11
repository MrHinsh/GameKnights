using GameKnights.Selection.Contracts;
using GameKnights.Selection.Data;
using GameKnights.Selection.Domain.Settings;
using GameKnights.SharedKernel;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace GameKnights.Tests.Integration;

/// <summary>
/// A night's Selection settings snapshot is kept once: the night opening and a first read can race, and an import
/// opens a night again, so a second snapshot for the same night keeps the first instead of failing.
/// </summary>
public sealed class NightSettingsOnceTests : IDisposable
{
    private readonly SqliteConnection _db = new("Data Source=:memory:");

    public NightSettingsOnceTests()
    {
        _db.Open();
        using var db = Context();
        db.Database.EnsureCreated();
    }

    private SelectionDbContext Context() => new(new DbContextOptionsBuilder<SelectionDbContext>().UseSqlite(_db).Options);

    [Fact]
    public async Task A_second_snapshot_for_the_same_night_keeps_the_first()
    {
        var ct = TestContext.Current.CancellationToken;
        var night = GameNightId.New();
        await using var first = Context();
        await using var second = Context();
        var now = DateTimeOffset.UtcNow;

        // Both scopes found none; the first saves, the second must not fail.
        var kept = await new SelectionRepository(first).AddNightSettingsOnceAsync(NightSettings.Take(night, new SelectionClubSettings(MaxRanks: 3), now), ct);
        var again = await new SelectionRepository(second).AddNightSettingsOnceAsync(NightSettings.Take(night, new SelectionClubSettings(MaxRanks: 5), now), ct);

        Assert.Equal(3, kept.ToSettings().MaxRanks);
        Assert.Equal(3, again.ToSettings().MaxRanks);
        await using var check = Context();
        Assert.Equal(1, await check.NightSettings.CountAsync(s => s.GameNightId == night, ct));
    }

    public void Dispose() => _db.Dispose();
}
