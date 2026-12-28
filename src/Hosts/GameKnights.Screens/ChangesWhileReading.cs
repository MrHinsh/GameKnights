namespace GameKnights.Screens;

/// <summary>
/// Keeps the changes a page hears of while it is reading: the answer on its way may be from before them, so each is put into it
/// when it comes. A change older than the answer is left out by the one who puts it in.
/// </summary>
public sealed class ChangesWhileReading<TChange>(NewestAnswer reads)
{
    private readonly List<TChange> _kept = [];

    /// <summary>Something changed.</summary>
    public void Heard(TChange change)
    {
        if (reads.Waiting)
        {
            _kept.Add(change);
        }
    }

    /// <summary>All of it is to be read again: what is read from now on has every change heard before this.</summary>
    public void Forget() => _kept.Clear();

    /// <summary>What was just read, with each change heard meanwhile; <paramref name="put"/> answers null for one it has no place for.</summary>
    public T Into<T>(T read, Func<T, TChange, T?> put) where T : class
    {
        foreach (var change in _kept)
        {
            read = put(read, change) ?? read;
        }

        if (!reads.Waiting)
        {
            _kept.Clear();
        }

        return read;
    }
}
