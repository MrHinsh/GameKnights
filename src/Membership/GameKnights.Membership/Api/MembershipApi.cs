using GameKnights.Membership.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Api;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace GameKnights.Membership.Api;

/// <summary>
/// contracts/http-api.md: the club's name and theme, which every page's layout shows (docs/design.md,
/// Layout and club theme). Anyone may read it; only organisers change the theme.
/// </summary>
public static class MembershipApi
{
    public sealed record ThemeBody(string Theme);

    public static IEndpointRouteBuilder MapMembershipApi(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api").DisableAntiforgery();

        api.MapGet("/club/look", async (IMembershipQueries membership, CancellationToken ct) =>
            Results.Ok(View(await membership.GetClubSettingsAsync(ct))));

        api.MapPut("/club/theme", async (ThemeBody body, IChangeClubSettings change, ICurrentMember current, CancellationToken ct) =>
            Http.From(await SetThemeAsync(change, current, body.Theme, ct)));

        // The club defaults every new night starts from (FR-008); organisers only.
        api.MapGet("/club/defaults", async (IMembershipQueries membership, ICurrentMember current, CancellationToken ct) =>
            Http.From(await IsOrganiserAsync(membership, current, ct) is { } refused
                ? ApiResult<ClubDefaultsView>.Fail(refused)
                : ApiResult<ClubDefaultsView>.Success(Defaults(await membership.GetClubSettingsAsync(ct)))));

        api.MapPut("/club/defaults", async (ClubDefaultsView body, IChangeClubSettings change, ICurrentMember current, CancellationToken ct) =>
        {
            if (await current.GetPersonIdAsync() is not { } me)
            {
                return Http.From(ApiResult<ClubDefaultsView>.Fail("sign-in-required", "Sign in as an organiser first."));
            }

            var done = await change.ChangeAsync(new ClubSettingsChange(
                Name: body.ClubName, Venue: body.Venue, MeetingDay: body.MeetingDay, StartTime: body.StartTime, ClosingTime: body.ClosingTime,
                Tables: body.Tables, Capacity: body.Capacity ?? 0, PhaseSchedule: body.PhaseSchedule ?? ""), me, ct);
            return Http.From(done.IsSuccess ? ApiResult<ClubDefaultsView>.Success(Defaults(done.Value!)) : ApiResult<ClubDefaultsView>.Fail(done.Refusal!));
        });

        return app;
    }

    private static async Task<Refusal?> IsOrganiserAsync(IMembershipQueries membership, ICurrentMember current, CancellationToken ct) =>
        await current.GetPersonIdAsync() is not { } me ? Refuse.Forbidden("sign-in-required", "Sign in as an organiser first.")
        : await membership.GetRoleAsync(me, ct) != RoleDto.Organiser ? Refuse.Forbidden("organisers-only", "Only organisers can change the club's defaults.")
        : null;

    private static ClubDefaultsView Defaults(ClubSettingsDto s) =>
        new(s.Name, s.Venue, s.MeetingDay, s.StartTime, s.ClosingTime, s.Tables, s.Capacity, s.PhaseSchedule);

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

        var done = await change.ChangeAsync(new ClubSettingsChange(Theme: chosen), me, ct);
        return done.IsSuccess
            ? ApiResult<ClubLookView>.Success(View(done.Value!))
            : ApiResult<ClubLookView>.Fail(done.Refusal!);
    }

    private static ClubLookView View(ClubSettingsDto s) => new(
        string.IsNullOrWhiteSpace(s.Name) ? "Game night" : s.Name,
        s.Theme.ToString().ToLowerInvariant(),
        Enum.GetNames<ClubThemeDto>().Select(n => n.ToLowerInvariant()).ToList());
}
