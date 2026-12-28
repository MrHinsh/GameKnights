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

    /// <summary>
    /// Runs a load, check and save as one change in its turn: it holds the database's write lock from its first read to its
    /// commit (SQLite: BEGIN IMMEDIATE, one writer for the whole file), so what it checks can't change before it is saved, and
    /// a second change waits, then reads what the first one saved. The change must load what it needs itself: anything read
    /// earlier may be out of date, so it is forgotten first. What was only added before (the dispatcher's inbox record) is kept
    /// and saved with the change. It writes through this context alone; other modules are only read, and what they answer
    /// during the turn is what is stored now too (<see cref="Set{TEntity}()"/>). A change that ends without saving what it had
    /// begun, such as one refused part of the way, has changed nothing: a later save in the same request doesn't write it.
    /// </summary>
    public async Task<T> InTurnAsync<T>(Func<Task<T>> change, CancellationToken cancellationToken)
    {
        if (Database.CurrentTransaction is not null)
        {
            return await change().ConfigureAwait(false);
        }

        var entries = ChangeTracker.Entries().ToList();
        if (entries.Any(e => e.State is EntityState.Modified or EntityState.Deleted))
        {
            throw new InvalidOperationException("Save earlier changes before taking a turn: they would be forgotten.");
        }

        var added = entries.Where(e => e.State == EntityState.Added).Select(e => e.Entity).ToList();
        var raised = _pending.ToList();

        // Through the execution strategy, which may run a busy file's change again: whole, from its first read.
        return await Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            var turn = await Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken).ConfigureAwait(false);
            await using (turn.ConfigureAwait(false))
            {
                StartAgainFrom(added, raised);
                RequestReads.EmptyCurrent();
                var before = CurrentTurn.Value;
                var mine = new Turn(this);
                CurrentTurn.Value = mine;
                try
                {
                    var result = await change().ConfigureAwait(false);
                    ForgetUnsaved(added, raised);
                    await turn.CommitAsync(cancellationToken).ConfigureAwait(false);
                    return result;
                }
                catch
                {
                    // Nothing of it was saved, so nothing of it is left for a later save.
                    StartAgainFrom(added, raised);
                    throw;
                }
                finally
                {
                    mine.IsOver = true;
                    CurrentTurn.Value = before;
                    // What was read during the turn may be untracked, or forgotten with a change that was refused.
                    RequestReads.EmptyCurrent();
                }
            }
        }).ConfigureAwait(false);
    }

    /// <summary>The turn being taken, whichever module's context took it; work it started that outlives it sees it is over.</summary>
    private static readonly AsyncLocal<Turn?> CurrentTurn = new();

    private sealed class Turn(OutboxDbContextBase holder)
    {
        public OutboxDbContextBase Holder { get; } = holder;
        public bool IsOver { get; set; }
    }

    /// <summary>True while another module's context holds the turn: this one is only read, and must answer with what is stored now.</summary>
    private bool IsReadInAnothersTurn => CurrentTurn.Value is { IsOver: false } turn && turn.Holder != this;

    private QueryTrackingBehavior? _usualTracking;

    /// <summary>
    /// The module's rows. While another module holds the turn they are read without tracking: a tracked row the request read
    /// earlier would be answered as it was then, not as it is stored. What this context already holds stays held, unchanged.
    /// </summary>
    public override DbSet<TEntity> Set<TEntity>()
    {
        if (IsReadInAnothersTurn)
        {
            _usualTracking ??= ChangeTracker.QueryTrackingBehavior;
            ChangeTracker.QueryTrackingBehavior = QueryTrackingBehavior.NoTracking;
        }
        else if (_usualTracking is { } usual)
        {
            ChangeTracker.QueryTrackingBehavior = usual;
            _usualTracking = null;
        }

        return base.Set<TEntity>();
    }

    /// <summary>
    /// The one row of a single-row table this context already holds, or null when it must be read. While another module holds
    /// the turn only a row not saved yet counts, as any other may be out of date.
    /// </summary>
    public TEntity? HeldRow<TEntity>() where TEntity : class
    {
        var held = Set<TEntity>().Local.FirstOrDefault();
        return held is null || !IsReadInAnothersTurn || Entry(held).State == EntityState.Added ? held : null;
    }

    /// <summary>Forgets every row this context loaded, and what the request read: none of them can be changed and saved any more.</summary>
    public void ForgetLoaded()
    {
        ChangeTracker.Clear();
        RequestReads.EmptyCurrent();
    }

    private void StartAgainFrom(IEnumerable<object> added, IEnumerable<IDomainEvent> raised)
    {
        ChangeTracker.Clear();
        AddRange(added);
        _pending.Clear();
        _pending.AddRange(raised);
    }

    /// <summary>Forgets what the change left unsaved, keeping what was there before it and still waits to be saved.</summary>
    private void ForgetUnsaved(List<object> added, List<IDomainEvent> raised)
    {
        var unsaved = ChangeTracker.Entries().Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted).ToList();
        var stillAdded = unsaved.Where(e => e.State == EntityState.Added && added.Contains(e.Entity)).Select(e => e.Entity).ToList();
        var stillRaised = _pending.Where(raised.Contains).ToList();
        if (unsaved.Count > stillAdded.Count || _pending.Count > stillRaised.Count)
        {
            StartAgainFrom(stillAdded, stillRaised);
        }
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
        var stored = -1;
        try
        {
            stored = await base.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return stored;
        }
        finally
        {
            // With nothing to store nothing is out of date; a save that failed may be answered by reading again.
            if (stored != 0)
            {
                RequestReads.EmptyCurrent();
            }
        }
    }
}

