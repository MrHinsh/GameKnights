using System.Text.Json;
using GameKnights.Membership.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;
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
/// writes Selection's data only, and a second run adds nothing. An organiser's offer stays an organiser's (#113).
/// </summary>
internal sealed class RaisePendingHostNominated(SelectionDbContext db, IMembershipQueries membership) : IUpgradeStep
{
    // The event's name without its assembly's version: the rows are an earlier release's, and each release has its own version.
    private static readonly string Offered = Name<GamesOffered>();
    private static readonly string Raised = Name<HostNominated>();
    private static readonly string ForMember = Name<NominatedForMember>();
    private static readonly string Own = Name<Nominated>();

    private static string Name<T>() => typeof(T).FullName + ",";

    public async Task RunAsync(CancellationToken ct)
    {
        var pending = await db.Outbox.Where(m => m.DispatchedAt == null && (m.Type.StartsWith(Offered) || m.Type.StartsWith(Raised))).ToListAsync(ct);
        var raised = pending.Where(m => m.Type.StartsWith(Raised))
            .Select(m => JsonSerializer.Deserialize<HostNominated>(m.Payload, OutboxDbContextBase.JsonOptions)!)
            .Select(e => (e.GameNightId, e.Host))
            .ToHashSet();
        var waiting = pending.Where(m => m.Type.StartsWith(Offered))
            .Select(m => JsonSerializer.Deserialize<GamesOffered>(m.Payload, OutboxDbContextBase.JsonOptions)!)
            .Where(o => !raised.Contains((o.GameNightId, o.Host)))
            .ToList();
        var byOrganiser = waiting.Count == 0 ? [] : await OfferedByOrganisersAsync(ct);
        foreach (var offered in waiting)
        {
            if (raised.Add((offered.GameNightId, offered.Host)))
            {
                ((IOutbox)db).Add(new HostNominated(offered.GameNightId, offered.Host, byOrganiser.Contains((offered.GameNightId, offered.Host))) { OccurredAt = offered.OccurredAt });
            }
        }

        await db.SaveChangesAsync(ct);
    }

    /// <summary>
    /// The nights and hosts an organiser offered a game for (#113, FR-008: their sign-up is not held to the limit), from the
    /// audit events saved beside each offer, already delivered or not. As <c>Nominate</c> decides it: made for a member,
    /// by an organiser for themself, or by the app or the import.
    /// </summary>
    private async Task<HashSet<(GameNightId Night, PersonId Host)>> OfferedByOrganisersAsync(CancellationToken ct)
    {
        var organisers = (await membership.GetOrganisersAsync(ct)).ToHashSet();
        var audited = await db.Outbox.Where(m => m.Type.StartsWith(ForMember) || m.Type.StartsWith(Own)).ToListAsync(ct);
        return audited.Where(m => m.Type.StartsWith(ForMember))
            .Select(m => JsonSerializer.Deserialize<NominatedForMember>(m.Payload, OutboxDbContextBase.JsonOptions)!)
            .Select(e => (e.GameNightId, e.Host))
            .Concat(audited.Where(m => m.Type.StartsWith(Own))
                .Select(m => JsonSerializer.Deserialize<Nominated>(m.Payload, OutboxDbContextBase.JsonOptions)!)
                .Where(e => e.Channel is Channel.System or Channel.Import || (e.Actor is { } actor && organisers.Contains(actor)))
                .Select(e => (e.GameNightId, e.Host)))
            .ToHashSet();
    }
}
