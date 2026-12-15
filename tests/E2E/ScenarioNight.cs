using GameKnights.GameNights.Contracts;
using GameKnights.Selection.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.Tests.E2E;

/// <summary>
/// The scenario seed's own night: the soonest upcoming night with games offered. The club's current night can be
/// another (the scenario's one-off on 19 December comes before the weekly night that week), so a test that builds
/// the seeded night's tables asks for this one, not the current night.
/// </summary>
internal static class ScenarioNight
{
    public static async Task<GameNightDto> GetAsync(IServiceProvider sp, CancellationToken ct)
    {
        var selection = sp.GetRequiredService<ISelectionQueries>();
        foreach (var night in await sp.GetRequiredService<IGameNightQueries>().GetUpcomingAsync(ct))
        {
            if ((await selection.GetOfferedGamesAsync(night.Id, ct)).Count > 0)
            {
                return night;
            }
        }

        throw new InvalidOperationException("The scenario seed made no upcoming night with games offered.");
    }
}
