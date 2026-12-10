using GameKnights.SharedKernel;

namespace GameKnights.Seating.Domain;

/// <summary>
/// Which list of policies applies where (FR-043, NM-16, T222): the club's standing list; a series' own
/// list, or the club's when it has none; and a night's own list, or else the list it took when it opened
/// (its snapshot), or else its series' (or the club's) as it is now. A night's snapshot is taken when it
/// opens, so a later change to the club or its series does not reach a night already open; a change to
/// the club reaches every series and night still following it. Stored as text under these keys.
/// </summary>
public static class PolicyLevels
{
    public const string ClubKey = "rules";

    public static string SeriesKey(Guid series) => $"series:{series}:rules";

    public static string NightKey(GameNightId night) => $"night:{night.Value}:rules";

    public static string NightSnapshotKey(GameNightId night) => $"night:{night.Value}:snapshot";

    public static string NightSeriesKey(GameNightId night) => $"night:{night.Value}:series";

    /// <summary>The club's list, or null when the organiser has not set one.</summary>
    public static string? Club(IReadOnlyDictionary<string, string> stored) => Get(stored, ClubKey);

    /// <summary>A series' list: its own, else the club's.</summary>
    public static string? Series(IReadOnlyDictionary<string, string> stored, Guid? series) =>
        (series is { } s ? Get(stored, SeriesKey(s)) : null) ?? Club(stored);

    /// <summary>
    /// A night's list: its own, else its snapshot, else its series' (the series given, or the one it opened in).
    /// </summary>
    public static string? Night(IReadOnlyDictionary<string, string> stored, GameNightId night, Guid? series = null) =>
        Get(stored, NightKey(night))
        ?? Get(stored, NightSnapshotKey(night))
        ?? Series(stored, series ?? SeriesOf(stored, night));

    /// <summary>True when the series has its own list rather than the club's.</summary>
    public static bool SeriesDiffers(IReadOnlyDictionary<string, string> stored, Guid series) => Get(stored, SeriesKey(series)) is not null;

    /// <summary>True when the night has its own list rather than the one it took on opening.</summary>
    public static bool NightDiffers(IReadOnlyDictionary<string, string> stored, GameNightId night) => Get(stored, NightKey(night)) is not null;

    /// <summary>
    /// What to store when a night opens: the series it belongs to and the list it takes now. A night that
    /// already has a snapshot keeps it (opening is announced at least once).
    /// </summary>
    public static IReadOnlyList<(string Key, string? Value)> OnOpening(IReadOnlyDictionary<string, string> stored, GameNightId night, Guid? series)
    {
        if (Get(stored, NightSnapshotKey(night)) is not null)
        {
            return [];
        }

        return
        [
            (NightSeriesKey(night), series?.ToString()),
            (NightSnapshotKey(night), Series(stored, series) ?? "[]"),
        ];
    }

    /// <summary>A night goes back to its parent's list as it is now: its own list goes and its snapshot is taken again.</summary>
    public static IReadOnlyList<(string Key, string? Value)> NightBackToParent(IReadOnlyDictionary<string, string> stored, GameNightId night) =>
    [
        (NightKey(night), null),
        (NightSnapshotKey(night), Series(stored, SeriesOf(stored, night)) ?? "[]"),
    ];

    private static Guid? SeriesOf(IReadOnlyDictionary<string, string> stored, GameNightId night) =>
        Guid.TryParse(Get(stored, NightSeriesKey(night)), out var s) ? s : null;

    private static string? Get(IReadOnlyDictionary<string, string> stored, string key) =>
        stored.TryGetValue(key, out var v) && !string.IsNullOrWhiteSpace(v) ? v : null;
}
