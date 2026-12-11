using GameKnights.GameNights.Contracts;
using GameKnights.Membership.Contracts;

namespace GameKnights.Api.Screens;

/// <summary>
/// The welcome's "Next night" (T246, FR-001c): the date of the soonest upcoming night that isn't cancelled,
/// from GameNights, for Membership's public welcome read. Only the date leaves here; visitors see no nights.
/// </summary>
public sealed class ClubNextNight(IGameNightQueries nights) : IClubNextNight
{
    public async Task<DateOnly?> GetNextNightDateAsync(CancellationToken ct) =>
        (await nights.GetUpcomingAsync(ct)).FirstOrDefault(n => n.Status != GameNightStatusDto.Cancelled)?.Date;
}
