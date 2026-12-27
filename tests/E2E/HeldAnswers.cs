using System.Collections.Concurrent;
using GameKnights.Selection.Application;
using GameKnights.SharedKernel;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.Tests.E2E;

/// <summary>
/// Holds one of the API's answers on its way to a page: worked out when it was asked for, delivered when the test says, so an
/// answer can be made to arrive after a newer one.
/// </summary>
public sealed class HeldAnswers : IStartupFilter
{
    private readonly ConcurrentQueue<Held> _waiting = new();
    private readonly ConcurrentDictionary<string, int> _asked = new();

    private readonly ConcurrentQueue<(string Path, string Title)> _refused = new();

    /// <summary>Refuses the next GET of this path, once, with this message, as a busy or restarting server would.</summary>
    public void RefuseNext(string path, string title) => _refused.Enqueue((path, title));

    public sealed class Held(string path)
    {
        internal string Path { get; } = path;
        internal TaskCompletionSource Worked { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal TaskCompletionSource Go { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <summary>The answer is worked out, and held.</summary>
        public Task WorkedOut => Worked.Task.WaitAsync(TimeSpan.FromSeconds(30));

        /// <summary>Lets it through.</summary>
        public void Deliver() => Go.TrySetResult();
    }

    /// <summary>Holds the next GET of this path.</summary>
    public Held Next(string path)
    {
        var held = new Held(path);
        _waiting.Enqueue(held);
        return held;
    }

    /// <summary>
    /// Leaves the one page open on a night behind: tells it the night changed and holds the reading it makes for it, worked
    /// out before anything the test does next. A page reads its updates one at a time, so none it was already making can
    /// still bring that change (#115), and none after it comes until this one is delivered. No save of the page's own may be running.
    /// </summary>
    public async Task<Held> BehindAsync(IServiceProvider services, GameNightId night, CancellationToken ct)
    {
        var held = Next($"/api/nights/{night.Value}/democracy");
        await services.GetRequiredService<ILiveVotes>().RankedCountsChangedAsync(night, [], ct);
        await held.WorkedOut;
        return held;
    }

    /// <summary>How many times this path has been asked for with GET.</summary>
    public int Asked(string path) => _asked.GetValueOrDefault(path);

    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.Use(async (context, rest) =>
        {
            if (HttpMethods.IsGet(context.Request.Method))
            {
                _asked.AddOrUpdate(context.Request.Path.Value ?? "", 1, (_, n) => n + 1);
                if (_refused.TryPeek(out var refused) && string.Equals(context.Request.Path.Value, refused.Path, StringComparison.Ordinal) && _refused.TryDequeue(out refused))
                {
                    context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
                    await context.Response.WriteAsJsonAsync(new { code = "not-now", title = refused.Title });
                    return;
                }
            }

            if (!HttpMethods.IsGet(context.Request.Method) || !_waiting.TryPeek(out var held)
                || !string.Equals(context.Request.Path.Value, held.Path, StringComparison.Ordinal) || !_waiting.TryDequeue(out held))
            {
                await rest(context);
                return;
            }

            var body = context.Response.Body;
            using var answer = new MemoryStream();
            context.Response.Body = answer;
            await rest(context);
            held.Worked.TrySetResult();
            await held.Go.Task.WaitAsync(TimeSpan.FromSeconds(30));
            context.Response.Body = body;
            await body.WriteAsync(answer.ToArray());
        });
        next(app);
    };
}
