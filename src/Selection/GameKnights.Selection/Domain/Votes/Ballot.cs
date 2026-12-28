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
    /// The places as the voter chose them (1st, 2nd, 3rd), on every kind of night: an empty place is
    /// <see cref="EmptyPlace"/>, so a game chosen 3rd stays 3rd, and counts as a 3rd (FR-018). Trailing empty places are not kept.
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

    /// <summary>
    /// The voter will play any game, in place of picks (#113, FR-021): then there are no ranks, OK marks or teach answers,
    /// and the "Not for me" marks stay. It counts as having chosen and adds no points.
    /// </summary>
    public bool AnyGame { get; private set; }

    /// <summary>Whether the voter has chosen: picks, or any game. What "have picked" counts.</summary>
    public bool HasChosen => AnyGame || Ranks.Count > 0;

    /// <summary>How heavy a game someone on any game would like (FR-027); null for no preference, and for everyone with picks.</summary>
    public PreferredComplexity? PreferredComplexity { get; private set; }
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
    /// A ballot as it was cast on a past night (the club import): its places and OK marks as given, kept to the games
    /// offered that night (any other leaves its place empty), with no policy to check because voting is long closed.
    /// </summary>
    public static Ballot Record(
        GameNightId night, PersonId person, IReadOnlyList<GameId> ranks, IReadOnlyList<GameId> ok, IReadOnlySet<GameId> offered, DateTimeOffset now, bool anyGame = false,
        PreferredComplexity? preferredComplexity = null)
    {
        var top = Trimmed(ranks.Select((g, i) => offered.Contains(g) && !ranks.Take(i).Contains(g) ? g : EmptyPlace));
        return new()
        {
            Id = Guid.NewGuid(),
            GameNightId = night,
            PersonId = person,
            _ranks = top,
            _ok = [.. ok.Where(g => offered.Contains(g) && !top.Contains(g)).Distinct()],
            AnyGame = anyGame,
            PreferredComplexity = anyGame ? preferredComplexity : null,
            Channel = Channel.Import,
            IsProxy = true,
            UpdatedAt = now,
        };
    }

    /// <summary>A host's default ballot: their nominations, preferred game first (FR-016a).</summary>
    public static Ballot HostDefault(GameNightId night, PersonId host, IReadOnlyList<GameId> nominations) =>
        new() { Id = Guid.Empty, GameNightId = night, PersonId = host, _ranks = [.. nominations], IsDefault = true };

    /// <summary>
    /// The ballots that count (FR-016a): every ballot cast by someone coming, and for each host coming who has not cast one,
    /// a default of their own active nominations, preferred first and then by number (FR-020). Once a host saves picks, their own ballot replaces it.
    /// Someone who has withdrawn has no choices (FR-022): a host an organiser took off the night has their games still offered, but
    /// they stand in for nobody until the host comes back.
    /// A night never opened for voting counts only the ballots cast (SC-005): <paramref name="choicePhase"/> is the id of the phase its
    /// participant choice runs. Opening a night sets up all its phases together (SetUpPhases), so the only nights without that
    /// phase are those the club import brought in.
    /// </summary>
    public static IReadOnlyList<Ballot> WithHostDefaults(
        GameNightId night, IReadOnlyList<Ballot> cast, IEnumerable<(PersonId Host, GameId Game, bool Preferred, int Number)> activeNominations,
        IReadOnlySet<PersonId> coming, IEnumerable<Phase> phases, string? choicePhase)
    {
        if (choicePhase is null || !phases.Any(p => p.Kind == choicePhase))
        {
            return cast;
        }

        var voted = cast.Select(b => b.PersonId).ToHashSet();
        var defaults = activeNominations
            .Where(n => coming.Contains(n.Host) && !voted.Contains(n.Host))
            .GroupBy(n => n.Host)
            .Select(g => HostDefault(night, g.Key, g.OrderByDescending(n => n.Preferred).ThenBy(n => n.Number).Select(n => n.Game).Distinct().ToList()));
        return [.. cast.Where(b => coming.Contains(b.PersonId)), .. defaults];
    }

    /// <summary>
    /// Replace the ballot's contents once the night's participant choice option accepts them. Picks and
    /// teach answers are one ballot (FR-016d): <paramref name="teach"/> replaces the answers when given; when
    /// not given (null) the answers already on the ballot stay for the games still listed.
    /// </summary>
    /// <param name="anyGame">
    /// True: any game, in place of picks (FR-021), refused with a filled rank or an OK mark. The ranks, OK marks and teach
    /// answers go; choosing it keeps the "Not for me" marks there are, with any sent. False clears it. Left out (null): a
    /// rank or an OK mark replaces it, and nothing else does.
    /// </param>
    /// <param name="preferredComplexity">
    /// How heavy (FR-027), refused unless any game is sent with it. Any game sent without it is no preference; with any game
    /// left out, what was said stays for as long as any game does.
    /// </param>
    public Refusal? Cast(
        IParticipantChoicePolicy choice, SelectionClubSettings club,
        IReadOnlyList<GameId> ranks, IReadOnlyCollection<GameId> ok, IReadOnlyCollection<GameId> no,
        IReadOnlySet<GameId> offered, Channel channel, bool isProxy, DateTimeOffset now,
        IReadOnlyDictionary<GameId, TeachAnswer>? teach = null, bool? anyGame = null, PreferredComplexity? preferredComplexity = null)
    {
        var places = Trimmed(ranks);
        var picks = places.Count > 0 || ok.Count > 0;
        if (anyGame == true && picks)
        {
            return Refuse.Invalid("any-game-with-picks", "Choose any game, or pick games: not both.");
        }

        if (preferredComplexity is not null && anyGame != true)
        {
            return Refuse.Invalid("complexity-without-any-game", "How heavy goes with any game: choose any game first.");
        }

        var any = anyGame ?? (AnyGame && !picks);
        if (any && !AnyGame)
        {
            no = [.. no.Union(_no.Where(offered.Contains))];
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
        AnyGame = any;
        PreferredComplexity = anyGame == true ? preferredComplexity : any ? PreferredComplexity : null;
        Channel = channel;
        IsProxy = isProxy;
        UpdatedAt = now;
        return null;
    }

    /// <summary>
    /// Whether this ballot goes with its voter's withdrawal from the night at this time (FR-022): not one they cast after
    /// coming back.
    /// </summary>
    public bool GoesWithWithdrawal(DateTimeOffset at) => UpdatedAt <= at;

    /// <summary>The same, for the last withdrawal of each person; one with none keeps their ballot.</summary>
    public bool GoesWithWithdrawal(IReadOnlyDictionary<PersonId, DateTimeOffset> withdrawals) => withdrawals.TryGetValue(PersonId, out var at) && GoesWithWithdrawal(at);

    /// <summary>The places without trailing empty ones.</summary>
    private static List<GameId> Trimmed(IEnumerable<GameId> places)
    {
        var kept = places.ToList();
        while (kept.Count > 0 && kept[^1] == EmptyPlace)
        {
            kept.RemoveAt(kept.Count - 1);
        }

        return kept;
    }

    /// <summary>The teach answers for games on the ballot; an answer goes when its game leaves the ballot.</summary>
    private Dictionary<GameId, TeachAnswer> Listed(IReadOnlyDictionary<GameId, TeachAnswer>? teach) =>
        (teach ?? new Dictionary<GameId, TeachAnswer>())
            .Where(kv => Enum.IsDefined(kv.Value) && kv.Key != EmptyPlace && (_ranks.Contains(kv.Key) || _ok.Contains(kv.Key)))
            .ToDictionary(kv => kv.Key, kv => kv.Value);

    /// <summary>Teach answers for games still offered.</summary>
    public IReadOnlyDictionary<GameId, TeachAnswer> EffectiveTeach(IReadOnlySet<GameId> offered) =>
        _teach.Where(kv => offered.Contains(kv.Key)).ToDictionary(kv => kv.Key, kv => kv.Value);

    /// <summary>The places with each withdrawn game's own left empty: the later choices stay where they are (FR-017).</summary>
    public IReadOnlyList<GameId> EffectivePlaces(IReadOnlySet<GameId> offered) => Trimmed(_ranks.Select(g => offered.Contains(g) ? g : EmptyPlace));

    /// <summary>The ranked games still offered, in order of preference; <see cref="EffectivePlaces"/> says which place each holds.</summary>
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
        [.. _no.Select(g => g.Value)], _teach.ToDictionary(kv => kv.Key.Value, kv => kv.Value), Channel, IsProxy, UpdatedAt, AnyGame, PreferredComplexity);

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
        AnyGame = s.AnyGame,
        PreferredComplexity = s.PreferredComplexity,
    };

    /// <summary>Undo a merge: the moved ballot is the name-only member's again.</summary>
    public void GiveBack(PersonId person) => PersonId = person;
}

/// <summary>A ballot as it stood before a merge.</summary>
public sealed record BallotSnapshot(
    Guid Id, Guid Night, Guid Person, IReadOnlyList<Guid> Ranks, IReadOnlyList<Guid> Ok, IReadOnlyList<Guid> No,
    IReadOnlyDictionary<Guid, TeachAnswer> Teach, Channel Channel, bool IsProxy, DateTimeOffset UpdatedAt, bool AnyGame = false,
    PreferredComplexity? PreferredComplexity = null);
