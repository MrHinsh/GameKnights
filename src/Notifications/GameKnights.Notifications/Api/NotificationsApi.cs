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
    public sealed record ChannelBody(string Kind, bool On);

    public static IEndpointRouteBuilder MapNotificationsApi(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api").DisableAntiforgery();

        // /me/emails since 2026-12-10 (T218); /me/channels stays for clients built before.
        foreach (var path in new[] { "/me/emails", "/me/channels" })
        {
            api.MapGet(path, async (IChannelPreferences preferences, ICurrentMember current, CancellationToken ct) =>
                Http.From(await GetAsync(preferences, current, ct)));

            api.MapPut(path, async (ChannelBody body, IChannelPreferences preferences, ICurrentMember current, CancellationToken ct) =>
                Http.From(await SetAsync(preferences, current, body.Kind, body.On, ct)));
        }

        return app;
    }

    private static async Task<ApiResult<IReadOnlyList<ChannelSettingView>>> GetAsync(IChannelPreferences preferences, ICurrentMember current, CancellationToken ct) =>
        await current.GetPersonIdAsync() is { } me
            ? ApiResult<IReadOnlyList<ChannelSettingView>>.Success(View(await preferences.GetAsync(me, ct)))
            : SignIn();

    private static async Task<ApiResult<IReadOnlyList<ChannelSettingView>>> SetAsync(
        IChannelPreferences preferences, ICurrentMember current, string kind, bool on, CancellationToken ct)
    {
        if (await current.GetPersonIdAsync() is not { } me)
        {
            return SignIn();
        }

        var set = await preferences.SetAsync(me, kind, on, ct);
        return set.IsSuccess
            ? ApiResult<IReadOnlyList<ChannelSettingView>>.Success(View(set.Value!))
            : ApiResult<IReadOnlyList<ChannelSettingView>>.Fail(set.Refusal!);
    }

    private static List<ChannelSettingView> View(IReadOnlyList<ChannelSettingDto> s) => s.Select(x => new ChannelSettingView(x.Kind, x.Label, x.On)).ToList();

    private static ApiResult<IReadOnlyList<ChannelSettingView>> SignIn() =>
        ApiResult<IReadOnlyList<ChannelSettingView>>.Fail("sign-in-required", "Sign in to choose your emails.");
}
