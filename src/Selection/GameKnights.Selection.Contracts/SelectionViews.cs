using System.Text.Json.Serialization;

namespace GameKnights.Selection.Contracts;

/// <summary>A phase of a night: Kind is the id its selection mode gives it; Purpose is what it is for, whatever the mode calls it.</summary>
public sealed record PhaseView(string Kind, DateTimeOffset? OpensAt, DateTimeOffset? ClosesAt, string State, PhasePurpose? Purpose = null);

/// <summary>A phase a selection mode declares: its Kind, as a phase schedule and the phase operations name it, and its Purpose.</summary>
public sealed record ModePhaseView(string Kind, PhasePurpose Purpose);

/// <summary>Someone who picked a game, and at what position (1 = first). Votes are open (FR-018).</summary>
public sealed record PickerView(string Name, int Position);

/// <summary>
/// A ballot to save. <c>Teach</c> is optional: per listed game, "NeedsTeach" or "KnowsGame"; when given, a
/// game left out is unanswered; when not given, the ballot keeps its answers. Answers for games not ranked or
/// ticked OK are dropped (FR-016d). <c>Ranks</c> may hold an empty place (<see cref="Guid.Empty"/>), so a later choice stays in
/// its own. <c>AnyGame</c> (#113, FR-021): true for any game in place of picks, refused <c>any-game-with-picks</c> with a filled
/// rank or an OK mark; false clears it; left out, a rank or an OK mark replaces it.
/// <c>PreferredComplexity</c> (FR-027): "Light", "Medium" or "Heavy", only with <c>AnyGame</c> true; left out with it, no preference.
/// Refused <c>complexity-without-any-game</c> without it, and <c>complexity-unknown</c> for any other text.
/// </summary>
public sealed record BallotInput(IReadOnlyList<Guid> Ranks, IReadOnlyList<Guid> Ok, IReadOnlyList<Guid> No, IReadOnlyDictionary<Guid, string>? Teach = null, bool? AnyGame = null,
    string? PreferredComplexity = null);

/// <summary>
/// A ballot as its voter and organisers see it, with the voter's teach answers (FR-016d). <c>IsDefault</c>:
/// a host's own nominations, standing as their picks until they change them (FR-016a).
/// </summary>
/// <remarks><c>RememberedOk</c> and <c>RememberedNo</c> (FR-101-12): the voter's last OK or Not for me on games this night offers
/// with no mark on it, returned to the voter alone and only when asked for (includeRemembered), else left out; they are not on the ballot until the voter saves. No remembered OK comes
/// with <c>AnyGame</c>. <c>Ranks</c> leaves empty places out; <c>Places</c> holds each choice in its own place, one a host has
/// withdrawn left empty. <c>PreferredComplexity</c>: how heavy someone on any game would like it, null for no preference.</remarks>
public sealed record BallotView(Guid PersonId, IReadOnlyList<Guid> Ranks, IReadOnlyList<Guid> Ok, IReadOnlyList<Guid> No, DateTimeOffset? UpdatedAt, IReadOnlyDictionary<Guid, string>? Teach = null, bool IsDefault = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<Guid>? RememberedOk = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<Guid>? RememberedNo = null,
    IReadOnlyList<Guid>? Places = null, bool AnyGame = false,
    string? PreferredComplexity = null);

/// <summary>Reading a ballot's teach answers from text.</summary>
public static class TeachAnswers
{
    /// <summary>
    /// The answers that parse ("NeedsTeach" or "KnowsGame"); anything else is unanswered. Null when none were
    /// sent, so the ballot keeps the answers it has (FR-016d).
    /// </summary>
    public static Dictionary<SharedKernel.GameId, TeachAnswer>? Parse(IReadOnlyDictionary<Guid, string>? teach) =>
        teach?
            .Where(kv => Enum.TryParse<TeachAnswer>(kv.Value, ignoreCase: true, out var a) && Enum.IsDefined(a))
            .ToDictionary(kv => new SharedKernel.GameId(kv.Key), kv => Enum.Parse<TeachAnswer>(kv.Value, ignoreCase: true));

    public static Dictionary<Guid, string> ToText(IReadOnlyDictionary<SharedKernel.GameId, TeachAnswer>? teach) =>
        (teach ?? new Dictionary<SharedKernel.GameId, TeachAnswer>()).ToDictionary(kv => kv.Key.Value, kv => kv.Value.ToString());

    public static string Words(this TeachAnswer answer) => answer == TeachAnswer.NeedsTeach ? "Needs a teach" : "Knows the game";
}

public sealed record ScoreView(string GameName, decimal Score, int Supporters, bool Elected, bool Runs);

/// <summary>
/// One stage strategy as `GET /api/selection/strategies` lists it (M49; `list_strategies`): its stage
/// (Mode, HostSelection, GameOffering or ParticipantChoice), its name and what people see it called, how
/// it works, its phases, its settings with their defaults (JSON) and whether it is built. A mode also gives ModePhases, its phases in order, each with its purpose.
/// </summary>
public sealed record SelectionStrategyView(
    string Stage, string Name, string DisplayName, string HowItWorks, IReadOnlyList<string> Phases, string Settings, bool Built, IReadOnlyList<ModePhaseView>? ModePhases = null);
