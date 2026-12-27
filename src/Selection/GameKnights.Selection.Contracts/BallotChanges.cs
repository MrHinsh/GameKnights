namespace GameKnights.Selection.Contracts;

/// <summary>
/// What a tap changes on a ballot (#113). A page can be behind the ballot, as when picks were changed in another tab, so a tap
/// is kept as what the person asked for, from what they saw, and made on the ballot as it is read just before it is saved.
/// Everything else on the ballot stays. A tap that asks for what is already so changes nothing.
/// </summary>
public static class BallotChanges
{
    /// <summary>The ballot as it is, to change and save: each choice in its own place, a game no longer offered left out.</summary>
    public static BallotInput From(BallotView ballot, IReadOnlySet<Guid> offered) => new(
        RankPlaces.Trim((ballot.Places ?? ballot.Ranks).Select(g => offered.Contains(g) ? g : Guid.Empty).ToList()),
        ballot.Ok.Where(offered.Contains).ToList(), ballot.No.Where(offered.Contains).ToList(), ballot.Teach, ballot.AnyGame, ballot.PreferredComplexity);

    /// <summary>A game for one place (0 = 1st): it leaves its marks and any other place, and replaces any game there.</summary>
    public static BallotInput Choose(this BallotInput ballot, Guid game, int place) => ballot with
    {
        Ranks = ballot.Ranks.ElementAtOrDefault(place) == game ? ballot.Ranks : RankPlaces.Choose(ballot.Ranks, game, place),
        Ok = Without(ballot.Ok, game),
        No = Without(ballot.No, game),
        AnyGame = false,
        PreferredComplexity = null,
    };

    /// <summary>A game as the next place, or in the first empty one when the last is taken; nothing when it has a place or all are taken.</summary>
    public static BallotInput ChooseNext(this BallotInput ballot, Guid game, int places)
    {
        var free = ballot.Ranks.Count < places ? ballot.Ranks.Count : ballot.Ranks.ToList().IndexOf(Guid.Empty);
        return free < 0 || ballot.Ranks.Contains(game) ? ballot : ballot.Choose(game, free);
    }

    /// <summary>Empties a place the person saw this game in; another game there now stays.</summary>
    public static BallotInput Clear(this BallotInput ballot, Guid game, int place) =>
        ballot.Ranks.ElementAtOrDefault(place) == game ? ballot with { Ranks = RankPlaces.Free(ballot.Ranks, game) } : ballot;

    /// <summary>
    /// Takes a game off its place. With <paramref name="closeUp"/>, and no empty place, the later picks move up, as a list of
    /// picks shows them doing; otherwise every other pick keeps the place it holds.
    /// </summary>
    public static BallotInput TakeOut(this BallotInput ballot, Guid game, bool closeUp) => ballot with
    {
        Ranks = closeUp && !ballot.Ranks.Contains(Guid.Empty) ? Without(ballot.Ranks, game) : RankPlaces.Free(ballot.Ranks, game),
    };

    /// <summary>A game changes places with the one the person saw next to it, unless either has gone or they have changed places already.</summary>
    public static BallotInput MovePast(this BallotInput ballot, Guid game, Guid other, bool up)
    {
        var places = ballot.Ranks.ToList();
        var (from, to) = (places.IndexOf(game), places.IndexOf(other));
        if (from < 0 || to < 0 || from > to != up)
        {
            return ballot;
        }

        (places[from], places[to]) = (other, game);
        return ballot with { Ranks = places };
    }

    /// <summary>Marks a game OK, which takes it off its place and replaces any game; or takes the mark away.</summary>
    public static BallotInput MarkOk(this BallotInput ballot, Guid game, bool on, bool closeUp = false) => on
        ? ballot.TakeOut(game, closeUp) with { Ok = [.. Without(ballot.Ok, game), game], No = Without(ballot.No, game), AnyGame = false, PreferredComplexity = null }
        : ballot with { Ok = Without(ballot.Ok, game) };

    /// <summary>Marks a game Not for me, which takes it off its place and stays beside any game; or takes the mark away.</summary>
    public static BallotInput MarkNo(this BallotInput ballot, Guid game, bool on, bool closeUp = false) => on
        ? ballot.TakeOut(game, closeUp) with { Ok = Without(ballot.Ok, game), No = [.. Without(ballot.No, game), game] }
        : ballot with { No = Without(ballot.No, game) };

    /// <summary>Any game in place of every pick, OK and answer (FR-021); the Not for me marks stay, and how heavy when they are on any game already.</summary>
    public static BallotInput ChooseAnyGame(this BallotInput ballot) => ballot with { Ranks = [], Ok = [], Teach = null, AnyGame = true };

    /// <summary>How heavy, for someone on any game (FR-027); null for no preference. Nothing when they are on any game no longer.</summary>
    public static BallotInput Prefer(this BallotInput ballot, string? complexity) =>
        ballot.AnyGame == true ? ballot with { PreferredComplexity = complexity } : ballot;

    /// <summary>Any game no longer, nor how heavy.</summary>
    public static BallotInput ClearAnyGame(this BallotInput ballot) => ballot with { AnyGame = false, PreferredComplexity = null };

    /// <summary>The voter's answer about a game they listed (FR-016d); null takes it back.</summary>
    public static BallotInput Answer(this BallotInput ballot, Guid game, string? answer)
    {
        var teach = (ballot.Teach ?? new Dictionary<Guid, string>()).Where(t => t.Key != game).ToDictionary(t => t.Key, t => t.Value);
        if (answer is not null)
        {
            teach[game] = answer;
        }

        return ballot with { Teach = teach };
    }

    private static List<Guid> Without(IReadOnlyList<Guid> games, Guid game) => games.Where(g => g != game).ToList();
}
