using BoardGameClub.App.Auth;
using BoardGameClub.Notifications.Contracts;
using BoardGameClub.Web.Api;

namespace BoardGameClub.App.Screens;

/// <summary>The signed-in member's email settings (FR-028).</summary>
public sealed class ChannelsScreen(IChannelPreferences preferences, CurrentMember current)
{
    public async Task<ApiResult<IReadOnlyList<ChannelSettingView>>> GetAsync(CancellationToken ct) =>
        await current.GetPersonIdAsync() is { } me
            ? ApiResult<IReadOnlyList<ChannelSettingView>>.Success(View(await preferences.GetAsync(me, ct)))
            : SignIn();

    public async Task<ApiResult<IReadOnlyList<ChannelSettingView>>> SetAsync(string kind, bool on, CancellationToken ct)
    {
        if (await current.GetPersonIdAsync() is not { } me)
        {
            return SignIn();
        }

        var set = await preferences.SetAsync(me, kind, on, ct);
        return set.IsSuccess
            ? ApiResult<IReadOnlyList<ChannelSettingView>>.Success(View(set.Value!))
            : OpenLinkScreen.Fail<IReadOnlyList<ChannelSettingView>>(set.Refusal!);
    }

    private static List<ChannelSettingView> View(IReadOnlyList<ChannelSettingDto> s) => s.Select(x => new ChannelSettingView(x.Kind, x.Label, x.On)).ToList();

    private static ApiResult<IReadOnlyList<ChannelSettingView>> SignIn() =>
        ApiResult<IReadOnlyList<ChannelSettingView>>.Fail("sign-in-required", "Sign in to choose your emails.");
}
