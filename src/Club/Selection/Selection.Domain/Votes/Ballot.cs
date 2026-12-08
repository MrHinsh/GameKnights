using BoardGameClub.SharedKernel;
using BoardGameClub.SharedKernel.Events;

namespace BoardGameClub.Selection.Domain.Votes;

/// <summary>
/// A participant's ranked games and OK/no marks for one game night. Every offered game is ranked,
/// OK, no, or left unmarked; an unmarked game is neither OK nor no and scores nothing.
/// </summary>
public sealed class Ballot
{
    private List<GameId> _ranks = [];
    private List<GameId> _ok = [];
    private List<GameId> _no = [];

    private Ballot() { }

    public Guid Id { get; private set; }
    public GameNightId GameNightId { get; private set; }
    public PersonId PersonId { get; private set; }
    public IReadOnlyList<GameId> Ranks => _ranks;
    public IReadOnlyList<GameId> Ok => _ok;
    public IReadOnlyList<GameId> No => _no;
    public Channel Channel { get; private set; }
    public bool IsProxy { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public static Ballot Start(GameNightId night, PersonId person) =>
        new() { Id = Guid.NewGuid(), GameNightId = night, PersonId = person };

    /// <summary>Replace the ballot's contents after checking the rules.</summary>
    public Refusal? Cast(
        IReadOnlyList<GameId> ranks, IReadOnlyCollection<GameId> ok, IReadOnlyCollection<GameId> no,
        IReadOnlySet<GameId> offered, int maxRanks, Channel channel, bool isProxy, DateTimeOffset now)
    {
        var refused = Validate(ranks, ok, no, offered, maxRanks);
        if (refused is not null)
        {
            return refused;
        }

        _ranks = [.. ranks];
        _ok = [.. ok];
        _no = [.. no];
        Channel = channel;
        IsProxy = isProxy;
        UpdatedAt = now;
        return null;
    }

    public static Refusal? Validate(
        IReadOnlyList<GameId> ranks, IReadOnlyCollection<GameId> ok, IReadOnlyCollection<GameId> no,
        IReadOnlySet<GameId> offered, int maxRanks)
    {
        if (ranks.Count < 1)
        {
            return Refuse.Invalid("rank-at-least-one", "Rank at least one game.");
        }

        if (ranks.Count > maxRanks)
        {
            return Refuse.Invalid("too-many-ranks", $"You can rank up to {maxRanks} games.");
        }

        var all = ranks.Concat(ok).Concat(no).ToList();
        if (all.Count != all.Distinct().Count())
        {
            return Refuse.Invalid("game-marked-twice", "Each game can be ranked, OK or no, but only one of them.");
        }

        if (all.Any(g => !offered.Contains(g)))
        {
            return Refuse.Invalid("game-not-offered", "One of those games is no longer offered. Refresh the page.");
        }

        return null;
    }

    /// <summary>Ranks with withdrawn games removed, so later choices move up.</summary>
    public IReadOnlyList<GameId> EffectiveRanks(IReadOnlySet<GameId> offered) => _ranks.Where(offered.Contains).ToList();

    public IReadOnlyList<GameId> EffectiveOk(IReadOnlySet<GameId> offered) => _ok.Where(offered.Contains).ToList();

    /// <summary>
    /// Merge this (name-only) ballot into an account. The account's own ballot wins; otherwise this one
    /// becomes theirs. True when this ballot should be removed.
    /// </summary>
    public bool MergeInto(PersonId account, Ballot? accountsOwn)
    {
        if (accountsOwn is not null)
        {
            return true;
        }

        PersonId = account;
        return false;
    }
}
