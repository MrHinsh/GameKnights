using System.Text.Json;
using GameKnights.Seating.Contracts;
using GameKnights.SharedKernel;

namespace GameKnights.Seating.Domain;

/// <summary>
/// Which list of policies applies where (FR-043, NM-16, T222): the club's standing list; a series' own
/// list, or the club's when it has none; and a night's own list, or else its series' (or the club's) until it
/// opens. A night freezes its list, with each policy's settings, when it opens (decided 2026-12-10), so a later
/// club or series change reaches only nights not yet open; an organiser can still change an open night's own
/// list. Stored as text under these keys.
/// </summary>
public static class PolicyLevels
{
    public const string ClubKey = "rules";

    public static string SeriesKey(Guid series) => $"series:{series}:rules";

    public static string NightKey(GameNightId night) => $"night:{night.Value}:rules";

    public static string NightSeriesKey(GameNightId night) => $"night:{night.Value}:series";

    /// <summary>The club's list, or null when the organiser has not set one.</summary>
    public static string? Club(IReadOnlyDictionary<string, string> stored) => Get(stored, ClubKey);

    /// <summary>A series' list: its own, else the club's.</summary>
    public static string? Series(IReadOnlyDictionary<string, string> stored, Guid? series) =>
        (series is { } s ? Get(stored, SeriesKey(s)) : null) ?? Club(stored);

    /// <summary>
    /// A night's list: its own, else its series' (the series given, or the one it opened in).
    /// </summary>
    public static string? Night(IReadOnlyDictionary<string, string> stored, GameNightId night, Guid? series = null) =>
        Get(stored, NightKey(night))
        ?? Series(stored, series ?? SeriesOf(stored, night));

    /// <summary>True when the series has its own list rather than the club's.</summary>
    public static bool SeriesDiffers(IReadOnlyDictionary<string, string> stored, Guid series) => Get(stored, SeriesKey(series)) is not null;

    /// <summary>True when the night has its own list rather than its series' or the club's.</summary>
    public static bool NightDiffers(IReadOnlyDictionary<string, string> stored, GameNightId night) => Get(stored, NightKey(night)) is not null;

    /// <summary>
    /// What to store when a night opens: the series it belongs to, so it follows that series' list.
    /// </summary>
    public static IReadOnlyList<(string Key, string? Value)> OnOpening(IReadOnlyDictionary<string, string> stored, GameNightId night, Guid? series) =>
        Get(stored, NightSeriesKey(night)) is not null || series is null ? [] : [(NightSeriesKey(night), series.ToString())];

    /// <summary>A night goes back to its series' or the club's list as it is now: its own list goes.</summary>
    public static IReadOnlyList<(string Key, string? Value)> NightBackToParent(IReadOnlyDictionary<string, string> stored, GameNightId night) =>
        [(NightKey(night), null)];

    /// <summary>
    /// Freeze a night's policies (decided 2026-12-10; #55): unless it has its own list, its series' (the series given,
    /// else the one it opened in) or the club's list as it is now, with each policy's settings, becomes the night's
    /// own. Used when a night opens and by the upgrade for nights opened before freezing.
    /// </summary>
    public static IReadOnlyList<(string Key, string? Value)> FreezeNight(IReadOnlyDictionary<string, string> stored, GameNightId night, Guid? series)
    {
        if (NightDiffers(stored, night))
        {
            return [];
        }

        var text = Series(stored, series ?? SeriesOfNight(stored, night));
        var list = string.IsNullOrWhiteSpace(text) ? [] : JsonSerializer.Deserialize<List<PlacementRuleChoice>>(text, Json) ?? [];
        var frozen = list.Select(c => c with { Settings = c.Settings ?? stored.GetValueOrDefault($"rule:{c.Name}:settings") }).ToList();
        return [(NightKey(night), JsonSerializer.Serialize(frozen, Json))];
    }

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>The series a night opened in, if any.</summary>
    public static Guid? SeriesOfNight(IReadOnlyDictionary<string, string> stored, GameNightId night) => SeriesOf(stored, night);

    private static Guid? SeriesOf(IReadOnlyDictionary<string, string> stored, GameNightId night) =>
        Guid.TryParse(Get(stored, NightSeriesKey(night)), out var s) ? s : null;

    private static string? Get(IReadOnlyDictionary<string, string> stored, string key) =>
        stored.TryGetValue(key, out var v) && !string.IsNullOrWhiteSpace(v) ? v : null;
}
