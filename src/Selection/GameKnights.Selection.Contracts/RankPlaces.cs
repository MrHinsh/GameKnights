namespace GameKnights.Selection.Contracts;

/// <summary>
/// The 1st, 2nd and 3rd places on a night that is not a Democracy night (My picks), and on a Democracy night presented whole (#113): each place is that exact place.
/// A place with no game is <see cref="Guid.Empty"/>, so a game chosen 3rd stays 3rd; trailing empty places are dropped.
/// </summary>
public static class RankPlaces
{
    /// <summary>
    /// Choose <paramref name="place"/> (0 = 1st) for a game. A game already there is taken off it; the game leaves any
    /// other place it held; choosing the place it already holds frees it.
    /// </summary>
    public static List<Guid> Choose(IReadOnlyList<Guid> places, Guid game, int place)
    {
        var next = places.ToList();
        var was = next.IndexOf(game);
        if (was >= 0)
        {
            next[was] = Guid.Empty;
        }

        if (was != place)
        {
            while (next.Count <= place)
            {
                next.Add(Guid.Empty);
            }

            next[place] = game;
        }

        return Trim(next);
    }

    /// <summary>Free the place a game holds; the other picks keep their places.</summary>
    public static List<Guid> Free(IReadOnlyList<Guid> places, Guid game) =>
        Trim(places.Select(g => g == game ? Guid.Empty : g).ToList());

    /// <summary>The places without trailing empty ones.</summary>
    public static List<Guid> Trim(List<Guid> places)
    {
        while (places.Count > 0 && places[^1] == Guid.Empty)
        {
            places.RemoveAt(places.Count - 1);
        }

        return places;
    }
}
