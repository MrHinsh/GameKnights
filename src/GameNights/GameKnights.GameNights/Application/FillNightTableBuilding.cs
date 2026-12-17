using GameKnights.Membership.Contracts;
using GameKnights.SharedKernel.Application;

namespace GameKnights.GameNights.Application;

/// <summary>
/// The upgrade for nights opened before a night kept its own table building strategy (#55, FR-004a): every open
/// night with none takes the club's default as it is now, read once. A stored strategy is never changed, closed
/// and cancelled nights are left alone, and a second run changes nothing. The club's value is written as it is;
/// Seating builds a night whose strategy it does not offer By hand.
/// </summary>
public sealed class FillNightTableBuilding(IGameNightRepository nights, IMembershipQueries membership) : IUpgradeStep
{
    public async Task RunAsync(CancellationToken ct)
    {
        var empty = (await nights.GetOpenAsync(ct)).Where(n => n.TableBuilding is null).ToList();
        if (empty.Count == 0)
        {
            return;
        }

        var club = (await membership.GetClubSettingsAsync(ct)).TableBuilding;
        foreach (var night in empty)
        {
            night.FillTableBuilding(club);
        }

        await nights.SaveAsync(ct);
    }
}
