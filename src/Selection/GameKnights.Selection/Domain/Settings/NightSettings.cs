using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;

namespace GameKnights.Selection.Domain.Settings;

/// <summary>
/// The club's Selection settings as they stood when a game night opened (FR-040, FR-021a; T101): the selection
/// mode, the most games a host may nominate and how many games each person ranks; a night opened before #117 also
/// keeps the points per rank and for OK it opened with (Seating holds them for every later night). The vote screen, the ballot's check and table building read these, never the club's current settings,
/// so changing the club's settings later leaves an open night as it was.
/// </summary>
public sealed class NightSettings
{
    private NightSettings() { }

    public GameNightId GameNightId { get; private set; }
    public string Mode { get; private set; } = "";
    public int MaxNominationsPerHost { get; private set; }
    public int MaxRanks { get; private set; }
    public decimal? PointsFirst { get; private set; }
    public decimal? PointsSecond { get; private set; }
    public decimal? PointsThird { get; private set; }
    public decimal? PointsOk { get; private set; }
    public DateTimeOffset TakenAt { get; private set; }

    /// <summary>Take the snapshot from the club's settings now.</summary>
    public static NightSettings Take(GameNightId night, SelectionClubSettings club, DateTimeOffset now) => new()
    {
        GameNightId = night,
        Mode = club.Mode,
        MaxNominationsPerHost = club.MaxNominationsPerHost,
        MaxRanks = club.MaxRanks,
        PointsFirst = club.BordaFirst,
        PointsSecond = club.BordaSecond,
        PointsThird = club.BordaThird,
        PointsOk = club.BordaOk,
        TakenAt = now,
    };

    /// <summary>The snapshot as Selection's options read settings.</summary>
    public SelectionClubSettings ToSettings() =>
        new(Mode, MaxNominationsPerHost, MaxRanks, PointsFirst, PointsSecond, PointsThird, PointsOk);
}
