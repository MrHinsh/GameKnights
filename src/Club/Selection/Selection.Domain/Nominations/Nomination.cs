using BoardGameClub.SharedKernel;

namespace BoardGameClub.Selection.Domain.Nominations;

/// <summary>A game a host offers to bring to a game night.</summary>
public sealed class Nomination
{
    private Nomination() { }

    public Guid Id { get; private set; }
    public GameNightId GameNightId { get; private set; }
    public PersonId HostPersonId { get; private set; }
    public GameId GameId { get; private set; }
    public bool Preferred { get; private set; }
    public int MinPlayers { get; private set; }
    public int MaxPlayers { get; private set; }
    public PersonId CopyOwnerPersonId { get; private set; }
    public bool Withdrawn { get; private set; }

    private List<NominationExpansion> _expansions = [];

    /// <summary>The expansions the host will bring, from BGG's list or as free text (FR-037).</summary>
    public IReadOnlyList<NominationExpansion> Expansions => _expansions;

    internal static Nomination Create(GameNightId night, PersonId host, GameId game, int min, int max, PersonId copyOwner) =>
        new() { Id = Guid.NewGuid(), GameNightId = night, HostPersonId = host, GameId = game, MinPlayers = min, MaxPlayers = max, CopyOwnerPersonId = copyOwner };

    internal void SetPreferred(bool preferred) => Preferred = preferred;

    internal void SetPlayers(int min, int max)
    {
        MinPlayers = min;
        MaxPlayers = max;
    }

    internal void AddExpansion(NominationExpansion expansion) => _expansions.Add(expansion);

    internal void RemoveExpansion(NominationExpansion expansion) => _expansions.Remove(expansion);

    internal void Withdraw()
    {
        Withdrawn = true;
        Preferred = false;
    }

    internal void Repoint(PersonId from, PersonId to)
    {
        if (HostPersonId == from)
        {
            HostPersonId = to;
        }

        if (CopyOwnerPersonId == from)
        {
            CopyOwnerPersonId = to;
        }
    }
}

/// <summary>The player range BGG gives a game, which a host may narrow, or widen only as far as a chosen BGG expansion allows.</summary>
public sealed record PlayerRange(int Min, int Max);

/// <summary>An expansion on a nomination: from BGG (with its id and player maximum, when BGG gives one) or free text.</summary>
public sealed record NominationExpansion(int? BggId, string Name, int? MaxPlayers);

/// <summary>A game night's nominations and the host-call rules.</summary>
public static class HostCall
{
    /// <summary>
    /// Add a nomination: at most <paramref name="maxPerHost"/> active nominations per host, players within
    /// BGG's range, and exactly one preferred when the host has any.
    /// </summary>
    public static Result<Nomination> Nominate(
        IReadOnlyList<Nomination> hostsActive, GameNightId night, PersonId host, GameId game, PlayerRange bgg,
        int? min, int? max, bool preferred, int maxPerHost)
    {
        if (hostsActive.Count >= maxPerHost)
        {
            return Refuse.Conflict("nomination-limit", $"You can nominate up to {maxPerHost} games for a night.");
        }

        if (hostsActive.Any(n => n.GameId == game))
        {
            return Refuse.Conflict("already-nominated", "You've already nominated that game.");
        }

        var lo = min ?? bgg.Min;
        var hi = max ?? bgg.Max;
        if (lo < bgg.Min || hi > bgg.Max || lo > hi || lo < 1)
        {
            return Refuse.Invalid("players-out-of-range", $"Players must be within the game's range ({bgg.Min}–{bgg.Max}).");
        }

        var nomination = Nomination.Create(night, host, game, lo, hi, host);
        var makePreferred = preferred || hostsActive.Count == 0;
        if (makePreferred)
        {
            foreach (var n in hostsActive)
            {
                n.SetPreferred(false);
            }
        }

        nomination.SetPreferred(makePreferred);
        return Result<Nomination>.Ok(nomination);
    }

