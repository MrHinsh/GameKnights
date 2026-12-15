using System.Text.Json;
using GameKnights.SharedKernel.Events;
using Microsoft.EntityFrameworkCore;

namespace GameKnights.SharedKernel.Data;

/// <summary>A domain event saved in the same transaction as the change that raised it.</summary>
public sealed class OutboxMessage
{
    public long Id { get; set; }
    public Guid EventId { get; set; }
    public string Type { get; set; } = "";
    public string Payload { get; set; } = "";
    public DateTimeOffset OccurredAt { get; set; }
    public DateTimeOffset? DispatchedAt { get; set; }
}

/// <summary>Records that a handler has processed an event, so redelivery does nothing.</summary>
public sealed class InboxRecord
{
    public Guid EventId { get; set; }
    public string Handler { get; set; } = "";
    public DateTimeOffset ProcessedAt { get; set; }
}

/// <summary>
/// Base for every module's DbContext: one schema per module, with its own outbox and inbox.
/// Events added through <see cref="IOutbox"/> are written as rows when the context saves.
/// </summary>
public abstract class OutboxDbContextBase : DbContext, IOutbox
{
    private readonly List<IDomainEvent> _pending = [];

    protected OutboxDbContextBase(DbContextOptions options) : base(options) { }

    /// <summary>The module's schema name, e.g. "people".</summary>
    public abstract string Schema { get; }

    public DbSet<OutboxMessage> Outbox => Set<OutboxMessage>();
    public DbSet<InboxRecord> Inbox => Set<InboxRecord>();

    public static JsonSerializerOptions JsonOptions { get; } = new(JsonSerializerDefaults.Web);

    void IOutbox.Add(IDomainEvent domainEvent) => _pending.Add(domainEvent);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<OutboxMessage>(e =>
        {
            e.ToTable(TableName("Outbox"));
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.DispatchedAt);
        });
        modelBuilder.Entity<InboxRecord>(e =>
        {
            e.ToTable(TableName("Inbox"));
            e.HasKey(x => new { x.EventId, x.Handler });
        });
    }

    /// <summary>
    /// Maps the module's merge records (FR-006a): what a merge of people changed, kept so it can be undone exactly.
    /// Only modules that change data on a merge call it.
    /// </summary>
    protected void MapMergeRecords(ModelBuilder modelBuilder) =>
        modelBuilder.Entity<MergeRecord>(e =>
        {
            e.ToTable(TableName("MergeRecord"));
            e.HasKey(x => x.Id);
            e.Property(x => x.Kind).HasMaxLength(64);
            e.HasIndex(x => new { x.From, x.To });
        });

    /// <summary>Table name, prefixed with the module's schema: every module shares one SQLite file.</summary>
    protected string TableName(string name) => $"{Schema}_{name}";

    /// <summary>The name of the payload property that carries where the change came from (T263); events ignore it.</summary>
    public const string OriginProperty = "$origin";

    /// <summary>The event as JSON, with where the change came from: the current origin, or the app itself outside a request.</summary>
    private static string PayloadOf(IDomainEvent e)
    {
        var node = JsonSerializer.SerializeToNode(e, e.GetType(), JsonOptions)!.AsObject();
        node[OriginProperty] = (OriginContext.Current ?? Origin.System).ToString();
        return node.ToJsonString(JsonOptions);
    }

    /// <summary>Where the change that raised the event in <paramref name="payload"/> came from; null for an event saved before origins were kept.</summary>
    public static Origin? OriginOf(string payload)
    {
        using var doc = JsonDocument.Parse(payload);
        return doc.RootElement.ValueKind == JsonValueKind.Object && doc.RootElement.TryGetProperty(OriginProperty, out var o)
            && Enum.TryParse<Origin>(o.GetString(), out var origin) ? origin : null;
    }

    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        foreach (var e in _pending)
        {
            Outbox.Add(new OutboxMessage
            {
                EventId = e.EventId,
                Type = e.GetType().AssemblyQualifiedName!,
                Payload = PayloadOf(e),
                OccurredAt = e.OccurredAt,
            });
        }

        _pending.Clear();
        return await base.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}

