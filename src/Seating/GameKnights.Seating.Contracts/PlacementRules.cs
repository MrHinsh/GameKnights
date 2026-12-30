using System.Text.Json;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;
using GameKnights.SharedKernel.Options;

namespace GameKnights.Seating.Contracts;

/// <summary>A hard rule must not be broken (strategies never break it; the organiser may); a soft rule is a preference.</summary>
public enum PlacementRuleKind
{
    Hard,
    Soft,
}

/// <summary>What a placement rule reads beyond the ballots, its settings and its own data. Seating reads only what the night's rules need.</summary>
[Flags]
public enum PlacementRuleNeeds
{
    None = 0,
    Weights = 1,
    Newcomers = 2,
}

/// <summary>What a rule says about one person at one table.</summary>
public enum PlacementVerdict
{
    Allow,
    Block,
    Prefer,
}

/// <summary>
/// A rule's answer: its verdict, a plain-language reason for organisers, and a neutral reason for anyone
/// who may not see the rule's data (a Keep-apart pair is never named to them; FR-044).
/// </summary>
public sealed record PlacementCheck(PlacementVerdict Verdict, string Reason = "", string NeutralReason = "")
{
    public static readonly PlacementCheck Allowed = new(PlacementVerdict.Allow);

    public static PlacementCheck Block(string reason, string neutral) => new(PlacementVerdict.Block, reason, neutral);

    public static PlacementCheck Prefer(string reason) => new(PlacementVerdict.Prefer, reason, reason);
}

/// <summary>The table a rule checks: its game, host, the game's weight (0: no weight, or weights not read) and whether its host is willing to teach.</summary>
public sealed record PlacementTable(GameId GameId, PersonId Host, decimal Weight, bool WillingToTeach, IReadOnlyList<PersonId> Seated);

/// <summary>
/// What every rule reads (FR-044): the newcomer marks, the ballots with their teach answers, and each
/// rule's settings and data as the organiser stored them (JSON), by rule name.
/// </summary>
public sealed record PlacementSnapshot(
    IReadOnlySet<PersonId> Newcomers,
    IReadOnlyDictionary<PersonId, VoterBallot> Ballots,
    IReadOnlyDictionary<string, string?> Settings,
    IReadOnlyDictionary<string, string?> Data)
{
    public static readonly PlacementSnapshot Empty = new(
        new HashSet<PersonId>(), new Dictionary<PersonId, VoterBallot>(), new Dictionary<string, string?>(), new Dictionary<string, string?>());

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>A rule's settings, or its defaults when none are stored.</summary>
    public T SettingsFor<T>(string rule) where T : new() =>
        Settings.TryGetValue(rule, out var s) && !string.IsNullOrWhiteSpace(s) ? JsonSerializer.Deserialize<T>(s, Json) ?? new T() : new T();

    /// <summary>A rule's own data, or empty.</summary>
    public T DataFor<T>(string rule) where T : new() =>
        Data.TryGetValue(rule, out var s) && !string.IsNullOrWhiteSpace(s) ? JsonSerializer.Deserialize<T>(s, Json) ?? new T() : new T();

    public bool IsNew(PersonId person) => Newcomers.Contains(person);

    /// <summary>The person's teach answer for a game: true "Needs a teach", false "Knows the game", null unanswered.</summary>
    public bool? NeedsTeach(PersonId person, GameId game) =>
        Ballots.TryGetValue(person, out var b) && b.Teach is { } t && t.TryGetValue(game, out var needs) ? needs : null;

    public bool Ranked(PersonId person, GameId game) => Ballots.TryGetValue(person, out var b) && b.PlaceOf(game) is not null;

    /// <summary>Whether the person is on any game and said heavy (#113, FR-027).</summary>
    public bool AskedForHeavy(PersonId person) =>
        Ballots.TryGetValue(person, out var b) && b is { AnyGame: true, PreferredComplexity: PreferredComplexity.Heavy };
}

