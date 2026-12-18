using System.Text.Json;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel.Application;
using GameKnights.SharedKernel.Data;
using GameKnights.SharedKernel.Events;
using Microsoft.EntityFrameworkCore;

namespace GameKnights.Selection.Data;

/// <summary>
/// The upgrade for nominations saved by the code before #120 (FR-006): their <see cref="GamesOffered"/> is still in
/// Selection's outbox with no <see cref="HostNominated"/>, and the old sign-up handler is gone. For each undispatched
/// GamesOffered whose night and host have no undispatched HostNominated, it adds one to Selection's own outbox, so
/// GameNights still signs that host up, with today's checks. Runs at start-up and on restore, before the workers;
/// reads and writes Selection's data only, and a second run adds nothing.
/// </summary>
internal sealed class RaisePendingHostNominated(SelectionDbContext db) : IUpgradeStep
{
    private static readonly string Offered = typeof(GamesOffered).AssemblyQualifiedName!;
    private static readonly string Nominated = typeof(HostNominated).AssemblyQualifiedName!;

    public async Task RunAsync(CancellationToken ct)
    {
        var pending = await db.Outbox.Where(m => m.DispatchedAt == null && (m.Type == Offered || m.Type == Nominated)).ToListAsync(ct);
        var raised = pending.Where(m => m.Type == Nominated)
            .Select(m => JsonSerializer.Deserialize<HostNominated>(m.Payload, OutboxDbContextBase.JsonOptions)!)
            .Select(e => (e.GameNightId, e.Host))
            .ToHashSet();
        foreach (var offered in pending.Where(m => m.Type == Offered)
            .Select(m => JsonSerializer.Deserialize<GamesOffered>(m.Payload, OutboxDbContextBase.JsonOptions)!))
        {
            if (raised.Add((offered.GameNightId, offered.Host)))
            {
                ((IOutbox)db).Add(new HostNominated(offered.GameNightId, offered.Host) { OccurredAt = offered.OccurredAt });
            }
        }

        await db.SaveChangesAsync(ct);
    }
}
