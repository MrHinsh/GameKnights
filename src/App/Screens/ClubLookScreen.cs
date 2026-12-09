using BoardGameClub.App.Auth;
using BoardGameClub.Membership.Contracts;
using BoardGameClub.Web.Api;

namespace BoardGameClub.App.Screens;

/// <summary>
/// The club's name and theme, which every page's layout shows (docs/design.md, Layout and club
/// theme). Anyone may read it; only organisers change the theme.
/// </summary>
public sealed class ClubLookScreen(IMembershipQueries membership, IChangeClubSettings change, CurrentMember current)
{
    public async Task<ClubLookView> GetAsync(CancellationToken ct) => View(await membership.GetClubSettingsAsync(ct));

    public async Task<ApiResult<ClubLookView>> SetThemeAsync(string theme, CancellationToken ct)
    {
        if (await current.GetPersonIdAsync() is not { } me)
        {
            return ApiResult<ClubLookView>.Fail("sign-in-required", "Sign in as an organiser first.");
        }

        if (!Enum.TryParse<ClubThemeDto>(theme, ignoreCase: true, out var chosen) || !Enum.IsDefined(chosen))
        {
            return ApiResult<ClubLookView>.Fail("unknown-theme", $"There's no theme called \"{theme}\".");
        }

        var done = await change.ChangeAsync(new ClubSettingsChange(Theme: chosen), me, ct);
        return done.IsSuccess
            ? ApiResult<ClubLookView>.Success(View(done.Value!))
            : OpenLinkScreen.Fail<ClubLookView>(done.Refusal!);
    }

    private static ClubLookView View(ClubSettingsDto s) => new(
        string.IsNullOrWhiteSpace(s.Name) ? "Game night" : s.Name,
        s.Theme.ToString().ToLowerInvariant(),
        Enum.GetNames<ClubThemeDto>().Select(n => n.ToLowerInvariant()).ToList());
}
