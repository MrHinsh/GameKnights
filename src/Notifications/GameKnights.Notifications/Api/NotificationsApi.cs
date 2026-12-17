using GameKnights.Notifications.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Api;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace GameKnights.Notifications.Api;

/// <summary>contracts/http-api.md: the signed-in member's email settings (FR-028).</summary>
public static class NotificationsApi
{
    public sealed record ChannelBody(string Kind, bool On, string? Channel = null);

    public static IEndpointRouteBuilder MapNotificationsApi(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api").DisableAntiforgery();

        // /me/notifications since 2026-12-10 (board 19, T244); /me/emails and /me/channels stay for clients built before.
        foreach (var path in new[] { "/me/notifications", "/me/emails", "/me/channels" })
        {
            api.MapGet(path, async (IChannelPreferences preferences, ICurrentMember current, CancellationToken ct) =>
                Http.From(await GetAsync(preferences, current, ct)));

            api.MapPut(path, async (ChannelBody body, IChannelPreferences preferences, ICurrentMember current, CancellationToken ct) =>
                Http.From(await SetAsync(preferences, current, body.Kind, body.On, body.Channel, ct)));
        }

        // This browser's push subscription (board 19's banner).
        api.MapGet("/me/notifications/browser", async (IBrowserPush push, ICurrentMember current, CancellationToken ct) =>
            Http.From(await current.GetPersonIdAsync() is { } me ? ApiResult<BrowserPushView>.Success(View(await push.GetAsync(me, ct))) : SignInPush()));

        api.MapPost("/me/notifications/browser", async (PushSubscriptionChange body, IBrowserPush push, ICurrentMember current, CancellationToken ct) =>
            Http.From(await current.GetPersonIdAsync() is { } me ? Push(await push.SubscribeAsync(me, body.Endpoint, body.P256dh, body.Auth, ct)) : SignInPush()));

        api.MapDelete("/me/notifications/browser", async (string endpoint, IBrowserPush push, ICurrentMember current, CancellationToken ct) =>
            Http.From(await current.GetPersonIdAsync() is { } me ? Push(await push.UnsubscribeAsync(me, endpoint, ct)) : SignInPush()));

        return app;
    }

    private static BrowserPushView View(BrowserPushDto d) => new(d.PublicKey, d.Browsers);

    private static ApiResult<BrowserPushView> Push(Result<BrowserPushDto> r) =>
        r.IsSuccess ? ApiResult<BrowserPushView>.Success(View(r.Value!)) : ApiResult<BrowserPushView>.Fail(r.Refusal!);

    private static ApiResult<BrowserPushView> SignInPush() =>
        ApiResult<BrowserPushView>.Fail("sign-in-required", "Sign in to turn on browser notifications.");

    private static async Task<ApiResult<IReadOnlyList<ChannelSettingView>>> GetAsync(IChannelPreferences preferences, ICurrentMember current, CancellationToken ct) =>
        await current.GetPersonIdAsync() is { } me
            ? ApiResult<IReadOnlyList<ChannelSettingView>>.Success(View(await preferences.GetAsync(me, ct)))
            : SignIn();

    private static async Task<ApiResult<IReadOnlyList<ChannelSettingView>>> SetAsync(
        IChannelPreferences preferences, ICurrentMember current, string kind, bool on, string? channel, CancellationToken ct)
    {
        if (await current.GetPersonIdAsync() is not { } me)
        {
            return SignIn();
        }

        var set = string.Equals(channel, "Browser", StringComparison.OrdinalIgnoreCase)
            ? await preferences.SetBrowserAsync(me, kind, on, ct)
            : await preferences.SetAsync(me, kind, on, ct);
        return set.IsSuccess
            ? ApiResult<IReadOnlyList<ChannelSettingView>>.Success(View(set.Value!))
            : ApiResult<IReadOnlyList<ChannelSettingView>>.Fail(set.Refusal!);
    }

    private static List<ChannelSettingView> View(IReadOnlyList<ChannelSettingDto> s) => s.Select(x => new ChannelSettingView(x.Kind, x.Label, x.On, x.Browser, x.When, x.Help)).ToList();

    private static ApiResult<IReadOnlyList<ChannelSettingView>> SignIn() =>
        ApiResult<IReadOnlyList<ChannelSettingView>>.Fail("sign-in-required", "Sign in to choose your emails.");
}
