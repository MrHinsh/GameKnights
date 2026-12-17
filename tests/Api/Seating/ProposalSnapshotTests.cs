using System.Text.Json;
using System.Text.Json.Nodes;
using GameKnights.Membership.Contracts;
using GameKnights.Seating.Application;
using GameKnights.Seating.Contracts;
using GameKnights.Seating.Data;
using GameKnights.Seating.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.Tests.Api.Seating;

/// <summary>
/// #55 WP1, Story 3 (SC-003; FR-005): a proposal keeps the Keep-apart pairs and newcomers it was built with, so
/// later edits to the pairs, the newcomer marks or the newcomer-nights limit never change its tables or analyses;
/// the next proposal is built with them. A proposal stored before reads them as they are now.
/// </summary>
public sealed class ProposalSnapshotTests(ApiApp app) : IClassFixture<ApiApp>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<T> UseAsync<T>(Func<IServiceProvider, Task<T>> use)
    {
        using var scope = app.Services.CreateScope();
        return await use(scope.ServiceProvider);
    }

    private Task<Proposal> ProposeAsync() => UseAsync(async sp =>
    {
        Assert.True((await sp.GetRequiredService<IArrangeSeating>().ProposeAsync(app.Night, "Borda", null, app.Alex, Ct)).IsSuccess);
        return (await sp.GetRequiredService<ISeatingRepository>().GetAsync(app.Night, Ct))!.Proposals[^1];
    });

    private Task<Proposal> ProposalAsync(Guid id) => UseAsync(async sp =>
        (await sp.GetRequiredService<ISeatingRepository>().GetAsync(app.Night, Ct))!.Proposals.Single(p => p.Id == id));

    private Task<string> AnalysesOfAsync(Guid? proposal) => UseAsync(async sp =>
        JsonSerializer.Serialize((await sp.GetRequiredService<IArrangeSeating>().GetAnalysesAsync(app.Night, app.Alex, Ct)).Value!.Drafts.Single(d => d.ProposalId == proposal)));

    [Fact]
    public async Task The_composed_app_gives_seating_the_rule_data_so_a_built_proposal_stores_it()
    {
        await UseAsync(sp => Task.FromResult(Assert.IsAssignableFrom<IProposalRuleData>(sp.GetService<IProposalRuleData>())));
        Assert.NotNull((await ProposeAsync()).Snapshot);
    }
    [Fact]
    public async Task A_proposal_never_changes_after_it_is_built_and_the_next_one_takes_the_edits()
    {
        var gus = app.NameOnly["Gus"];
        await UseAsync(async sp => (await sp.GetRequiredService<IManagePlacementRules>().SetNightAsync(app.Night,
            [new("KeepApart", true), new("NewcomersOffHeavyGames", true)], app.Alex, Ct)).Value);

        var built = await ProposeAsync();
        Assert.NotNull(built.Snapshot);
        Assert.DoesNotContain(built.Snapshot!.RuleData.KeepApart, p => p.PersonA == app.Ellis && p.PersonB == gus);
        Assert.DoesNotContain(app.Blair, built.Snapshot.RuleData.Newcomers);
        var analyses = await AnalysesOfAsync(built.Id);
        var tables = JsonSerializer.Serialize(built.Tables);

        // Three edits after building: a Keep-apart pair, a newcomer mark and the newcomer-nights limit.
        await UseAsync(async sp =>
        {
            Assert.True((await sp.GetRequiredService<IManagePlacementRules>().AddPairAsync(app.Ellis, gus, app.Alex, Ct)).IsSuccess);
            Assert.True((await sp.GetRequiredService<IMarkNewcomers>().SetAsync(app.Blair, true, app.Alex, Ct)).IsSuccess);
            // The newcomer-nights limit is Seating's own (#117).
            var defaults = await sp.GetRequiredService<ISeatingQueries>().GetClubTableBuildingDefaultsAsync(Ct);
            Assert.True((await sp.GetRequiredService<ISetClubTableBuildingDefaults>().SetAsync(defaults with { NewcomerNights = defaults.NewcomerNights + 5 }, app.Alex, Ct)).IsSuccess);
            return 0;
        });

        var after = await ProposalAsync(built.Id);
        Assert.Equal(tables, JsonSerializer.Serialize(after.Tables));
        Assert.Equal(built.Snapshot.RuleData.KeepApart, after.Snapshot!.RuleData.KeepApart);
        Assert.Equal(built.Snapshot.RuleData.Newcomers, after.Snapshot.RuleData.Newcomers);
        Assert.Equal(analyses, await AnalysesOfAsync(built.Id));

        var next = await ProposeAsync();
        Assert.Contains(next.Snapshot!.RuleData.KeepApart, p => p.PersonA == app.Ellis && p.PersonB == gus);
        Assert.Contains(app.Blair, next.Snapshot.RuleData.Newcomers);
        var now = await UseAsync(async sp => await sp.GetRequiredService<IManagePlacementRules>().GetNewcomersAsync(app.Night, Ct));
        Assert.Equal(now.ToHashSet(), next.Snapshot.RuleData.Newcomers.ToHashSet());
    }

    [Fact]
    public async Task A_proposal_stored_before_rule_data_was_kept_is_analysed_as_it_is_now()
    {
        var built = await ProposeAsync();
        var analyses = await AnalysesOfAsync(built.Id);

        // As stored before #55: the proposals JSON without Snapshot.
        await UseAsync(async sp =>
        {
            var db = sp.GetRequiredService<SeatingDbContext>();
            var table = db.Model.FindEntityType(typeof(SeatingPlan))!.GetTableName();
            var plan = await db.Plans.SingleAsync(p => p.GameNightId == app.Night, Ct);
            var select = $"SELECT Proposals AS Value FROM \"{table}\" WHERE Id = {{0}}";
            var json = JsonNode.Parse(await db.Database.SqlQueryRaw<string>(select, plan.Id).SingleAsync(Ct))!.AsArray();
            foreach (var p in json)
            {
                p!.AsObject().Remove("Snapshot");
            }

            var update = $"UPDATE \"{table}\" SET Proposals = {{0}} WHERE Id = {{1}}";
            return await db.Database.ExecuteSqlRawAsync(update, [json.ToJsonString(), plan.Id], Ct);
        });

        Assert.Null((await ProposalAsync(built.Id)).Snapshot);
        Assert.Equal(analyses, await AnalysesOfAsync(built.Id));
    }
}
