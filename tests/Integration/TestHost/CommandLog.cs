using System.Collections.Concurrent;
using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace GameKnights.Tests.Integration;

/// <summary>Keeps every query EF Core reads with while <see cref="Recording"/> is on: its SQL and its values.</summary>
public sealed class CommandLog : DbCommandInterceptor
{
    private readonly ConcurrentQueue<Query> _queries = new();

    public sealed record Query(string Sql, IReadOnlyList<(string Name, object? Value)> Values);

    public bool Recording { get; set; }

    public IReadOnlyList<Query> Queries => [.. _queries];

    public void Clear() => _queries.Clear();

    /// <summary>How SQLite runs this query, a line for each part of its plan; both are written to the test's output.</summary>
    public static async Task<List<string>> PlanAsync(DbContext db, Query query, CancellationToken ct)
    {
        await db.Database.OpenConnectionAsync(ct);
        await using var command = db.Database.GetDbConnection().CreateCommand();
        command.CommandText = "EXPLAIN QUERY PLAN " + query.Sql;
        foreach (var (name, value) in query.Values)
        {
            var p = command.CreateParameter();
            (p.ParameterName, p.Value) = (name, value);
            command.Parameters.Add(p);
        }

        var lines = new List<string>();
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            lines.Add(reader.GetString(3));
        }

        TestContext.Current.TestOutputHelper!.WriteLine(query.Sql + "\n" + string.Join("\n", lines));
        return lines;
    }

    public override InterceptionResult<DbDataReader> ReaderExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result)
    {
        Keep(command);
        return result;
    }

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
    {
        Keep(command);
        return ValueTask.FromResult(result);
    }

    private void Keep(DbCommand command)
    {
        if (Recording)
        {
            _queries.Enqueue(new Query(command.CommandText, [.. command.Parameters.Cast<DbParameter>().Select(p => (p.ParameterName, p.Value))]));
        }
    }
}
