namespace GameKnights.Screens;

/// <summary>
/// Tells an open page when the next scheduled time of the phases it shows comes, so it reads them again at that moment (#113).
/// A phase opens and closes by its times alone: the message that says so follows up to a minute later, and none follows for a
/// phase an organiser reopened.
/// </summary>
public sealed class NextPhaseTime(TimeProvider clock, Action reached) : IDisposable
{
    /// <summary>A timer can't wait for weeks, so a far time is waited for in steps.</summary>
    private static readonly TimeSpan Longest = TimeSpan.FromDays(1);

    /// <summary>Just past the time, so what is read then has the phase already changed.</summary>
    private static readonly TimeSpan Past = TimeSpan.FromMilliseconds(100);

    private readonly Lock _turn = new();
    private ITimer? _timer;
    private DateTimeOffset? _next;
    private bool _closed;

    /// <summary>
    /// Waits for the first of these times after they were asked for, in place of the one waited for before. One that came while the
    /// answer was on its way counts too: the page may show the phase as it was before.
    /// </summary>
    public void Watch(IEnumerable<DateTimeOffset?> times, DateTimeOffset asked)
    {
        lock (_turn)
        {
            var now = clock.GetUtcNow();
            _next = times.Where(t => t > asked).Min();
            Wait(now);
        }
    }

    private void Wait(DateTimeOffset now)
    {
        if (_closed)
        {
            return;
        }

        var due = _next is not { } next ? Timeout.InfiniteTimeSpan
            : next <= now ? Past
            : next - now + Past is var left && left < Longest ? left : Longest;
        _timer ??= clock.CreateTimer(_ => Tick(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        _timer.Change(due, Timeout.InfiniteTimeSpan);
    }

    private void Tick()
    {
        lock (_turn)
        {
            var now = clock.GetUtcNow();
            if (_closed || _next is not { } next)
            {
                return;
            }

            if (now < next)
            {
                Wait(now);
                return;
            }

            _next = null;
        }

        reached();
    }

    public void Dispose()
    {
        lock (_turn)
        {
            _closed = true;
            _timer?.Dispose();
        }
    }
}
