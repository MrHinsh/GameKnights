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

    internal static Nomination Create(GameNightId night, PersonId host, GameId game, int min, int max, PersonId copyOwner) =>
        new() { Id = Guid.NewGuid(), GameNightId = night, HostPersonId = host, GameId = game, MinPlayers = min, MaxPlayers = max, CopyOwnerPersonId = copyOwner };

    internal void SetPreferred(bool preferred) => Preferred = preferred;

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

/// <summary>The player range BGG gives a game, which a host may narrow but not widen.</summary>
public sealed record PlayerRange(int Min, int Max);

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
}
