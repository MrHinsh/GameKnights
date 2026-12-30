namespace GameKnights.Screens;

/// <summary>
/// Keeps a page on its newest answer when it asks the same thing again before the last answer came (a live update beside the
/// viewer's own change): what was asked for later knows more, so an older answer that arrives after it is dropped.
/// </summary>
public sealed class NewestAnswer
{
    private int _asked;
    private int _shown;
    private int _failed;
    private bool _read;

    /// <summary>Take a number just before asking.</summary>
    public int Ask() => ++_asked;

    /// <summary>
    /// Whether to show the answer to that number: false when one asked for later already shows. Until something has been read, a
    /// failure (<paramref name="read"/> false) shows why, and an earlier answer still on its way takes its place when it comes:
    /// otherwise a page would be left with nothing on it but the failure.
    /// </summary>
    public bool Take(int number, bool read = true)
    {
        if (number < _shown)
        {
            return false;
        }

        if (!read && !_read)
        {
            _failed = Math.Max(_failed, number);
            return true;
        }

        _shown = Math.Max(number, _failed);
        _read |= read;
        return true;
    }

    /// <summary>Something asked for has not been answered yet.</summary>
    public bool Waiting => _shown < _asked;

    private bool _updating;
    private bool _again;

    /// <summary>
    /// Reads again for a live update, one read at a time: updates that come while it runs are read together, once, after it.
    /// Every page open on a night hears every update at once, so a read each for several updates together, all but the last
    /// thrown away, would keep the server from answering anyone.
    /// </summary>
    public async Task UpdateAsync(Func<Task> read)
    {
        _again = true;
        if (_updating)
        {
            return;
        }

        _updating = true;
        try
        {
            while (_again)
            {
                _again = false;
                await read();
            }
        }
        finally
        {
            _updating = false;
        }
    }
}
