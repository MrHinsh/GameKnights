using GameKnights.Library.Contracts;
using GameKnights.SharedKernel;

namespace GameKnights.Library.Domain;

public enum CollectionSyncState
{
    /// <summary>Waiting for the BGG worker: new, asked for, or retrying after BGG said "try again".</summary>
    Queued,
    /// <summary>Read from BGG; read again a day later (the nightly sync).</summary>
    Synced,
    /// <summary>Kept failing: parked, shown to the member, tried again the next night. The last good read stays.</summary>
    Failed,
}

/// <summary>One game in a member's BGG collection: owned, on their want-to-play list, or both.</summary>
public sealed class CollectionEntry
{
    private CollectionEntry() { }

    public CollectionEntry(PersonId personId, int bggId, string name, bool owned, bool wantToPlay)
    {
        PersonId = personId;
        BggId = bggId;
        Name = name;
        Owned = owned;
        WantToPlay = wantToPlay;
    }

    public PersonId PersonId { get; private set; }
    public int BggId { get; private set; }
    public string Name { get; private set; } = "";
    public bool Owned { get; private set; }
    public bool WantToPlay { get; private set; }

    internal bool Set(string name, bool owned, bool wantToPlay)
    {
        var changed = Name != name || Owned != owned || WantToPlay != wantToPlay;
        Name = name;
        Owned = owned;
        WantToPlay = wantToPlay;
        return changed;
    }
}

/// <summary>What a merge changed in a member's collection.</summary>
public sealed record CollectionMerge(int Added, int Removed, int Changed);

/// <summary>
/// A member's BGG collection in the library, read by their BGG username (Person.BggUsername), and the state
/// of its sync. Only games owned or wanted are kept; a game removed on BGG leaves with the next read.
/// </summary>
public sealed class MemberCollection
{
    public const int MaxAttempts = 5;
    public static readonly TimeSpan SyncEvery = TimeSpan.FromDays(1);
    public static readonly TimeSpan FirstRetry = TimeSpan.FromMinutes(2);

    private MemberCollection() { }

    public PersonId PersonId { get; private set; }
    public string BggUsername { get; private set; } = "";
    public CollectionSyncState State { get; private set; }
    /// <summary>When the worker may run this sync next.</summary>
    public DateTimeOffset DueAt { get; private set; }
    public int Attempts { get; private set; }
    public DateTimeOffset? LastSyncedAt { get; private set; }
    public string? Problem { get; private set; }

    private readonly List<CollectionEntry> _entries = [];

    public IReadOnlyList<CollectionEntry> Entries => _entries;

    public static MemberCollection Start(PersonId person, string bggUsername, DateTimeOffset now) =>
        new() { PersonId = person, BggUsername = bggUsername.Trim(), State = CollectionSyncState.Queued, DueAt = now };

