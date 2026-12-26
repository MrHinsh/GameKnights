using System.Text.Json;

namespace GameKnights.SharedKernel;

/// <summary>
/// What one module changed when two people were merged (FR-006a): a snapshot of every entry it moved, and of
/// every entry that lost a clash, so nothing is lost and an undo puts everything back exactly as it was.
/// </summary>
public sealed class MergeRecord
{
    public Guid Id { get; set; }
    /// <summary>Which of the module's merge handlers wrote it, when a module has more than one.</summary>
    public string Kind { get; set; } = "";
    public Guid From { get; set; }
    public Guid To { get; set; }
    public string Payload { get; set; } = "";
    public DateTimeOffset At { get; set; }
    public DateTimeOffset? UndoneAt { get; set; }
}

/// <summary>Driven port: a module's merge records, saved with the module's own changes. <typeparamref name="TModule"/> names the module.</summary>
public interface IMergeRecords<TModule>
{
    void Add(PersonId from, PersonId to, string payload, DateTimeOffset at);

    /// <summary>The latest record of this merge not yet undone, if any.</summary>
    Task<MergeRecord?> FindAsync(PersonId from, PersonId to, CancellationToken ct);

    /// <summary>The records of every merge into this person not yet undone, the latest first.</summary>
    Task<IReadOnlyList<MergeRecord>> GetMergedIntoAsync(PersonId to, CancellationToken ct);
}

/// <summary>How merge records' payloads are written.</summary>
public static class MergeJson
{
    public static JsonSerializerOptions Options { get; } = new(JsonSerializerDefaults.Web);
}
