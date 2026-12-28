using GameKnights.Membership.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Api;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace GameKnights.Membership.Api;

/// <summary>
/// contracts/http-api.md: the club's name and theme, which every page's layout shows (docs/archive/design.md,
/// Layout and club theme). Anyone may read it; only system admins change the theme (FR-050, FR-051).
/// </summary>
public static class MembershipApi
{
    public sealed record ThemeBody(string Theme);

    public static IEndpointRouteBuilder MapMembershipApi(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api").DisableAntiforgery();

        api.MapGet("/club/look", async (IMembershipQueries membership, CancellationToken ct) =>
            Results.Ok(View(await membership.GetClubSettingsAsync(ct))));

        // The theme settings screen (T099, /admin/theme): every theme the club can choose; system admins only (T192).
        api.MapGet("/club/themes", async (IMembershipQueries membership, ICurrentMember current, CancellationToken ct) =>
        {
            if (await IsSystemAdminAsync(membership, current, ct) is { } refused)
            {
                return Http.From(ApiResult<ThemeSettingsView>.Fail(refused));
            }

            var look = View(await membership.GetClubSettingsAsync(ct));
            return Http.From(ApiResult<ThemeSettingsView>.Success(ClubThemes.Settings(look.ClubName, look.Theme)));
        });

        api.MapPut("/club/theme", async (ThemeBody body, IChangeClubSettings change, IMembershipQueries membership, ICurrentMember current, CancellationToken ct) =>
            await IsSystemAdminAsync(membership, current, ct) is { } refused
                ? Http.From(ApiResult<ClubLookView>.Fail(refused))
                : Http.From(await SetThemeAsync(change, current, body.Theme, ct)));

        // The public welcome (FR-001e, boards 23 and 23b): anyone may read it; organisers edit it in Club settings.
        // A visitor sees no nights, only the current night's date (T246), given when asked for.
        api.MapGet("/club/welcome", async (bool? includeCurrentNight, IMembershipQueries membership, IClubCurrentNight currentNight, CancellationToken ct) =>
            Results.Ok(await WelcomeAsync(await membership.GetClubSettingsAsync(ct), includeCurrentNight == true, currentNight, ct)));

        api.MapPut("/club/welcome", async (
            WelcomeContentInput body, bool? includeCurrentNight, IChangeClubSettings change, IMembershipQueries membership, ICurrentMember current, IClubCurrentNight currentNight, CancellationToken ct) =>
            Http.From(await SetWelcomeAsync(change, membership, current, currentNight, body, includeCurrentNight == true, ct)));

        // The club defaults (/club/defaults) are a screen in GameKnights.Api: they offer Selection's and Seating's options.
        return app;
    }

    /// <summary>The System admin area's check (FR-050): signed in, and a system admin.</summary>
    private static async Task<Refusal?> IsSystemAdminAsync(IMembershipQueries membership, ICurrentMember current, CancellationToken ct) =>
        await current.GetPersonIdAsync() is not { } me ? Refuse.Forbidden("sign-in-required", "Sign in as a system admin first.")
        : !await membership.IsSystemAdminAsync(me, ct) ? Refuse.Forbidden("not-system-admin", "Only system admins can change the club's theme.")
        : null;

    private static async Task<ApiResult<ClubLookView>> SetThemeAsync(IChangeClubSettings change, ICurrentMember current, string theme, CancellationToken ct)
    {
        if (await current.GetPersonIdAsync() is not { } me)
        {
            return ApiResult<ClubLookView>.Fail("sign-in-required", "Sign in as an organiser first.");
        }

        if (!Enum.TryParse<ClubThemeDto>(theme, ignoreCase: true, out var chosen) || !Enum.IsDefined(chosen))
        {
            return ApiResult<ClubLookView>.Fail("unknown-theme", $"There's no theme called \"{theme}\".");
        }

        // Every page must meet AA contrast (FR-033): a theme that fails its check is not offered.
        if (ClubThemes.All.FirstOrDefault(t => string.Equals(t.Theme, chosen.ToString(), StringComparison.OrdinalIgnoreCase)) is { Roles: { } roles }
            && ClubThemes.Check(roles).FirstOrDefault(c => !c.Passes) is { } failed)
        {
            return ApiResult<ClubLookView>.Fail("theme-contrast", $"That theme fails the contrast check: {failed.What} is {failed.Ratio}:1, and needs {failed.Needed}:1.");
        }

        var done = await change.ChangeAsync(new ClubSettingsChange(Theme: chosen), me, ct);
        return done.IsSuccess
            ? ApiResult<ClubLookView>.Success(View(done.Value!))
            : ApiResult<ClubLookView>.Fail(done.Refusal!);
    }

    private static async Task<ApiResult<WelcomeView>> SetWelcomeAsync(
        IChangeClubSettings change, IMembershipQueries membership, ICurrentMember current, IClubCurrentNight currentNight,
        WelcomeContentInput body, bool includeCurrentNight, CancellationToken ct)
    {
        if (await current.GetPersonIdAsync() is not { } me)
        {
            return ApiResult<WelcomeView>.Fail(Refuse.Forbidden("sign-in-required", "Sign in as an organiser first."));
        }

        if (await membership.GetRoleAsync(me, ct) != RoleDto.Organiser)
        {
            return ApiResult<WelcomeView>.Fail(Refuse.Forbidden("organisers-only", "Only organisers can change the welcome page."));
        }

        var links = body.Links ?? [];
        var done = await change.ChangeAsync(new ClubSettingsChange(WelcomeMarkdown: body.Markdown ?? "", WelcomeLinks: links, Cost: body.Cost, MapLink: body.MapLink), me, ct);
        return done.IsSuccess
            ? ApiResult<WelcomeView>.Success(await WelcomeAsync(done.Value!, includeCurrentNight, currentNight, ct))
            : ApiResult<WelcomeView>.Fail(done.Refusal!);
    }

    /// <summary>The public welcome from the club's settings; Home gives a visitor the same one.</summary>
    public static async Task<WelcomeView> WelcomeAsync(ClubSettingsDto s, bool includeCurrentNight, IClubCurrentNight currentNight, CancellationToken ct) => new(
        string.IsNullOrWhiteSpace(s.Name) ? "Game night" : s.Name, s.Venue, s.MeetingDay, s.StartTime, s.ClosingTime,
        string.IsNullOrWhiteSpace(s.WelcomeMarkdown) ? WelcomeContent.DefaultMarkdown : s.WelcomeMarkdown,
        s.WelcomeLinks ?? [], IsDefault: string.IsNullOrWhiteSpace(s.WelcomeMarkdown), Cost: s.Cost ?? "", MapLink: s.MapLink ?? "",
        CurrentNightDate: includeCurrentNight ? await currentNight.GetCurrentNightDateAsync(ct) : null);

    private static ClubLookView View(ClubSettingsDto s) => new(
        string.IsNullOrWhiteSpace(s.Name) ? "Game night" : s.Name,
        s.Theme.ToString().ToLowerInvariant(),
        Enum.GetNames<ClubThemeDto>().Select(n => n.ToLowerInvariant()).ToList());
}