/// <summary>
/// Slot: a placement rule (docs/archive/design.md, Placement rules; FR-044), applied on top of every table building
/// strategy. One check: person, table and snapshot in; allow, block or prefer with its reasons out.
/// </summary>
public interface IPlacementRule : IOption
{
    PlacementRuleKind Kind { get; }

    /// <summary>The feature the policy comes from and belongs to; the Policies page groups by it (NM-16).</summary>
    PolicyFeature Feature { get; }

    /// <summary>Whether the rule goes by games' weights or by who is new. What it leaves out may be empty when it checks a seat.</summary>
    PlacementRuleNeeds Needs { get; }

    /// <summary>Plain-language help for the organiser's admin page.</summary>
    string Help { get; }

    PlacementCheck Check(PersonId person, PlacementTable table, PlacementSnapshot snapshot);

    /// <summary>Why these settings can't be used, in the organiser's words; null when they can.</summary>
    string? WhySettingsRefused(object settings) => null;
}

/// <summary>One rule's result on a seat.</summary>
public sealed record PlacementResult(string Rule, PlacementRuleKind Kind, PlacementVerdict Verdict, string Reason, string NeutralReason);

/// <summary>Every rule that is on for the night, in the organiser's order, with what it says.</summary>
public interface IPlacementRules
{
    /// <summary>What each rule says about seating the person at this game with this host; allows are left out.</summary>
    IReadOnlyList<PlacementResult> Check(PersonId person, GameId game, PersonId host, IReadOnlyList<PersonId> seated);

    /// <summary>True when a hard rule that is on blocks the seat.</summary>
    bool Blocks(PersonId person, GameId game, PersonId host, IReadOnlyList<PersonId> seated) =>
        Check(person, game, host, seated).Any(r => r is { Kind: PlacementRuleKind.Hard, Verdict: PlacementVerdict.Block });

    /// <summary>
    /// How strongly the soft rules prefer the seat: earlier rules in the organiser's order weigh more;
    /// 0 when no soft rule prefers it.
    /// </summary>
    int Preference(PersonId person, GameId game, PersonId host, IReadOnlyList<PersonId> seated);
}

/// <summary>No rules: every seat allowed, nothing preferred.</summary>
public sealed class NoPlacementRules : IPlacementRules
{
    public static readonly NoPlacementRules Instance = new();

    public IReadOnlyList<PlacementResult> Check(PersonId person, GameId game, PersonId host, IReadOnlyList<PersonId> seated) => [];

    public int Preference(PersonId person, GameId game, PersonId host, IReadOnlyList<PersonId> seated) => 0;
}

/// <summary>
/// The features policies come from (NM-16): Keep-apart pairs, newcomers (FR-022b) and teaching (the host's
/// teaching choice and the players' teach answers). A policy is listed only where its feature is set up.
/// </summary>
public enum PolicyFeature
{
    KeepApart,
    Newcomers,
    Teaching,
}

/// <summary>A policy as the organiser's Policies page lists it, with the feature it is grouped under.</summary>
public sealed record PlacementRuleDto(
    string Name, string DisplayName, PlacementRuleKind Kind, string HowItWorks, string Help, bool Built, bool On, int Order, string? Settings,
    PolicyFeature Feature = PolicyFeature.KeepApart, bool? ParentOn = null, string? ParentSettings = null);

/// <summary>
/// One entry of a list: a rule by name, whether it is on, in order, and (for a series or night) its own
/// settings as JSON, or null to take the club's.
/// </summary>
public sealed record PlacementRuleChoice(string Name, bool On, string? Settings = null);

/// <summary>A Keep-apart pair (organisers only).</summary>
public sealed record KeepApartPairDto(Guid Id, PersonId PersonA, PersonId PersonB);

/// <summary>The organiser turned rules on or off, reordered them, or changed one's settings, for the club or one night.</summary>
public sealed record PlacementRulesChanged(string Scope, string Change, PersonId? Actor) : DomainEvent, IAuditableEvent
{
    public Channel Channel => Channel.SignedIn;
    public string Action => nameof(PlacementRulesChanged);
    public string Subject => Scope;
    public string? Before => null;
    public string? After => Change;
}

