using System.Globalization;
using GameKnights.Api.Client.Screens;
using GameKnights.SharedKernel;

namespace GameKnights.Api.Client;

/// <summary>The audit trail (FR-031, organisers only).</summary>
public partial interface IClubApi
{
    /// <summary>Who did what, when and through which channel, newest first, filtered and paged.</summary>
    Task<ApiResult<AuditView>> GetAuditLogAsync(AuditQuery query, CancellationToken ct = default);
}

public sealed partial class HttpClubApi
{
    public Task<ApiResult<AuditView>> GetAuditLogAsync(AuditQuery query, CancellationToken ct = default)
    {
        var parts = new List<string>();
        if (query.Page is { } page)
        {
            parts.Add($"page={page.ToString(CultureInfo.InvariantCulture)}");
        }

        if (query.PageSize is { } size)
        {
            parts.Add($"pageSize={size.ToString(CultureInfo.InvariantCulture)}");
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            parts.Add($"search={Uri.EscapeDataString(query.Search)}");
        }

        if (!string.IsNullOrWhiteSpace(query.Filter))
        {
            parts.Add($"filter={Uri.EscapeDataString(query.Filter)}");
        }
        if (query.NightId is { } night)
        {
            parts.Add($"night={night}");
        }

        if (query.PersonId is { } person)
        {
            parts.Add($"person={person}");
        }

        if (!string.IsNullOrWhiteSpace(query.Kind))
        {
            parts.Add($"kind={Uri.EscapeDataString(query.Kind)}");
        }

        if (query.From is { } from)
        {
            parts.Add($"from={from.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}");
        }

        if (query.To is { } to)
        {
            parts.Add($"to={to.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}");
        }

        if (query.Expand)
        {
            parts.Add("expand=true");
        }

        if (query.IncludeChoices)
        {
            parts.Add("includeChoices=true");
        }

        return SendAsync<AuditView>(HttpMethod.Get, "api/audit?" + string.Join("&", parts), null, ct);
    }
}
