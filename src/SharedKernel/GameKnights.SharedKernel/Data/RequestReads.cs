using System.Runtime.CompilerServices;

namespace GameKnights.SharedKernel.Data;

/// <summary>
/// The rows one API request has read, by query and by id, so the same request doesn't read them twice. Each repository
/// reads its own rows through it, and none sees another's. Any save, and the start and end of any turn, in any module and in
/// any scope the request opens, empties it. It holds nothing until <see cref="Begin"/>, which only an API request calls:
/// background work and the club import read straight from the database.
/// </summary>
public sealed class RequestReads
{
    /// <summary>The current request's, so a save made in a scope of its own empties it too.</summary>
    private static readonly AsyncLocal<RequestReads?> OfRequest = new();

    private readonly Lock _lock = new();
    private readonly Dictionary<(Type Owner, string Query, object? Id), object?> _rows = [];
    private bool _isOn;
    private int _timesEmptied;

    /// <summary>Holds what is read from now until the answer is disposed, at the end of the request.</summary>
    public IDisposable Begin()
    {
        _isOn = true;
        OfRequest.Value = this;
        return new Request(this);
    }

    /// <summary>Forgets every row the current request has read.</summary>
    internal static void EmptyCurrent() => OfRequest.Value?.Empty();

    /// <summary>What <paramref name="read"/> gives, read once for each query (the calling method) and id.</summary>
    public async Task<T> OnceAsync<T>(object owner, object? id, Func<Task<T>> read, [CallerMemberName] string query = "")
    {
        var key = (owner.GetType(), query, id);
        int emptied;
        lock (_lock)
        {
            if (_rows.TryGetValue(key, out var held))
            {
                return (T)held!;
            }

            emptied = _timesEmptied;
        }

        var row = await read().ConfigureAwait(false);
        Hold(emptied, [(key, row)]);
        return row;
    }

    /// <summary>
    /// What <paramref name="read"/> gives for each id, asking it only for the ids not held yet. An id with nothing stored is
    /// left out of the answer, and isn't asked for again.
    /// </summary>
    public async Task<IReadOnlyDictionary<TId, T>> ForEachAsync<TId, T>(
        object owner, IReadOnlyCollection<TId> ids, Func<IReadOnlyCollection<TId>, Task<IReadOnlyDictionary<TId, T>>> read, [CallerMemberName] string query = "")
        where TId : notnull
        where T : class
    {
        var found = new Dictionary<TId, T>();
        var missing = new List<TId>();
        int emptied;
        lock (_lock)
        {
            foreach (var id in ids.Distinct())
            {
                if (!_rows.TryGetValue((owner.GetType(), query, id), out var held))
                {
                    missing.Add(id);
                }
                else if (held is T row)
                {
                    found.Add(id, row);
                }
            }

            emptied = _timesEmptied;
        }

        if (missing.Count > 0)
        {
            var rows = await read(missing).ConfigureAwait(false);
            Hold(emptied, missing.Select(id => ((owner.GetType(), query, (object?)id), (object?)rows.GetValueOrDefault(id))));
            foreach (var (id, row) in rows)
            {
                found[id] = row;
            }
        }

        return found;
    }

    /// <summary>The rows of all the ids, asking <paramref name="read"/> only for the ids not held yet; <paramref name="idOf"/> says which id a row is for.</summary>
    public async Task<IReadOnlyList<TRow>> RowsAsync<TId, TRow>(
        object owner, IReadOnlyCollection<TId> ids, Func<IReadOnlyCollection<TId>, Task<List<TRow>>> read, Func<TRow, TId> idOf, [CallerMemberName] string query = "")
        where TId : notnull
    {
        var rows = await ForEachAsync(owner, ids,
            async missing => (IReadOnlyDictionary<TId, IReadOnlyList<TRow>>)(await read(missing).ConfigureAwait(false))
                .GroupBy(idOf).ToDictionary(g => g.Key, g => (IReadOnlyList<TRow>)g.ToList()), query).ConfigureAwait(false);
        return ids.Distinct().Where(rows.ContainsKey).SelectMany(id => rows[id]).ToList();
    }

    /// <summary>Keeps what was read, unless something was saved while it was being read.</summary>
    private void Hold(int emptied, IEnumerable<((Type, string, object?) Key, object? Row)> read)
    {
        lock (_lock)
        {
            if (!_isOn || emptied != _timesEmptied)
            {
                return;
            }

            foreach (var (key, row) in read)
            {
                _rows[key] = row;
            }
        }
    }

    private void Empty()
    {
        lock (_lock)
        {
            _rows.Clear();
            _timesEmptied++;
        }
    }

    private sealed class Request(RequestReads reads) : IDisposable
    {
        public void Dispose()
        {
            reads._isOn = false;
            reads.Empty();
            OfRequest.Value = null;
        }
    }
}