    /// <summary>A new username: the old one's games go at once, and the new one is read.</summary>
    public void ChangeUsername(string bggUsername, DateTimeOffset now)
    {
        if (!string.Equals(BggUsername, bggUsername.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            _entries.Clear();
            LastSyncedAt = null;
        }

        BggUsername = bggUsername.Trim();
        Queue(now);
    }

    /// <summary>Read again as soon as the worker is free.</summary>
    public void Queue(DateTimeOffset now)
    {
        State = CollectionSyncState.Queued;
        DueAt = now;
        Attempts = 0;
        Problem = null;
    }

    /// <summary>Due for the worker: queued and its time has come, or a day since the last good read (nightly).</summary>
    public bool IsDue(DateTimeOffset now) => DueAt <= now;

    /// <summary>
    /// Merge a fresh read from BGG: entries owned or wanted are kept (several rows for one game, as BGG lists
    /// each copy, become one), games no longer listed are removed, and the next read is a day away.
    /// </summary>
    public CollectionMerge Merge(IReadOnlyList<CollectionItem> items, DateTimeOffset now)
    {
        var fresh = items
            .Where(i => i.BggId > 0 && (i.Owned || i.WantToPlay))
            .GroupBy(i => i.BggId)
            .ToDictionary(g => g.Key, g => (Name: g.First().Name, Owned: g.Any(i => i.Owned), WantToPlay: g.Any(i => i.WantToPlay)));

        var removed = _entries.RemoveAll(e => !fresh.ContainsKey(e.BggId));
        var changed = 0;
        var added = 0;
        foreach (var (bggId, item) in fresh)
        {
            if (_entries.FirstOrDefault(e => e.BggId == bggId) is { } entry)
            {
                changed += entry.Set(item.Name, item.Owned, item.WantToPlay) ? 1 : 0;
            }
            else
            {
                _entries.Add(new CollectionEntry(PersonId, bggId, item.Name, item.Owned, item.WantToPlay));
                added++;
            }
        }

        State = CollectionSyncState.Synced;
        LastSyncedAt = now;
        DueAt = now + SyncEvery;
        Attempts = 0;
        Problem = null;
        return new CollectionMerge(added, removed, changed);
    }

    /// <summary>
    /// BGG did not answer, kept the request queued, or failed: try again with a growing wait; after
    /// <see cref="MaxAttempts"/> the sync is parked until the next night. The last good read stays.
    /// </summary>
    public void Fail(string problem, DateTimeOffset now)
    {
        Attempts++;
        Problem = problem;
        if (Attempts >= MaxAttempts)
        {
            State = CollectionSyncState.Failed;
            DueAt = now + SyncEvery;
            return;
        }

        State = CollectionSyncState.Queued;
        DueAt = now + FirstRetry * Math.Pow(2, Attempts - 1);
    }

    /// <summary>BGG knows no user by this name: parked, with a message the member can act on.</summary>
    public void UnknownUser(DateTimeOffset now)
    {
        _entries.Clear();
        State = CollectionSyncState.Failed;
        Problem = $"BoardGameGeek has no user called \"{BggUsername}\". Check your BGG username on My account.";
        DueAt = now + SyncEvery;
    }

    /// <summary>The collection as it stands, for a merge record (FR-006a): enough to put it back exactly.</summary>
    public CollectionSnapshot ToSnapshot() =>
        new(PersonId.Value, BggUsername, State.ToString(), DueAt, Attempts, LastSyncedAt, Problem,
            _entries.Select(e => new CollectionEntrySnapshot(e.BggId, e.Name, e.Owned, e.WantToPlay)).ToList());

    /// <summary>A collection as a snapshot kept it, for the given person (the account on a merge, or the original on an undo).</summary>
    public static MemberCollection FromSnapshot(CollectionSnapshot s, PersonId person)
    {
        var c = new MemberCollection
        {
            PersonId = person,
            BggUsername = s.BggUsername,
            State = Enum.TryParse<CollectionSyncState>(s.State, out var state) ? state : CollectionSyncState.Queued,
            DueAt = s.DueAt,
            Attempts = s.Attempts,
            LastSyncedAt = s.LastSyncedAt,
            Problem = s.Problem,
        };
        c._entries.AddRange(s.Entries.Select(e => new CollectionEntry(person, e.BggId, e.Name, e.Owned, e.WantToPlay)));
        return c;
    }

    public CollectionSyncDto ToDto() =>
        new(BggUsername, State.ToString(), LastSyncedAt, Problem, _entries.Count(e => e.Owned), _entries.Count(e => e.WantToPlay));
}

/// <summary>A member's collection as a merge record keeps it.</summary>
public sealed record CollectionSnapshot(
    Guid Person, string BggUsername, string State, DateTimeOffset DueAt, int Attempts, DateTimeOffset? LastSyncedAt, string? Problem,
    IReadOnlyList<CollectionEntrySnapshot> Entries);

public sealed record CollectionEntrySnapshot(int BggId, string Name, bool Owned, bool WantToPlay);
