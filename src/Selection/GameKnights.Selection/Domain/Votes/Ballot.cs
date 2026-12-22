using GameKnights.Selection.Domain.Phases;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;

namespace GameKnights.Selection.Domain.Votes;

/// <summary>
/// A participant's ranked games and OK/no marks for one game night. Every offered game is ranked,
/// OK, no, or left unmarked; an unmarked game is neither OK nor no and scores nothing.
/// </summary>
public sealed class Ballot
{
    private List<GameId> _ranks = [];
    private List<GameId> _ok = [];
    private List<GameId> _no = [];
    private Dictionary<GameId, TeachAnswer> _teach = [];

    private Ballot() { }

    public Guid Id { get; private set; }
    public GameNightId GameNightId { get; private set; }
    public PersonId PersonId { get; private set; }
    /// <summary>The ranked games in order of preference, with any empty place left out.</summary>
    public IReadOnlyList<GameId> Ranks => _ranks.Where(g => g != EmptyPlace).ToList();

    /// <summary>
    /// The places as the voter chose them on a Democracy night presented whole, or a night that is not a Democracy night (1st, 2nd, 3rd): an empty place
    /// is <see cref="EmptyPlace"/>, so a game chosen 3rd stays 3rd. Trailing empty places are not kept.
    /// </summary>
    public IReadOnlyList<GameId> Places => _ranks;

    /// <summary>A place with no game in it.</summary>
    public static readonly GameId EmptyPlace = new(Guid.Empty);
    public IReadOnlyList<GameId> Ok => _ok;
    public IReadOnlyList<GameId> No => _no;

