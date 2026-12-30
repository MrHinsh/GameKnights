namespace GameKnights.Api.Client.Screens;

/// <summary>
/// The order of the offered games while a page is open: the one they had when it opened, so a list never moves under a finger as
/// people pick. They sort again when the sort, search or filters change; a game offered meanwhile goes at the end. One for
/// each open page.
/// </summary>
public sealed class OfferedGameOrder
{
    private readonly List<Guid> _order = [];
    private Guid _night;
    private OfferedGameFinder? _finder;

    /// <summary>The games that match, as <see cref="OfferedGameFinder.Apply"/> gives them, in the order this page holds.</summary>
    public IReadOnlyList<OfferedGameView> Apply(Guid night, OfferedGameFinder finder, IReadOnlyList<OfferedGameView> games, IReadOnlyCollection<Guid>? myPicks = null)
    {
        if (night != _night || !ReferenceEquals(finder, _finder))
        {
            (_night, _finder) = (night, finder);
            _order.Clear();
        }

        // All the games, not only those that match: one hidden by "Hide what I've picked" comes back in its own place.
        var held = _order.ToHashSet();
        _order.AddRange(new OfferedGameFinder(Sort: finder.Sort).Apply(games).Select(g => g.Game.Id).Where(id => !held.Contains(id)));
        var places = _order.Select((id, place) => (id, place)).ToDictionary(o => o.id, o => o.place);
        return finder.Apply(games, myPicks).OrderBy(g => places[g.Game.Id]).ToList();
    }
}
