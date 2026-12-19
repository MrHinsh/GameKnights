using GameKnights.SharedKernel;

namespace GameKnights.Api.Client.Screens;

/// <summary>
/// One page of a long list (FR-101-6): the rows, how many match the search and filter, the 1-based page and its size.
/// </summary>
public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize);

/// <summary>
/// The paging rules every list operation shares (FR-101-6): a page is 25 or 50 rows, pages count from 1, and a page
/// past the end gives the last page. No paging asked for means the whole list, as the operation answered before.
/// Shared by the API's screens, the client, the MCP tools and the pages' compact list; each capability still runs the
/// search and filter over its own rows.
/// </summary>
public static class Paging
{
    public const int DefaultPageSize = 25;
    public const int LargePageSize = 50;

    /// <summary>The query string for a list's search, filter, page and pageSize: only those given, "" for none.</summary>
    public static string Query(string? search, string? filter, int? page, int? pageSize, params (string Name, string? Value)[] more)
    {
        var parts = new List<string>();
        void Add(string name, string? value)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                parts.Add($"{name}={Uri.EscapeDataString(value)}");
            }
        }

        Add("search", search);
        Add("filter", filter);
        Add("page", page?.ToString(System.Globalization.CultureInfo.InvariantCulture));
        Add("pageSize", pageSize?.ToString(System.Globalization.CultureInfo.InvariantCulture));
        foreach (var (name, value) in more)
        {
            Add(name, value);
        }

        return parts.Count == 0 ? "" : "?" + string.Join("&", parts);
    }

    /// <summary>Whether a requested page size is allowed; anything other than 25 or 50 is refused (400).</summary>
    public static bool IsAllowedPageSize(int pageSize) => pageSize is DefaultPageSize or LargePageSize;

    /// <summary>The page to show: at least 1, at most the last page (page 1 when nothing matches).</summary>
    public static int Clamp(int page, int total, int pageSize)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pageSize);
        var last = Math.Max(1, (total + pageSize - 1) / pageSize);
        return Math.Clamp(page, 1, last);
    }

    /// <summary>
    /// The page of <paramref name="rows"/> (already searched, filtered and ordered); null page and size give every
    /// row as one page, so a caller that asks for no paging gets today's answer. A size other than 25 or 50 is a refusal.
    /// </summary>
    public static Result<PagedResult<T>> Page<T>(IReadOnlyList<T> rows, int? page, int? pageSize)
    {
        if (page is null && pageSize is null)
        {
            return Result<PagedResult<T>>.Ok(new PagedResult<T>(rows, rows.Count, 1, rows.Count));
        }

        var size = pageSize ?? DefaultPageSize;
        if (!IsAllowedPageSize(size))
        {
            return Refuse.Invalid("page-size", $"A page is {DefaultPageSize} or {LargePageSize} rows.");
        }

        var at = Clamp(page ?? 1, rows.Count, size);
        return Result<PagedResult<T>>.Ok(new PagedResult<T>(rows.Skip((at - 1) * size).Take(size).ToList(), rows.Count, at, size));
    }
}
