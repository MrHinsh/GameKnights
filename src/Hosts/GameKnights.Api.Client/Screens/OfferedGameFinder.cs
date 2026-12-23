namespace GameKnights.Api.Client.Screens;

/// <summary>
/// Search, filters and sort for the offered games on the game night page and the vote screen
/// (FR-018a): search by game, host or player; filter by complexity band, game type (T248), host and BGG mechanism,
/// several of each (a game matches any choice within a filter and every filter used); sort by most
/// wanted, by name, by complexity or by playing time (the shared Sort sheet), or by host. The screens and the MCP tool use the same rules.
/// </summary>
public sealed record OfferedGameFinder(
    string? Search = null,
    IReadOnlyCollection<string>? Complexity = null,
    IReadOnlyCollection<string>? Hosts = null,
    IReadOnlyCollection<string>? Mechanisms = null,
    string Sort = OfferedGameFinder.MostWanted,
    IReadOnlyCollection<string>? GameTypes = null,
    int? Players = null,
    string? PlayTime = null,
    bool? Teaching = null,
    bool HidePicked = false)
{
    public const string MostWanted = "wanted";
    public const string ByHost = "host";
    public const string ByName = "name";
    /// <summary>The Sort sheet's Complexity: lightest first.</summary>
    public const string ByComplexity = "complexity";
    /// <summary>The Sort sheet's Playing time: shortest first.</summary>
    public const string ByPlayingTime = "time";

    /// <summary>The player counts the Players filter offers (board S4: "2+" to "5+"): a game for at least that many.</summary>
    public static IReadOnlyList<int> PlayerCounts { get; } = [2, 3, 4, 5];

    /// <summary>The playing-time bands (FR-312-2): short is up to 30 minutes, medium up to 60, long up to 120.</summary>
    public static IReadOnlyList<string> PlayTimes { get; } = ["short", "medium", "long"];

    public static int? PlayTimeMinutes(string? band) => band?.Trim().ToLowerInvariant() switch
    {
        "short" or "30" => 30,
        "medium" or "60" => 60,
        "long" or "120" => 120,
        _ => null,
    };

    public static string PlayTimeWords(string band) => $"Up to {PlayTimeMinutes(band)} min";

    /// <summary>A game is taught at the table when a host said "Willing to teach" (FR-012b).</summary>
    public static bool IsTaught(OfferedGameView g) => string.Equals(g.Teaching, "Willing to teach", StringComparison.Ordinal);

    /// <summary>Only the game-list filters of FR-312-2 (players, playing time, teaching, hide what I've picked).</summary>
    public bool AnyListFilter => Players is not null || PlayTimeMinutes(PlayTime) is not null || Teaching is not null || HidePicked;

    /// <summary>
    /// Keeps the games that match players, playing time, teaching and "hide what I've picked" (FR-312-2); <paramref name="myPicks"/>
    /// is the caller's own ranked picks, and only theirs.
    /// </summary>
    public IEnumerable<OfferedGameView> ApplyListFilters(IEnumerable<OfferedGameView> games, IReadOnlyCollection<Guid>? myPicks)
    {
        var minutes = PlayTimeMinutes(PlayTime);
        return games.Where(g =>
            (Players is not { } n || (g.MaxPlayers ?? g.Game.MaxPlayers) >= n)
            && (minutes is not { } m || g.Game.PlayingTimeMinutes <= m)
            && (Teaching is not { } t || IsTaught(g) == t)
            && (!HidePicked || myPicks is null || !myPicks.Contains(g.Game.Id)));
    }

    /// <summary>The complexity bands, from BGG's weight (1 to 5), lightest first.</summary>
    public static IReadOnlyList<string> Bands { get; } = ["Light", "Medium", "Heavy", "Very heavy"];

    public static string Band(decimal weight) => weight switch
    {
        < 2.0m => "Light",
        < 3.0m => "Medium",
        < 4.0m => "Heavy",
        _ => "Very heavy",
    };

    public bool AnyFilter => Complexity is { Count: > 0 } || GameTypes is { Count: > 0 } || Hosts is { Count: > 0 } || Mechanisms is { Count: > 0 } || AnyListFilter;

    /// <summary>The games that match, in the chosen order; <paramref name="myPicks"/> is the viewer's own ranked picks, for "Hide what I've picked".</summary>
    public IReadOnlyList<OfferedGameView> Apply(IEnumerable<OfferedGameView> games, IReadOnlyCollection<Guid>? myPicks = null)
    {
        var text = Search?.Trim() ?? "";
        var shown = ApplyListFilters(games, myPicks).Where(g =>
            (text.Length == 0
                || g.Game.Name.Contains(text, StringComparison.CurrentCultureIgnoreCase)
                || g.HostNames.Any(h => h.Contains(text, StringComparison.CurrentCultureIgnoreCase))
                || g.PickedBy.Any(p => p.Name.Contains(text, StringComparison.CurrentCultureIgnoreCase)))
            && (Complexity is not { Count: > 0 } || Complexity.Contains(Band(g.Game.Weight), StringComparer.OrdinalIgnoreCase))
            && Library.Contracts.GameTypes.Matches(g.Game.GameTypes, GameTypes)
            && (Hosts is not { Count: > 0 } || g.HostNames.Any(h => Hosts.Contains(h, StringComparer.CurrentCultureIgnoreCase)))
            && (Mechanisms is not { Count: > 0 } || (g.Game.Mechanisms ?? []).Any(m => Mechanisms.Contains(m, StringComparer.OrdinalIgnoreCase))));

        return (Sort switch
        {
            ByHost => shown.OrderBy(g => g.HostNames.Count > 0 ? g.HostNames[0] : "", StringComparer.CurrentCulture).ThenBy(g => g.Game.Name, StringComparer.CurrentCulture),
            ByName => shown.OrderBy(g => g.Game.Name, StringComparer.CurrentCulture),
            ByComplexity => shown.OrderBy(g => g.Game.Weight).ThenBy(g => g.Game.Name, StringComparer.CurrentCulture),
            ByPlayingTime => shown.OrderBy(g => g.Game.PlayingTimeMinutes).ThenBy(g => g.Game.Name, StringComparer.CurrentCulture),
            _ => shown.OrderByDescending(g => g.PickedBy.Count).ThenBy(g => g.Game.Name, StringComparer.CurrentCulture),
        }).ToList();
    }

    /// <summary>"Showing 3 of 8 games", or "No games match" (FR-018a).</summary>
    public static string Shown(int shown, int total) =>
        shown == 0 && total > 0 ? "No games match. Remove a filter or change the search to see more."
        : shown == total ? $"Showing all {total} games"
        : $"Showing {shown} of {total} games";

    /// <summary>The choices each filter offers for these games, with how many games have each.</summary>
    public static IReadOnlyList<(string Choice, int Games)> Choices(IEnumerable<OfferedGameView> games, string filter)
    {
        var list = games.ToList();
        return filter switch
        {
            "complexity" => Bands.Select(b => (b, list.Count(g => Band(g.Game.Weight) == b))).Where(x => x.Item2 > 0).ToList(),
            // Every type and Unclassified, as board 32 lists them, each with its count.
            "gametype" => Library.Contracts.GameTypes.Choices.Select(t => (t, list.Count(g => Library.Contracts.GameTypes.Shown(g.Game.GameTypes).Contains(t)))).ToList(),
            "host" => list.SelectMany(g => g.HostNames).Distinct(StringComparer.CurrentCultureIgnoreCase).Order(StringComparer.CurrentCulture)
                .Select(h => (h, list.Count(g => g.HostNames.Contains(h, StringComparer.CurrentCultureIgnoreCase)))).ToList(),
            _ => list.SelectMany(g => g.Game.Mechanisms ?? []).Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.CurrentCulture)
                .Select(m => (m, list.Count(g => (g.Game.Mechanisms ?? []).Contains(m, StringComparer.OrdinalIgnoreCase)))).ToList(),
        };
    }
}

/// <summary>The offered-games list filters the API takes (FR-312-2), as query parameters.</summary>
public sealed record OfferedGameListFilter(int? Players = null, string? PlayTime = null, bool? Teaching = null, bool? HidePicked = null)
{
    public bool Any => Players is not null || !string.IsNullOrWhiteSpace(PlayTime) || Teaching is not null || HidePicked == true;

    public OfferedGameFinder Finder => new(Players: Players, PlayTime: PlayTime, Teaching: Teaching, HidePicked: HidePicked == true);

    public string Query()
    {
        var parts = new List<string>();
        if (Players is { } p) parts.Add($"players={p}");
        if (!string.IsNullOrWhiteSpace(PlayTime)) parts.Add($"playTime={Uri.EscapeDataString(PlayTime.Trim())}");
        if (Teaching is { } t) parts.Add($"teaching={(t ? "true" : "false")}");
        if (HidePicked is { } h) parts.Add($"hidePicked={(h ? "true" : "false")}");
        return parts.Count == 0 ? "" : "?" + string.Join('&', parts);
    }
}
