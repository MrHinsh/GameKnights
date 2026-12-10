using GameKnights.Notifications.Contracts;
using GameKnights.SharedKernel;

namespace GameKnights.Api.Client;

/// <summary>Notifications (board 19): each notification by email and in the browser, and this browser's subscription.</summary>
public partial interface IClubApi
{
    /// <summary>Turn one notification on or off in the browser (on every browser the member turned notifications on in).</summary>
    Task<ApiResult<IReadOnlyList<ChannelSettingView>>> SetMyBrowserNotificationAsync(string kind, bool on, CancellationToken ct = default);
    /// <summary>The key a browser subscribes with, and how many of the member's browsers take notifications.</summary>
    Task<ApiResult<BrowserPushView>> GetMyBrowserPushAsync(CancellationToken ct = default);
    /// <summary>Save this browser's push subscription for the signed-in member.</summary>
    Task<ApiResult<BrowserPushView>> SubscribeMyBrowserAsync(PushSubscriptionChange subscription, CancellationToken ct = default);
    /// <summary>Forget a browser's push subscription.</summary>
    Task<ApiResult<BrowserPushView>> UnsubscribeMyBrowserAsync(string endpoint, CancellationToken ct = default);
}

public sealed partial class HttpClubApi
{
    public Task<ApiResult<IReadOnlyList<ChannelSettingView>>> SetMyBrowserNotificationAsync(string kind, bool on, CancellationToken ct = default) =>
        SendAsync<IReadOnlyList<ChannelSettingView>>(HttpMethod.Put, "api/me/notifications", new { kind, on, channel = "Browser" }, ct);

    public Task<ApiResult<BrowserPushView>> GetMyBrowserPushAsync(CancellationToken ct = default) =>
        SendAsync<BrowserPushView>(HttpMethod.Get, "api/me/notifications/browser", null, ct);

    public Task<ApiResult<BrowserPushView>> SubscribeMyBrowserAsync(PushSubscriptionChange subscription, CancellationToken ct = default) =>
        SendAsync<BrowserPushView>(HttpMethod.Post, "api/me/notifications/browser", subscription, ct);

    public Task<ApiResult<BrowserPushView>> UnsubscribeMyBrowserAsync(string endpoint, CancellationToken ct = default) =>
        SendAsync<BrowserPushView>(HttpMethod.Delete, $"api/me/notifications/browser?endpoint={Uri.EscapeDataString(endpoint)}", null, ct);
}
