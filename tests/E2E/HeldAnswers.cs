using System.Collections.Concurrent;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;

namespace GameKnights.Tests.E2E;

/// <summary>
/// Holds one of the API's answers on its way to a page: worked out when it was asked for, delivered when the test says, so an
/// answer can be made to arrive after a newer one.
/// </summary>
public sealed class HeldAnswers : IStartupFilter
{
    private readonly ConcurrentQueue<Held> _waiting = new();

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

    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.Use(async (context, rest) =>
        {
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
