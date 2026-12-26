using Microsoft.EntityFrameworkCore;

namespace GameKnights.SharedKernel.Data;

/// <summary>The module's merge records in its own DbContext; saved with the module's changes.</summary>
public sealed class MergeRecords<TModule>(DbContext db) : IMergeRecords<TModule>
{
    private static readonly string Kind = typeof(TModule).Name;

    public void Add(PersonId from, PersonId to, string payload, DateTimeOffset at) =>
        db.Set<MergeRecord>().Add(new MergeRecord { Id = Guid.NewGuid(), Kind = Kind, From = from.Value, To = to.Value, Payload = payload, At = at });

    public async Task<MergeRecord?> FindAsync(PersonId from, PersonId to, CancellationToken ct) =>
        (await db.Set<MergeRecord>()
            .Where(r => r.Kind == Kind && r.From == from.Value && r.To == to.Value && r.UndoneAt == null)
            .ToListAsync(ct))
            .OrderByDescending(r => r.At)
            .FirstOrDefault();

    public async Task<IReadOnlyList<MergeRecord>> GetMergedIntoAsync(PersonId to, CancellationToken ct) =>
        [.. (await db.Set<MergeRecord>()
            .Where(r => r.Kind == Kind && r.To == to.Value && r.UndoneAt == null)
            .ToListAsync(ct))
            .OrderByDescending(r => r.At)];
}
