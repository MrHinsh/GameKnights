namespace GameKnights.Screens;

/// <summary>
/// Keeps a page on its newest answer when it asks the same thing again before the last answer came (a live update beside the
/// viewer's own change): what was asked for later knows more, so an older answer that arrives after it is dropped.
/// </summary>
public sealed class NewestAnswer
{
    private int _asked;
    private int _shown;

    /// <summary>Take a number just before asking.</summary>
    public int Ask() => ++_asked;

    /// <summary>Whether to show the answer to that number: false when one asked for later already shows.</summary>
    public bool Take(int number)
    {
        if (number < _shown)
        {
            return false;
        }

        _shown = number;
        return true;
    }
}
