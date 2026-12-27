using GameKnights.Library.Contracts;

namespace GameKnights.Api.Client.Screens;

/// <summary>
/// The game-list filters as the Night page and My picks draw them (FilterSheet.dc.html, NightPage.html, MyPicks.html): each
/// filter's key, label and choices, and choosing or clearing a choice on an <see cref="OfferedGameFinder"/>. One set of rules
/// for both pages, so the desktop chips and the phone Filters sheet agree.
/// </summary>
public static class OfferedGameFilters
{
    public const string GameType = "gametype";
    public const string Players = "players";
    public const string PlayTime = "playtime";
    public const string Weight = "complexity";
    public const string Host = "host";
    /// <summary>Host games' Find a game: the members who own a game, held in the finder's host names.</summary>
    public const string Owner = "owner";
    public const string Mechanism = "mechanism";
    public const string Teaching = "teaching";
    public const string YourPicks = "yourpicks";

    public const string NeedsTeach = "Host teaches";
    public const string EveryoneKnows = "No teach offered";
    public const string HidePicked = "Hide what I've picked";

    /// <summary>The board's three complexity choices; Heavy takes in the Very heavy band too.</summary>
    public static IReadOnlyList<string> Weights { get; } = [WeightBands.Light, WeightBands.Medium, WeightBands.Heavy];

    /// <summary>The Night page's desktop chips, in the board's order (Most wanted follows them).</summary>
    public static IReadOnlyList<(string Key, string Label)> NightChips { get; } =
        [(GameType, "Game type"), (Players, "Players"), (PlayTime, "Playing time"), (Weight, "Complexity"), (Host, "Host"), (Mechanism, "Mechanisms")];

    /// <summary>The Night page's phone Filters sheet groups; Mechanisms sits under More filters.</summary>
    public static IReadOnlyList<(string Key, string Label)> NightSheet { get; } =
        [(GameType, "Game type"), (Players, "Players"), (PlayTime, "Playing time"), (Weight, "Complexity"), (Host, "Host")];

    /// <summary>My picks' desktop chips: the Night page's, then Teaching; "Hide what I've picked" is its own toggle chip.</summary>
    public static IReadOnlyList<(string Key, string Label)> PicksChips { get; } = [.. NightChips, (Teaching, "Teaching")];

    /// <summary>My picks' phone Filters sheet: the Night page's groups, then Teaching and Your picks.</summary>
    public static IReadOnlyList<(string Key, string Label)> PicksSheet { get; } = [.. NightSheet, (Teaching, "Teaching"), (YourPicks, "Your picks")];

    /// <summary>Host games' Find a game desktop chips (HostGames.html): the Collection's filters.</summary>
    public static IReadOnlyList<(string Key, string Label)> FinderChips { get; } =
        [(GameType, "Game type"), (Players, "Players"), (PlayTime, "Playing time"), (Weight, "Complexity"), (Owner, "Owner"), (Mechanism, "Mechanisms")];

    /// <summary>Host games' phone Filters sheet; Mechanisms sits under More filters.</summary>
    public static IReadOnlyList<(string Key, string Label)> FinderSheet { get; } =
        [(GameType, "Game type"), (Players, "Players"), (PlayTime, "Playing time"), (Weight, "Complexity"), (Owner, "Owner")];

    private static readonly string[] AllKeys = [GameType, Players, PlayTime, Weight, Host, Mechanism, Teaching, YourPicks];

    public static IEnumerable<string> Choices(string key, IReadOnlyList<OfferedGameView> games) => key switch
    {
        GameType => GameTypes.All,
        Players => OfferedGameFinder.PlayerCounts.Select(n => $"{n}+"),
        PlayTime => OfferedGameFinder.PlayTimes.Select(OfferedGameFinder.PlayTimeWords),
        Weight => Weights,
        Host or Owner => games.SelectMany(g => g.HostNames).Distinct().Order(StringComparer.CurrentCulture),
        Teaching => [NeedsTeach, EveryoneKnows],
        YourPicks => [HidePicked],
        _ => games.SelectMany(g => g.Game.Mechanisms ?? []).Distinct().Order(StringComparer.CurrentCulture),
    };

    public static string Label(string key) => key switch
    {
        GameType => "Game type",
        Players => "Players",
        PlayTime => "Playing time",
        Weight => "Complexity",
        Host => "Host",
        Owner => "Owner",
        Teaching => "Teaching",
        YourPicks => "Your picks",
        _ => "Mechanisms",
    };

