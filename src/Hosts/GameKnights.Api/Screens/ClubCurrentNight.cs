using GameKnights.GameNights.Contracts;
using GameKnights.Membership.Contracts;

namespace GameKnights.Api.Screens;

/// <summary>
/// The welcome's "Next night" (T246, FR-001c): the current night's date, from GameNights, for Membership's public
/// welcome read. Only the date leaves here; visitors see no nights.
/// </summary>
public sealed class ClubCurrentNight(IGameNightQueries nights) : IClubCurrentNight
{
    public async Task<DateOnly?> GetCurrentNightDateAsync(CancellationToken ct) =>
        (await nights.GetCurrentAsync(ct))?.Date;
}
