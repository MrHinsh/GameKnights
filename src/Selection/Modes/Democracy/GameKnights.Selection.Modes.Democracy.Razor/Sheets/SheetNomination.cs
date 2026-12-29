using GameKnights.Api.Client.Screens;
using GameKnights.Library.Contracts;

namespace GameKnights.Selection.Modes.Democracy.Razor.Sheets;

/// <summary>
/// One of this week's nominations as the sheets Sheet view opens show it: the game, who hosts it, its player range and its host's
/// tutorial, if they gave one.
/// </summary>
public sealed record SheetNomination(GameView Game, IReadOnlyList<string> Hosts, int MinPlayers, int MaxPlayers, string? TutorialLink = null)
{
    /// <summary>Every nominated game once, by name: all its hosts, and the widest range they set.</summary>
    public static IReadOnlyList<SheetNomination> From(IEnumerable<DemocracyNightHost> hosts) =>
        hosts.SelectMany(h => h.Nominations.Select(g => (h.Name, Offer: g)))
            .GroupBy(x => x.Offer.Game.Id)
            .Select(g => new SheetNomination(g.First().Offer.Game, g.Select(x => x.Name).ToList(), g.Min(x => x.Offer.MinPlayers), g.Max(x => x.Offer.MaxPlayers),
                g.Select(x => x.Offer.Game.TutorialLink).FirstOrDefault(l => l is not null)))
            .OrderBy(n => n.Game.Name, StringComparer.CurrentCulture)
            .ToList();
}