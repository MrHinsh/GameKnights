using GameKnights.SharedKernel;

namespace GameKnights.Stats.Contracts;

/// <summary>A name and how many: a game's tables, a host's tables, a person's shared tables.</summary>
public sealed record NamedCount(string Name, int Value);

/// <summary>A game offered often for the points it drew, and how many nights it ran.</summary>
public sealed record HiddenGem(string Name, decimal PointsPerOffer, int Run);

/// <summary>
/// Of the people seated who had voted, which of their choices they sat at: counts, and each as a whole
/// percentage of <see cref="Seated"/> (0 when nobody).
/// </summary>
public sealed record PickShares(int Seated, int First, int Second, int Third, int None)
{
    public static readonly PickShares Empty = new(0, 0, 0, 0, 0);

    public int FirstPct => Pct(First);
    public int SecondPct => Pct(Second);
    public int ThirdPct => Pct(Third);
    public int NonePct => Pct(None);

    private int Pct(int n) => Seated == 0 ? 0 : (int)Math.Round(100m * n / Seated, MidpointRounding.AwayFromZero);
}

/// <summary>People signed up for one night.</summary>
public sealed record NightAttendance(DateOnly Date, int People);

/// <summary>The average BGG weight of the games run in a calendar month (1 to 12); null with none.</summary>
public sealed record MonthWeight(int Month, decimal? Weight);

/// <summary>A game run on club nights in a row: how many, from and to.</summary>
public sealed record PlayStreak(string Name, int Nights, DateOnly From, DateOnly To);

/// <summary>
/// The club's stats for a year or all time (board 34, Club tab), as stored when last computed. Period is a year
/// ("2026") or "all"; Years are the years with stats, newest first; Ready is false until the first computation.
/// </summary>
public sealed record ClubStatsView(
    string Period,
    IReadOnlyList<int> Years,
    DateTimeOffset? UpdatedAt,
    bool Ready,
    int Nights,
    int Plays,
    int UniqueGames,
    decimal TablesPerNight,
    IReadOnlyList<NamedCount> MostPlayed,
    IReadOnlyList<NamedCount> MostWanted,
    IReadOnlyList<NamedCount> MostNominated,
    IReadOnlyList<NamedCount> NeverRun,
    IReadOnlyList<HiddenGem> HiddenGems,
    int NewGamesCount,
    IReadOnlyList<string> NewGames,
    PickShares Picks,
    IReadOnlyList<NightAttendance> Attendance,
    IReadOnlyList<MonthWeight> WeightByMonth,
    IReadOnlyList<NamedCount> TopHosts,
    IReadOnlyList<PlayStreak> Streaks)
{
    public static ClubStatsView Empty(string period) => new(
        period, [], null, false, 0, 0, 0, 0, [], [], [], [], [], 0, [], PickShares.Empty, [], [], [], []);
}

/// <summary>
/// The signed-in member's own stats for a year or all time (board 34, Me tab). Only that member is ever given
/// these: <see cref="PlayedWith"/> in particular is never shown to anyone else.
/// </summary>
public sealed record MyStatsView(
    string Period,
    IReadOnlyList<int> Years,
    DateTimeOffset? UpdatedAt,
    bool Ready,
    int NightsAttended,
    int LongestStreak,
    int CurrentStreak,
    int GamesPlayed,
    int UniqueGames,
    int HIndex,
    int PlayedFivePlus,
    int PlayedTenPlus,
    IReadOnlyList<NamedCount> MostPlayed,
    PickShares Picks,
    int ClubFirstChoicePct,
    int Offered,
    int OfferedRun,
    int HitRatePct,
    int Hosted,
    int Taught,
    IReadOnlyList<NamedCount> PlayedWith,
    int NewGamesCount,
    IReadOnlyList<string> NewGames,
    IReadOnlyList<NamedCount> WishList)
{
    public static MyStatsView Empty(string period) => new(
        period, [], null, false, 0, 0, 0, 0, 0, 0, 0, 0, [], PickShares.Empty, 0, 0, 0, 0, 0, 0, [], 0, [], []);
}

/// <summary>A stats period: one year, or all time.</summary>
public static class StatsPeriod
{
    public const string AllTime = "all";

    public static string Of(int? year) => year is { } y ? y.ToString(System.Globalization.CultureInfo.InvariantCulture) : AllTime;

    /// <summary>"2026" is that year, "all" (or "All time") is all time, empty is none given; anything else is not a period.</summary>
    public static bool TryParse(string? text, out string? period)
    {
        period = null;
        if (string.IsNullOrWhiteSpace(text))
        {
            return true;
        }

        text = text.Trim();
        if (text.Equals(AllTime, StringComparison.OrdinalIgnoreCase) || text.Equals("all time", StringComparison.OrdinalIgnoreCase))
        {
            period = AllTime;
            return true;
        }

        if (int.TryParse(text, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var y) && y is > 1900 and < 3000)
        {
            period = Of(y);
            return true;
        }

        return false;
    }
}

/// <summary>Driving port: the stored stats. Reads never compute; with nothing stored yet the view says not Ready.</summary>
public interface IStatsQueries
{
    /// <summary>The club's stats for a period; null period is the newest year with stats, or all time when none.</summary>
    Task<ClubStatsView> GetClubAsync(string? period, CancellationToken ct);

    /// <summary>One member's own stats for a period, for that member only.</summary>
    Task<MyStatsView> GetMineAsync(PersonId person, string? period, CancellationToken ct);
}

/// <summary>
/// Driving port: recompute the stats that changes have marked out of date (in the background, by the workers), or
/// every period at once. Safe to run twice.
/// </summary>
public interface IRecomputeStats
{
    /// <summary>Recompute each period marked out of date, or every period when nothing was ever computed; returns how many periods.</summary>
    Task<int> RecomputeStaleAsync(CancellationToken ct);

    /// <summary>Recompute every year and all time.</summary>
    Task<int> RecomputeAllAsync(CancellationToken ct);
}
