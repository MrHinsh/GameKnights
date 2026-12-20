namespace GameKnights.Api.Client.Screens;

/// <summary>
/// One page of a long list (FR-101-6) as the client and the pages' compact list see it: the rows, how many match the
/// search and filter, the 1-based page and its size. The paging rules are SharedKernel's <c>Paging</c>.
/// </summary>
public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize);