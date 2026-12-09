using GameKnights.Seating.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Options;

namespace GameKnights.Seating.Allocators.Manual;

/// <summary>Manual's settings. It has none: the organiser seats everyone by hand.</summary>
public sealed record ManualSettings;

/// <summary>
/// The organiser seats people by hand. Each game that runs gets a table with its host at it; a host
/// sits at their own table, a person holds at most one seat, and no table exceeds its maximum.
/// </summary>
public sealed class ManualAllocator : IAllocator
{
    public string Name => "Manual";

    public OptionDescription Description { get; } = new(
        "By hand",
        "Each game that runs gets a table with its host; the organiser seats, moves and unseats people by hand.",
        []);

    public Type SettingsType => typeof(ManualSettings);

    /// <summary>
    /// One table per game that runs, in order. Seats at a table whose game and host still run are
    /// kept; everyone else returns to the unseated list.
    /// </summary>
    public IReadOnlyList<TableDto> LayOut(IReadOnlyList<TableGameDto> games, IReadOnlyList<TableDto> draft)
    {
        var tables = new List<TableDto>();
        var hosts = games.Select(g => g.Host).ToHashSet();
        for (var i = 0; i < games.Count; i++)
        {
            var g = games[i];
            var kept = draft.FirstOrDefault(t => t.GameId == g.GameId && t.Host == g.Host);
            var seats = new List<PersonId> { g.Host };
            if (kept is not null)
            {
                seats.AddRange(kept.Seats.Where(p => p != g.Host && !hosts.Contains(p)));
            }

            tables.Add(new TableDto(i + 1, g.GameId, g.Host, g.MinPlayers, g.MaxPlayers, seats.Take(Math.Max(g.MaxPlayers, 1)).ToList()));
        }

        return tables;
    }

    /// <summary>Seat a person at a table, moving them if they already sit elsewhere.</summary>
    public Result<IReadOnlyList<TableDto>> Seat(IReadOnlyList<TableDto> draft, PersonId person, int tableNo)
    {
        var table = draft.FirstOrDefault(t => t.TableNo == tableNo);
        if (table is null)
        {
            return Refuse.NotFound("table-not-found", $"There is no table {tableNo}.");
        }

        var current = TableOf(draft, person);
        if (current == table)
        {
            return Result<IReadOnlyList<TableDto>>.Ok(draft);
        }

        if (current is not null && current.Host == person)
        {
            return HostStays;
        }

        if (table.Seats.Count >= table.MaxPlayers)
        {
            return Refuse.Conflict("table-full", $"Table {tableNo} is full ({table.MaxPlayers} players).");
        }

        return Result<IReadOnlyList<TableDto>>.Ok(draft.Select(t =>
            t == table ? t with { Seats = [.. t.Seats, person] }
            : t == current ? t with { Seats = t.Seats.Where(p => p != person).ToList() }
            : t).ToList());
    }

    public Result<IReadOnlyList<TableDto>> Unseat(IReadOnlyList<TableDto> draft, PersonId person)
    {
        var current = TableOf(draft, person);
        if (current is null)
        {
            return Result<IReadOnlyList<TableDto>>.Ok(draft);
        }

        if (current.Host == person)
        {
            return HostStays;
        }

        return Result<IReadOnlyList<TableDto>>.Ok(draft.Select(t => t == current ? t with { Seats = t.Seats.Where(p => p != person).ToList() } : t).ToList());
    }

    /// <summary>Organiser override: change a table's host and player limits (FR-027).</summary>
    public Result<IReadOnlyList<TableDto>> OverrideTable(IReadOnlyList<TableDto> draft, int tableNo, PersonId host, int minPlayers, int maxPlayers)
    {
        var table = draft.FirstOrDefault(t => t.TableNo == tableNo);
        if (table is null)
        {
            return Refuse.NotFound("table-not-found", $"There is no table {tableNo}.");
        }

        if (minPlayers < 1 || maxPlayers < minPlayers)
        {
            return Refuse.Invalid("players-invalid", "Minimum players must be at least 1 and no more than the maximum.");
        }

        if (draft.Any(t => t != table && t.Host == host))
        {
            return Refuse.Conflict("host-stays", "That person already hosts another table.");
        }

        var current = TableOf(draft, host);
        var seatedAfter = table.Seats.Count + (current == table ? 0 : 1);
        if (seatedAfter > maxPlayers)
        {
            return Refuse.Conflict("too-many-seated", $"Table {tableNo} already has {table.Seats.Count} seated; move someone first.");
        }

        return Result<IReadOnlyList<TableDto>>.Ok(draft.Select(t =>
            t == table ? t with { Host = host, MinPlayers = minPlayers, MaxPlayers = maxPlayers, Seats = current == table ? t.Seats : [.. t.Seats, host] }
            : t == current ? t with { Seats = t.Seats.Where(p => p != host).ToList() }
            : t).ToList());
    }

    private static TableDto? TableOf(IReadOnlyList<TableDto> draft, PersonId person) => draft.FirstOrDefault(t => t.Seats.Contains(person));

    private static Refusal HostStays => Refuse.Conflict("host-stays", "A host sits at their own table. Change the table's host first.");
}
