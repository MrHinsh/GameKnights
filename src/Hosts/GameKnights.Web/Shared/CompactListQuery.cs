namespace GameKnights.Web.Shared;

/// <summary>What a compact list asks its page's Load for: the search text, the chosen filter, a 1-based page and its size (25 or 50).</summary>
public sealed record CompactListQuery(string Search, string Filter, int Page, int PageSize);

/// <summary>One filter chip on a compact list: the value sent to Load and the words on the chip.</summary>
public sealed record CompactListFilter(string Value, string Label);
