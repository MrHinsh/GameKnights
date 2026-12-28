using GameKnights.Seating.Contracts;
using GameKnights.Seating.Data;
using GameKnights.Selection.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.Tests.Integration;

/// <summary>#45: History counts each build's tables in the database and reads no build's draft; restoring one reads that one's.</summary>
public sealed class TablesBuildHistoryReadTests(ClubApp app) : IClassFixture<ClubApp>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Each_build_has_its_number_of_tables_and_no_draft_is_read()
    {
        using var scope = app.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var alex = app.Accounts["Alex Organiser"];
        var arrange = sp.GetRequiredService<IArrangeSeating>();
        Assert.True((await sp.GetRequiredService<IControlPhases>().CloseAsync(app.Night, "Voting", alex, Ct)).IsSuccess);
        await app.DeliverAsync();
        Assert.True((await arrange.BuildAsync(app.Night, "Borda", null, alex, Ct)).IsSuccess);
        Assert.True((await arrange.SetGamesThatRunAsync(app.Night, [], alex, Ct)).IsSuccess);

        using var fresh = app.Services.CreateScope();
        var history = (await fresh.ServiceProvider.GetRequiredService<IArrangeSeating>().GetBuildsAsync(app.Night, alex, Ct)).Value!;
        var db = fresh.ServiceProvider.GetRequiredService<SeatingDbContext>();
        Assert.Empty(db.Builds.Local);

        var stored = (await db.Builds.AsNoTracking().Where(b => b.NightId == app.Night).ToListAsync(Ct)).OrderByDescending(b => b.At)
            .Select(b => new TablesBuildDto(b.Id, b.At, b.By, b.Method, b.SeatedCount, b.ProblemCount, b.Draft.Count, b.RestoredFrom));
        Assert.Equal(stored, history);
        Assert.Equal(0, history[0].Tables);
        Assert.True(history[^1].Tables > 0);

        var restored = (await fresh.ServiceProvider.GetRequiredService<IArrangeSeating>().RestoreBuildAsync(app.Night, history[^1].Id, alex, Ct)).Value!;
        Assert.Equal(history[^1].Tables, restored.Draft.Count);
    }
}