    /// <summary>
    /// The voter's "Needs a teach" or "Knows the game" per listed game (FR-016d): never needed, never set
    /// by the system, and only for games ranked or ticked OK.
    /// </summary>
    public IReadOnlyDictionary<GameId, TeachAnswer> Teach => _teach;
    public Channel Channel { get; private set; }
    public bool IsProxy { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>
    /// True for a host's default ballot (FR-016a): their own nominations, preferred first, standing in
    /// until they cast a ballot of their own. Never stored.
    /// </summary>
    public bool IsDefault { get; private set; }

    public static Ballot Start(GameNightId night, PersonId person) =>
        new() { Id = Guid.NewGuid(), GameNightId = night, PersonId = person };

    /// <summary>
    /// A ballot as it was cast on a past night (the club import): its ranks and OK marks as given, kept to the games
    /// offered that night, with no policy to check because voting is long closed.
    /// </summary>
    public static Ballot Record(GameNightId night, PersonId person, IReadOnlyList<GameId> ranks, IReadOnlyList<GameId> ok, IReadOnlySet<GameId> offered, DateTimeOffset now)
    {
        var top = ranks.Where(offered.Contains).Distinct().ToList();
        return new()
        {
            Id = Guid.NewGuid(),
            GameNightId = night,
            PersonId = person,
            _ranks = top,
            _ok = [.. ok.Where(g => offered.Contains(g) && !top.Contains(g)).Distinct()],
            Channel = Channel.Import,
            IsProxy = true,
            UpdatedAt = now,
        };
    }

    /// <summary>A host's default ballot: their nominations, preferred game first (FR-016a).</summary>
    public static Ballot HostDefault(GameNightId night, PersonId host, IReadOnlyList<GameId> nominations) =>
        new() { Id = Guid.Empty, GameNightId = night, PersonId = host, _ranks = [.. nominations], IsDefault = true };

    /// <summary>
    /// The ballots that count (FR-016a): every cast ballot, and for each host who has not cast one,
    /// a default of their own active nominations, preferred first. Once a host saves picks, their own ballot replaces it.
    /// A night never opened for voting counts only the ballots cast (SC-005): <paramref name="choicePhase"/> is the id of the phase its
    /// participant choice runs. Opening a night sets up all its phases together (SetUpPhases), so the only nights without that
    /// phase are those the club import brought in.
    /// </summary>
    public static IReadOnlyList<Ballot> WithHostDefaults(
        GameNightId night, IReadOnlyList<Ballot> cast, IEnumerable<(PersonId Host, GameId Game, bool Preferred)> activeNominations,
        IEnumerable<Phase> phases, string? choicePhase)
    {
        if (choicePhase is null || !phases.Any(p => p.Kind == choicePhase))
        {
            return cast;
        }

        var voted = cast.Select(b => b.PersonId).ToHashSet();
        var defaults = activeNominations
            .Where(n => !voted.Contains(n.Host))
            .GroupBy(n => n.Host)
            .Select(g => HostDefault(night, g.Key, g.OrderByDescending(n => n.Preferred).Select(n => n.Game).Distinct().ToList()));
        return [.. cast, .. defaults];
    }

    /// <summary>
    /// Replace the ballot's contents once the night's participant choice option accepts them. Picks and
    /// teach answers are one ballot (FR-016d): <paramref name="teach"/> replaces the answers when given; when
    /// not given (null) the answers already on the ballot stay for the games still listed.
    /// </summary>
    public Refusal? Cast(
        IParticipantChoicePolicy choice, SelectionClubSettings club,
        IReadOnlyList<GameId> ranks, IReadOnlyCollection<GameId> ok, IReadOnlyCollection<GameId> no,
        IReadOnlySet<GameId> offered, Channel channel, bool isProxy, DateTimeOffset now,
        IReadOnlyDictionary<GameId, TeachAnswer>? teach = null)
    {
        var places = ranks.ToList();
        while (places.Count > 0 && places[^1] == EmptyPlace)
        {
            places.RemoveAt(places.Count - 1);
        }

        var refused = choice.Validate(places, ok, no, offered, club);
        if (refused is not null)
        {
            return refused;
        }

        _ranks = places;
        _ok = [.. ok];
        _no = [.. no];
        _teach = Listed(teach ?? _teach);
        Channel = channel;
        IsProxy = isProxy;
        UpdatedAt = now;
        return null;
    }

    /// <summary>The teach answers for games on the ballot; an answer goes when its game leaves the ballot.</summary>
    private Dictionary<GameId, TeachAnswer> Listed(IReadOnlyDictionary<GameId, TeachAnswer>? teach) =>
        (teach ?? new Dictionary<GameId, TeachAnswer>())
            .Where(kv => Enum.IsDefined(kv.Value) && kv.Key != EmptyPlace && (_ranks.Contains(kv.Key) || _ok.Contains(kv.Key)))
            .ToDictionary(kv => kv.Key, kv => kv.Value);

    /// <summary>Teach answers for games still offered.</summary>
    public IReadOnlyDictionary<GameId, TeachAnswer> EffectiveTeach(IReadOnlySet<GameId> offered) =>
        _teach.Where(kv => offered.Contains(kv.Key)).ToDictionary(kv => kv.Key, kv => kv.Value);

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

    /// <summary>The ballot as a merge record keeps it (FR-006a).</summary>
    public BallotSnapshot Snapshot() => new(Id, GameNightId.Value, PersonId.Value, [.. _ranks.Select(g => g.Value)], [.. _ok.Select(g => g.Value)],
        [.. _no.Select(g => g.Value)], _teach.ToDictionary(kv => kv.Key.Value, kv => kv.Value), Channel, IsProxy, UpdatedAt);

    /// <summary>A ballot that lost a merge clash, put back when the merge is undone.</summary>
    public static Ballot Restore(BallotSnapshot s) => new()
    {
        Id = s.Id,
        GameNightId = new GameNightId(s.Night),
        PersonId = new PersonId(s.Person),
        _ranks = [.. s.Ranks.Select(g => new GameId(g))],
        _ok = [.. s.Ok.Select(g => new GameId(g))],
        _no = [.. s.No.Select(g => new GameId(g))],
        _teach = s.Teach.ToDictionary(kv => new GameId(kv.Key), kv => kv.Value),
        Channel = s.Channel,
        IsProxy = s.IsProxy,
        UpdatedAt = s.UpdatedAt,
    };

    /// <summary>Undo a merge: the moved ballot is the name-only member's again.</summary>
    public void GiveBack(PersonId person) => PersonId = person;
}

/// <summary>A ballot as it stood before a merge.</summary>
public sealed record BallotSnapshot(
    Guid Id, Guid Night, Guid Person, IReadOnlyList<Guid> Ranks, IReadOnlyList<Guid> Ok, IReadOnlyList<Guid> No,
    IReadOnlyDictionary<Guid, TeachAnswer> Teach, Channel Channel, bool IsProxy, DateTimeOffset UpdatedAt);
