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
/// The kinds of phase a night runs, by the id each is stored, scheduled and named by in the API and MCP. A mode lists
/// which of these it runs; screens find a phase by its kind here, never through a mode.
/// </summary>
public static class PhaseKinds
{
    /// <summary>The host call: hosts nominate the games they will bring.</summary>
    public const string HostCall = "HostCall";

    /// <summary>Voting: people coming rank the games offered.</summary>
    public const string Voting = "Voting";
}

/// <summary>One phase a selection mode declares: its id (the name stored, and used by the API and MCP) and the stage that runs it.</summary>
public sealed record ModePhase(string Id, SelectionStage RunBy)
{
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
