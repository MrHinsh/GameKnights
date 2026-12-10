using GameKnights.Api.Client.Screens;
using GameKnights.SharedKernel;

namespace GameKnights.Api.Client;

/// <summary>The System admins page (FR-054a, T227; system admins only): who they are, add one, remove one (never the last).</summary>
public partial interface IClubApi
{
    Task<ApiResult<SystemAdminsView>> GetSystemAdminsAsync(CancellationToken ct = default);

    Task<ApiResult<SystemAdminsView>> AddSystemAdminAsync(Guid personId, CancellationToken ct = default);

    /// <summary>Refused when they are the last system admin.</summary>
    Task<ApiResult<SystemAdminsView>> RemoveSystemAdminAsync(Guid personId, CancellationToken ct = default);
}

public sealed partial class HttpClubApi
{
    public Task<ApiResult<SystemAdminsView>> GetSystemAdminsAsync(CancellationToken ct = default) =>
        SendAsync<SystemAdminsView>(HttpMethod.Get, "api/admin/system-admins", null, ct);

    public Task<ApiResult<SystemAdminsView>> AddSystemAdminAsync(Guid personId, CancellationToken ct = default) =>
        SendAsync<SystemAdminsView>(HttpMethod.Put, $"api/admin/system-admins/{personId}", null, ct);

    public Task<ApiResult<SystemAdminsView>> RemoveSystemAdminAsync(Guid personId, CancellationToken ct = default) =>
        SendAsync<SystemAdminsView>(HttpMethod.Delete, $"api/admin/system-admins/{personId}", null, ct);
}