    /// <summary>Withdraw a nomination; if it was preferred, the host's next one becomes preferred.</summary>
    public static void Withdraw(Nomination nomination, IReadOnlyList<Nomination> hostsActive)
    {
        var wasPreferred = nomination.Preferred;
        nomination.Withdraw();
        if (wasPreferred)
        {
            hostsActive.FirstOrDefault(n => n.Id != nomination.Id)?.SetPreferred(true);
        }
    }

    public static void MarkPreferred(Nomination nomination, IReadOnlyList<Nomination> hostsActive)
    {
        foreach (var n in hostsActive)
        {
            n.SetPreferred(n.Id == nomination.Id);
        }
    }

    public static void Repoint(Nomination nomination, PersonId from, PersonId to) => nomination.Repoint(from, to);

    public const int MaxExpansions = 10;
    public const int MaxExpansionNameLength = 100;

    /// <summary>The most players allowed: BGG's maximum, or more when a chosen BGG expansion supports more.</summary>
    public static int AllowedMax(Nomination nomination, PlayerRange bgg) =>
        Math.Max(bgg.Max, nomination.Expansions.Select(e => e.MaxPlayers ?? 0).DefaultIfEmpty(0).Max());

    /// <summary>Set the player range: from BGG's minimum up to <see cref="AllowedMax"/> (FR-037).</summary>
    public static Result<bool> SetPlayers(Nomination nomination, PlayerRange bgg, int min, int max)
    {
        var allowed = AllowedMax(nomination, bgg);
        if (min < Math.Max(1, bgg.Min) || max > allowed || min > max)
        {
            var with = allowed > bgg.Max ? $" ({allowed} with the expansions)" : "";
            return Refuse.Invalid("players-out-of-range", $"Players must be within the game's range ({bgg.Min}–{bgg.Max}{with}).");
        }

        nomination.SetPlayers(min, max);
        return Result<bool>.Ok(true);
    }

    /// <summary>Add an expansion; the same one twice, a blank name or more than <see cref="MaxExpansions"/> is refused.</summary>
    public static Result<bool> AddExpansion(Nomination nomination, NominationExpansion expansion)
    {
        var name = (expansion.Name ?? "").Trim();
        if (name.Length == 0 || name.Length > MaxExpansionNameLength)
        {
            return Refuse.Invalid("expansion-name", $"Give the expansion a name of up to {MaxExpansionNameLength} characters.");
        }

        if (nomination.Expansions.Count >= MaxExpansions)
        {
            return Refuse.Conflict("expansion-limit", $"A game can have up to {MaxExpansions} expansions.");
        }

        if (nomination.Expansions.Any(e => (expansion.BggId is not null && e.BggId == expansion.BggId)
            || string.Equals(e.Name, name, StringComparison.OrdinalIgnoreCase)))
        {
            return Refuse.Conflict("expansion-already-added", "That expansion is already on this game.");
        }

        nomination.AddExpansion(expansion with { Name = name, MaxPlayers = expansion.MaxPlayers is > 0 ? expansion.MaxPlayers : null });
        return Result<bool>.Ok(true);
    }

    /// <summary>Remove an expansion; a maximum it allowed shrinks back to what is still allowed.</summary>
    public static Result<bool> RemoveExpansion(Nomination nomination, PlayerRange bgg, string name)
    {
        var expansion = nomination.Expansions.FirstOrDefault(e => string.Equals(e.Name, name, StringComparison.OrdinalIgnoreCase));
        if (expansion is null)
        {
            return Refuse.NotFound("expansion-not-found", "That expansion isn't on this game.");
        }

        nomination.RemoveExpansion(expansion);
        var allowed = AllowedMax(nomination, bgg);
        if (nomination.MaxPlayers > allowed)
        {
            nomination.SetPlayers(Math.Min(nomination.MinPlayers, allowed), allowed);
        }

        return Result<bool>.Ok(true);
    }
}
