using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace GameKnights.Selection.Contracts;

/// <summary>The three stages of selection; a mode says which stage runs each of its phases.</summary>
public enum SelectionStage
{
    HostSelection,
    GameOffering,
    ParticipantChoice,
}

/// <summary>
/// What a phase is for, whatever its mode calls it: shared screens and seeds find the phase they need by its purpose, never
/// by a phase id, which only its mode names. Written as its name in JSON.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<PhasePurpose>))]
public enum PhasePurpose
{
    /// <summary>The host call: hosts nominate the games they will bring.</summary>
    HostCall,

    /// <summary>Voting: participants fill in their ballots from the games offered.</summary>
    Voting,
}

/// <summary>What a person sees a phase called, by its purpose; a phase the night's mode doesn't name has none, and is called by its own stored name.</summary>
public static class PhasePurposeWords
{
    public static string Words(this PhasePurpose? purpose, string kind) => purpose switch
    {
        PhasePurpose.HostCall => "Host call",
        PhasePurpose.Voting => "Voting",
        _ => kind,
    };

    /// <summary>The same words for a purpose given as text, as the club defaults answer gives it.</summary>
    public static string Words(string? purpose, string kind) =>
        Enum.TryParse<PhasePurpose>(purpose, out var known) ? ((PhasePurpose?)known).Words(kind) : kind;
}

/// <summary>
/// One phase a selection mode declares: its id (the name stored, and used by the API and MCP), the stage that runs it
/// and what it is for.
/// </summary>
public sealed record ModePhase(string Id, SelectionStage RunBy, PhasePurpose Purpose)
{
    /// <summary>The id of the phase in a mode's phase list with the purpose (a mode declares one for each), or null when none has it.</summary>
    public static string? WithPurpose(IReadOnlyList<ModePhase> phases, PhasePurpose purpose) =>
        phases.FirstOrDefault(p => p.Purpose == purpose)?.Id;

    /// <summary>
    /// The id of the phase a name means in a mode's phase list, or null when it names none. Names match whatever
    /// their case; a whole number names the phase at that place in the list, counting from 0, as the API always took.
    /// </summary>
    public static string? Find(IReadOnlyList<ModePhase> phases, string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        if (phases.FirstOrDefault(p => p.Id.Equals(name.Trim(), StringComparison.OrdinalIgnoreCase)) is { } named)
        {
            return named.Id;
        }

        return int.TryParse(name, NumberStyles.Integer, CultureInfo.InvariantCulture, out var place) && place >= 0 && place < phases.Count
            ? phases[place].Id
            : null;
    }
}

/// <summary>When a strategy's message goes: when the phase it runs opens (no reminder), or at that phase's nth "closes soon" reminder.</summary>
public sealed record PhaseMessageTrigger(int? Reminder)
{
    public static PhaseMessageTrigger Opened => new((int?)null);

    public static PhaseMessageTrigger ReminderNo(int n) => new(n);
}

/// <summary>Where a message's button goes; Notifications turns it into a link.</summary>
public enum PhaseMessageLink
{
    /// <summary>Where members nominate games.</summary>
    Nominate,

    /// <summary>The club link, opened on the night.</summary>
    NightPage,
}

/// <summary>
/// A member message a stage strategy sends for the phase it runs, declared against "the phase I run", never a phase id.
/// <paramref name="Kind"/> is the message kind's name (stored with preferences and messages, so it never changes).
/// <paramref name="Subject"/> and <paramref name="Lead"/> are templates: <c>{club}</c>, <c>{day}</c> and <c>{by}</c> (the
/// phase's close, or "soon" when it has none); text between <c>{?by}</c> and <c>{/by}</c> appears only when the phase
/// has a close. <paramref name="Label"/> and <paramref name="Help"/> are the My messages wording, and
/// <paramref name="Order"/> its place in that list.
/// </summary>
public sealed record PhaseMessage(
    string Kind,
    PhaseMessageTrigger When,
    string Subject,
    string Lead,
    string Button,
    PhaseMessageLink Link,
    string Label,
    string Help,
    int Order);

/// <summary>
/// Reads a phase id written as a string, or as the number the outbox stored before phases were named by their mode
/// (domain events were serialised without a string enum converter, so 0 and 1 meant the host call and voting, the only
/// phases there were). Writes the id as a string.
/// </summary>
public sealed class PhaseIdJsonConverter : JsonConverter<string>
{
    private static readonly string[] Before = ["HostCall", "Voting"];

    public override string Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.TokenType == JsonTokenType.Number
            ? reader.TryGetInt32(out var n) && n >= 0 && n < Before.Length ? Before[n] : throw new JsonException($"No phase was stored as {reader.GetDouble()}.")
            : reader.GetString() ?? throw new JsonException("A phase id is missing.");

    public override void Write(Utf8JsonWriter writer, string value, JsonSerializerOptions options) => writer.WriteStringValue(value);
}
