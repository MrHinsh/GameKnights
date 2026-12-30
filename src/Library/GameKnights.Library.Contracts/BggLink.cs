using System.Text.RegularExpressions;

namespace GameKnights.Library.Contracts;

/// <summary>What counts as a link to a game on BoardGameGeek, for everyone who takes one pasted.</summary>
public static partial class BggLink
{
    [GeneratedRegex(@"boardgamegeek\.com/(?:boardgame|boardgameexpansion|boardgameaccessory)/(\d+)", RegexOptions.IgnoreCase)]
    private static partial Regex Address();

    /// <summary>
    /// The BGG id in a pasted link, or null when the text holds none. Finding one does not prove the game can be offered: BGG
    /// may not know the id, and it may be an expansion or accessory.
    /// </summary>
    public static int? FindBggId(string? text) =>
        Address().Match(text ?? "") is { Success: true } m && int.TryParse(m.Groups[1].Value, out var id) ? id : null;
}
