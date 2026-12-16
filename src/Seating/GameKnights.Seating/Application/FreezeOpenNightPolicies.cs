using GameKnights.GameNights.Contracts;
using GameKnights.Seating.Domain;
using GameKnights.SharedKernel.Application;

namespace GameKnights.Seating.Application;

/// <summary>
/// The upgrade for nights opened before a night froze its policies (#55, FR-004b): every open night, whatever its
/// date, with no list of its own gets its series' (else the club's) list as it is now, with each policy's settings,
/// exactly as <see cref="RecordNightSeries"/> does when a night opens, and the series it belongs to is recorded if it
/// is not yet. A night with its own list is left alone, and a second run changes nothing. Writes Seating's data only.
/// </summary>
public sealed class FreezeOpenNightPolicies(IGameNightQueries nights, IPlacementSettingsRepository repo) : IUpgradeStep
{
    public async Task RunAsync(CancellationToken ct)
    {
        var all = await repo.GetAllAsync(ct);
        var writes = (await nights.GetOpenAsync(ct))
            .SelectMany(n => PolicyLevels.OnOpening(all, n.Id, n.SeriesId).Concat(NightPolicyFreezing.Writes(all, n.Id, n.SeriesId)))
            .ToList();
        foreach (var (key, value) in writes)
        {
            await repo.SetAsync(key, value, ct);
        }

        if (writes.Count > 0)
        {
            await repo.SaveAsync(ct);
        }
    }
}
