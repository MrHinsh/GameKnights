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

        internal string? Refusal { get; private set; }

        /// <summary>Gives a refusal with this message in its place, as a server that got too busy would.</summary>
        public void Refuse(string title)
        {
            Refusal = title;
            Go.TrySetResult();
        }
    }

    /// <summary>Holds the next GET of this path.</summary>
    public Held Next(string path)
    {
        var held = new Held(path);
        _waiting.Enqueue(held);
        return held;
    }

    private readonly ConcurrentQueue<Held> _saves = new();

    /// <summary>
    /// Holds the next PUT to this path on its way in: <see cref="Held.WorkedOut"/> says it has been sent, and it is worked out only
    /// once delivered, on whatever has changed meanwhile.
    /// </summary>
    public Held NextSave(string path)
    {
        var held = new Held(path);
        _saves.Enqueue(held);
        return held;
    }

    /// <summary>How many times this path has been asked for with GET.</summary>
    public int Asked(string path) => _asked.GetValueOrDefault(path);

    private readonly ConcurrentQueue<(string Path, string Query)> _queries = new();

    /// <summary>How many times this path has been asked for with GET and this in its query.</summary>
    public int AskedWith(string path, string query) => _queries.Count(q => q.Path == path && q.Query.Contains(query, StringComparison.OrdinalIgnoreCase));

    /// <summary>How many times the API has been asked for anything with GET.</summary>
    public int AskedInAll => _asked.Where(a => a.Key.StartsWith("/api/", StringComparison.Ordinal)).Sum(a => a.Value);

    /// <summary>Each of the API's paths asked for with GET so far, and how many times.</summary>
    public IReadOnlyDictionary<string, int> AskedOfEach => _asked.Where(a => a.Key.StartsWith("/api/", StringComparison.Ordinal)).ToDictionary(a => a.Key, a => a.Value);

    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.Use(async (context, rest) =>
        {
            if (HttpMethods.IsGet(context.Request.Method))
            {
                _asked.AddOrUpdate(context.Request.Path.Value ?? "", 1, (_, n) => n + 1);
                _queries.Enqueue((context.Request.Path.Value ?? "", context.Request.QueryString.Value ?? ""));
                if (_refused.TryPeek(out var refused) && string.Equals(context.Request.Path.Value, refused.Path, StringComparison.Ordinal) && _refused.TryDequeue(out refused))
                {
                    context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
                    await context.Response.WriteAsJsonAsync(new { code = "not-now", title = refused.Title });
                    return;
                }
            }

            if (HttpMethods.IsPut(context.Request.Method) && _saves.TryPeek(out var save)
                && string.Equals(context.Request.Path.Value, save.Path, StringComparison.Ordinal) && _saves.TryDequeue(out save))
            {
                save.Worked.TrySetResult();
                await save.Go.Task.WaitAsync(TimeSpan.FromSeconds(30));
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
            if (held.Refusal is { } title)
            {
                context.Response.Clear();
                context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
                await context.Response.WriteAsJsonAsync(new { code = "not-now", title });
                return;
            }

            await body.WriteAsync(answer.ToArray());
        });
        next(app);
    };
}
