using GameKnights.Workers.Dispatch;
using GameKnights.Seating.Contracts;
using GameKnights.Seating.Data;
using GameKnights.Selection.Contracts;
using GameKnights.Selection.Data;
using GameKnights.Selection.Domain.Phases;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.Tests.Integration;

/// <summary>
/// FR-010, FR-024: Seating's TablesPublished, delivered through its outbox and Selection's inbox, closes the night's
/// open phases on SQL Server, quietly; delivering it again, or publishing again, changes nothing and does not fail.
/// </summary>
public class TablesPublishedClosesPhasesTests(SqlServerApp app) : IClassFixture<SqlServerApp>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Publishing_closes_open_voting_once_through_the_outbox_and_republishing_changes_nothing()
    {
        var night = GameNightId.New();
        var organiser = PersonId.New();
        var opened = DateTimeOffset.UtcNow.AddHours(-2);
        using (var scope = app.Factory.Services.CreateScope())
        {
            var selection = scope.ServiceProvider.GetRequiredService<SelectionDbContext>();
            var hostCall = Phase.Create(night, PhaseKind.HostCall, opened, opened.AddHours(1));
            var voting = Phase.Create(night, PhaseKind.Voting, opened.AddHours(1), null);
            hostCall.TakeDueAnnouncements(DateTimeOffset.UtcNow);
            voting.TakeDueAnnouncements(DateTimeOffset.UtcNow);
            selection.Phases.AddRange(hostCall, voting);
            await selection.SaveChangesAsync(Ct);
            Assert.True(voting.IsOpen(DateTimeOffset.UtcNow));
        }

        await PublishAsync(night, organiser, first: true);
        var dispatcher = app.Factory.Services.GetRequiredService<OutboxDispatcher>();
        await dispatcher.DispatchPendingAsync(Ct);

        var closedAt = await AssertClosedAsync(night);
        Assert.Equal(1, await PhaseChangesAsync(night));

        // The same event delivered again (a crash before it was marked sent) is skipped by the inbox.
        using (var scope = app.Factory.Services.CreateScope())
        {
            var seating = scope.ServiceProvider.GetRequiredService<SeatingDbContext>();
            await seating.Outbox.Where(m => m.Payload.Contains(night.Value.ToString())).ExecuteUpdateAsync(s => s.SetProperty(m => m.DispatchedAt, (DateTimeOffset?)null), Ct);
        }

        await dispatcher.DispatchPendingAsync(Ct);
        // Publishing again is a new event: it finds nothing open and changes nothing.
        await PublishAsync(night, organiser, first: false);
        await dispatcher.DispatchPendingAsync(Ct);

        Assert.Equal(closedAt, await AssertClosedAsync(night));
        Assert.Equal(1, await PhaseChangesAsync(night));
        using var check = app.Factory.Services.CreateScope();
        Assert.False(await check.ServiceProvider.GetRequiredService<SeatingDbContext>().Outbox
            .AnyAsync(m => m.DispatchedAt == null && m.Payload.Contains(night.Value.ToString()), Ct));
        // Quiet: nothing announces the close; the tables published message is the one people get.
        Assert.False(await check.ServiceProvider.GetRequiredService<SelectionDbContext>().Outbox
            .AnyAsync(m => (m.Type.Contains(nameof(PhaseClosed)) || m.Type.Contains(nameof(PhaseOpened))) && m.Payload.Contains(night.Value.ToString()), Ct));
    }

    private async Task PublishAsync(GameNightId night, PersonId organiser, bool first)
    {
        using var scope = app.Factory.Services.CreateScope();
        var seating = scope.ServiceProvider.GetRequiredService<SeatingDbContext>();
        ((IOutbox)seating).Add(new TablesPublished(night, first, [], organiser) { OccurredAt = DateTimeOffset.UtcNow });
        await seating.SaveChangesAsync(Ct);
    }

    private async Task<DateTimeOffset?> AssertClosedAsync(GameNightId night)
    {
        using var scope = app.Factory.Services.CreateScope();
        var phases = await scope.ServiceProvider.GetRequiredService<ISelectionQueries>().GetPhasesAsync(night, Ct);
        Assert.Equal(2, phases.Count);
        Assert.All(phases, p => Assert.Equal(PhaseStateDto.Closed, p.State));
        Assert.All(phases, p => Assert.True(p.Locked));
        return phases.Single(p => p.Kind == PhaseKindDto.Voting).ClosesAt;
    }

    private async Task<int> PhaseChangesAsync(GameNightId night)
    {
        using var scope = app.Factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<SelectionDbContext>().Outbox
            .CountAsync(m => m.Type.Contains(nameof(PhaseChanged)) && m.Payload.Contains(night.Value.ToString()), Ct);
    }
}
