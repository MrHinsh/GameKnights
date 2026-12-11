using GameKnights.Membership.Contracts;
using GameKnights.Seating.Contracts;
using GameKnights.Selection.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.Tests.E2E;

/// <summary>
/// FR-010: an organiser closes, extends or reopens a phase only before tables are published. Runs on its
/// own sample club, as it publishes the night's tables.
/// </summary>
public class PublishLocksPhasesTests(RunningApp app) : IClassFixture<RunningApp>
{
    [Fact]
    public async Task Once_tables_are_published_a_closed_phase_cannot_be_reopened()
    {
        var ct = TestContext.Current.CancellationToken;
        using var scope = app.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var organiser = (await sp.GetRequiredService<IMembershipQueries>().GetOrganisersAsync(ct))[0];
        var phases = sp.GetRequiredService<IControlPhases>();
        await phases.CloseAsync(app.CurrentNight, PhaseKindDto.HostCall, organiser, ct);

        var arrange = sp.GetRequiredService<IArrangeSeating>();
        Assert.True((await arrange.BuildAsync(app.CurrentNight, "Borda", null, organiser, ct)).IsSuccess);
        var published = await arrange.PublishAsync(app.CurrentNight, organiser, ct);
        Assert.True(published.IsSuccess, published.Refusal?.Message);

        var reopened = await phases.ReopenAsync(app.CurrentNight, PhaseKindDto.HostCall, null, organiser, ct);

        Assert.False(reopened.IsSuccess);
        Assert.Equal("tables-published", reopened.Refusal!.Code);
        Assert.All(await sp.GetRequiredService<ISelectionQueries>().GetPhasesAsync(app.CurrentNight, ct), p => Assert.True(p.Locked));
    }
}