/// <summary>The organiser's placement rules (FR-043 to FR-046a): organisers only, every change audited.</summary>
public interface IManagePlacementRules
{
    /// <summary>Every rule with its kind, help, whether it is built and on, its place and settings.</summary>
    Task<Result<IReadOnlyList<PlacementRuleDto>>> GetAsync(PersonId organiser, CancellationToken ct);
    /// <summary>Turn rules on or off and order them (the list's order).</summary>
    Task<Result<IReadOnlyList<PlacementRuleDto>>> ChooseAsync(IReadOnlyList<PlacementRuleChoice> choices, PersonId organiser, CancellationToken ct);
    /// <summary>A rule's own settings, as JSON (for example {"weightLimit":3.0}).</summary>
    Task<Result<IReadOnlyList<PlacementRuleDto>>> SetSettingsAsync(string rule, string settings, PersonId organiser, CancellationToken ct);
    /// <summary>The rules for one night: its own list when the organiser set one, else the club's.</summary>
    Task<Result<IReadOnlyList<PlacementRuleDto>>> GetNightAsync(GameNightId night, PersonId organiser, CancellationToken ct);
    /// <summary>Override the list for one night; null returns the night to the club's list.</summary>
    Task<Result<IReadOnlyList<PlacementRuleDto>>> SetNightAsync(GameNightId night, IReadOnlyList<PlacementRuleChoice>? choices, PersonId organiser, CancellationToken ct);
    /// <summary>
    /// A series' policies: its own list, else the club's (NM-16). Its API operation and MCP tool are not
    /// named yet (T222), so no screen calls this until they are.
    /// </summary>
    Task<Result<IReadOnlyList<PlacementRuleDto>>> GetSeriesAsync(Guid series, PersonId organiser, CancellationToken ct);
    /// <summary>Give a series its own list; null returns it to the club's. Nights already open keep theirs.</summary>
    Task<Result<IReadOnlyList<PlacementRuleDto>>> SetSeriesAsync(Guid series, IReadOnlyList<PlacementRuleChoice>? choices, PersonId organiser, CancellationToken ct);
    Task<Result<IReadOnlyList<KeepApartPairDto>>> GetPairsAsync(PersonId organiser, CancellationToken ct);
    Task<Result<IReadOnlyList<KeepApartPairDto>>> AddPairAsync(PersonId a, PersonId b, PersonId organiser, CancellationToken ct);
    Task<Result<IReadOnlyList<KeepApartPairDto>>> RemovePairAsync(Guid pairId, PersonId organiser, CancellationToken ct);
    /// <summary>
    /// Who is new: with no night, the people an organiser marked new (Membership keeps the marks); with a
    /// night, also everyone registered for it within their first NewcomerNights game nights, organisers
    /// excepted, less anyone an organiser marked not new (FR-022b).
    /// </summary>
    Task<IReadOnlyList<PersonId>> GetNewcomersAsync(GameNightId? night, CancellationToken ct);
    /// <summary>The night's rules that are on, in order, ready to check seats.</summary>
    Task<IPlacementRules> ForNightAsync(GameNightId night, IReadOnlyList<VoterBallot> ballots, CancellationToken ct);

    /// <summary>
    /// The night's offered games with no weight (a game not on BGG given none), when a policy that uses weight is on
    /// for the night: that policy does not apply to them, and Build tables hints so (FR-012d, T232). Empty otherwise.
    /// </summary>
    Task<IReadOnlyList<GameId>> GamesWithNoWeightAsync(GameNightId night, CancellationToken ct);

    /// <summary>Whether the night's policies give table teach by default (a teaching policy is on), before any host's switch (FR-046a, T221).</summary>
    Task<bool> TableTeachByDefaultAsync(GameNightId night, CancellationToken ct);
}