    /// <summary>A choice as a desktop menu shows it.</summary>
    public static string ChoiceText(string key, string choice) => key switch
    {
        GameType => GameTypes.Label(choice),
        Weight => choice switch
        {
            // BoardGameGeek's weights start at 1.
            WeightBands.Light => $"{choice} (1–{WeightBands.MediumFrom:0})",
            WeightBands.Medium => $"{choice} ({WeightBands.MediumFrom:0}–{WeightBands.HeavyFrom:0})",
            _ => $"{WeightBands.Heavy} ({WeightBands.HeavyFrom:0}+)",
        },
        _ => choice,
    };

    /// <summary>A choice as a chip shows it ("Light (1–2)", as shell.js's game filters and GK.activeChips draw it).</summary>
    public static string ChoiceLabel(string key, string choice) => key is GameType or Weight ? ChoiceText(key, choice) : choice;

    /// <summary>Players, playing time, teaching and Your picks take one choice; the rest take several.</summary>
    public static bool OneChoice(string key) => key is Players or PlayTime or Teaching or YourPicks;

    public static IReadOnlyCollection<string>? Values(OfferedGameFinder f, string key) => key switch
    {
        GameType => f.GameTypes,
        Players => f.Players is { } n ? [$"{n}+"] : null,
        PlayTime => OfferedGameFinder.PlayTimeMinutes(f.PlayTime) is not null ? [OfferedGameFinder.PlayTimeWords(f.PlayTime!)] : null,
        Weight => f.Complexity?.Where(b => b != WeightBands.VeryHeavy).ToList(),
        Host or Owner => f.Hosts,
        Teaching => f.Teaching is { } t ? [t ? NeedsTeach : EveryoneKnows] : null,
        YourPicks => f.HidePicked ? [HidePicked] : null,
        _ => f.Mechanisms,
    };

    public static bool IsOn(OfferedGameFinder f, string key, string choice) => Values(f, key)?.Contains(choice) == true;

    /// <summary>Every choice in use, for the removable chips under the search.</summary>
    public static IEnumerable<(string Filter, string Choice)> Chosen(OfferedGameFinder f) =>
        AllKeys.SelectMany(k => (Values(f, k) ?? []).Select(c => (k, c)));

    public static OfferedGameFinder Flip(OfferedGameFinder f, string key, string choice)
    {
        var now = (Values(f, key) ?? []).ToList();
        if (!now.Remove(choice))
        {
            now = OneChoice(key) ? [choice] : [.. now, choice];
        }

        return Set(f, key, now);
    }

    public static OfferedGameFinder Set(OfferedGameFinder f, string key, List<string> values)
    {
        var chosen = values.Count == 0 ? null : values;
        var one = chosen?.LastOrDefault();
        return key switch
        {
            GameType => f with { GameTypes = chosen },
            Players => f with { Players = one is null ? null : int.Parse(one.TrimEnd('+'), System.Globalization.CultureInfo.InvariantCulture) },
            PlayTime => f with { PlayTime = one is null ? null : OfferedGameFinder.PlayTimes.First(b => OfferedGameFinder.PlayTimeWords(b) == one) },
            Weight => f with { Complexity = chosen is null ? null : chosen.Contains(WeightBands.Heavy) ? [.. chosen, WeightBands.VeryHeavy] : chosen },
            Host or Owner => f with { Hosts = chosen },
            Teaching => f with { Teaching = one is null ? null : one == NeedsTeach },
            YourPicks => f with { HidePicked = one is not null },
            _ => f with { Mechanisms = chosen },
        };
    }

    public static OfferedGameFinder Clear(OfferedGameFinder f, string key) => Set(f, key, []);

    public static OfferedGameFinder ClearAll(OfferedGameFinder f) =>
        f with { Complexity = null, GameTypes = null, Hosts = null, Mechanisms = null, Players = null, PlayTime = null, Teaching = null, HidePicked = false };

    /// <summary>The shared Sort sheet behind the "Most wanted ▾" chip (shell.js GK.sortSheet).</summary>
    public static IReadOnlyList<(string Sort, string Label)> Sorts { get; } =
        [(OfferedGameFinder.MostWanted, "Most wanted"), (OfferedGameFinder.ByName, "By name"), (OfferedGameFinder.ByComplexity, "Complexity"), (OfferedGameFinder.ByPlayingTime, "Playing time")];

    public static string SortLabel(string sort) => Sorts.FirstOrDefault(s => s.Sort == sort).Label ?? "Most wanted";
}
