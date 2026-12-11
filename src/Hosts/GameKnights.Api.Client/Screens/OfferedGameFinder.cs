namespace GameKnights.Api.Client.Screens;

/// <summary>
/// Search, filters and sort for the offered games on the game night page and the vote screen
/// (FR-018a): search by game, host or player; filter by complexity band, game type (T248), host and BGG mechanism,
/// several of each (a game matches any choice within a filter and every filter used); sort by most
/// wanted, by host or by name. The screens and the MCP tool use the same rules.
/// </summary>
public sealed record OfferedGameFinder(
    string? Search = null,
    IReadOnlyCollection<string>? Complexity = null,
    IReadOnlyCollection<string>? Hosts = null,
    IReadOnlyCollection<string>? Mechanisms = null,
    string Sort = OfferedGameFinder.MostWanted,
    IReadOnlyCollection<string>? GameTypes = null)
{
    public const string MostWanted = "wanted";
    public const string ByHost = "host";
    public const string ByName = "name";

    /// <summary>The complexity bands, from BGG's weight (1 to 5), lightest first.</summary>
    public static IReadOnlyList<string> Bands { get; } = ["Light", "Medium", "Heavy", "Very heavy"];

    public static string Band(decimal weight) => weight switch
    {
        < 2.0m => "Light",
        < 3.0m => "Medium",
        < 4.0m => "Heavy",
        _ => "Very heavy",
    };

    public bool AnyFilter => Complexity is { Count: > 0 } || GameTypes is { Count: > 0 } || Hosts is { Count: > 0 } || Mechanisms is { Count: > 0 };

    /// <summary>The games that match, in the chosen order.</summary>
    public IReadOnlyList<OfferedGameView> Apply(IEnumerable<OfferedGameView> games)
    {
        var text = Search?.Trim() ?? "";
        var shown = games.Where(g =>
            (text.Length == 0
                || g.Game.Name.Contains(text, StringComparison.CurrentCultureIgnoreCase)
                || g.HostNames.Any(h => h.Contains(text, StringComparison.CurrentCultureIgnoreCase))
                || g.PickedBy.Any(p => p.FirstName.Contains(text, StringComparison.CurrentCultureIgnoreCase)))
            && (Complexity is not { Count: > 0 } || Complexity.Contains(Band(g.Game.Weight), StringComparer.OrdinalIgnoreCase))
            && Library.Contracts.GameTypes.Matches(g.Game.GameTypes, GameTypes)
            && (Hosts is not { Count: > 0 } || g.HostNames.Any(h => Hosts.Contains(h, StringComparer.CurrentCultureIgnoreCase)))
            && (Mechanisms is not { Count: > 0 } || (g.Game.Mechanisms ?? []).Any(m => Mechanisms.Contains(m, StringComparer.OrdinalIgnoreCase))));

        return (Sort switch
        {
            ByHost => shown.OrderBy(g => g.HostNames.Count > 0 ? g.HostNames[0] : "", StringComparer.CurrentCulture).ThenBy(g => g.Game.Name, StringComparer.CurrentCulture),
            ByName => shown.OrderBy(g => g.Game.Name, StringComparer.CurrentCulture),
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
