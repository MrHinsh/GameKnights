using GameKnights.Api.Client.Screens;
using GameKnights.Notifications.Contracts;
using GameKnights.SharedKernel;

namespace GameKnights.Api.Client;

/// <summary>
/// The club's own mail account (SMTP), set up by an organiser in the app; off until it is. The password
/// is write-only: it is stored encrypted and never read back.
/// </summary>
public partial interface IClubApi
{
    Task<ApiResult<EmailSetupView>> GetEmailSetupAsync(CancellationToken ct = default);
    /// <summary>Password null keeps the stored one; empty removes it.</summary>
    Task<ApiResult<EmailSetupView>> SaveEmailSetupAsync(EmailSetupChange change, CancellationToken ct = default);
    /// <summary>Send a test email to the signed-in organiser's own address.</summary>
    Task<ApiResult<EmailTestView>> SendTestEmailAsync(CancellationToken ct = default);
}

public sealed partial class HttpClubApi
{
    public Task<ApiResult<EmailSetupView>> GetEmailSetupAsync(CancellationToken ct = default) =>
        SendAsync<EmailSetupView>(HttpMethod.Get, "api/club/email", null, ct);

    public Task<ApiResult<EmailSetupView>> SaveEmailSetupAsync(EmailSetupChange change, CancellationToken ct = default) =>
        SendAsync<EmailSetupView>(HttpMethod.Put, "api/club/email", change, ct);

    public Task<ApiResult<EmailTestView>> SendTestEmailAsync(CancellationToken ct = default) =>
        SendAsync<EmailTestView>(HttpMethod.Post, "api/club/email/test", null, ct);
}
