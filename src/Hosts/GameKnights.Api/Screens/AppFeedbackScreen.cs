using GameKnights.Api.Auth;
using GameKnights.Membership.Contracts;
using GameKnights.People.Contracts;
using GameKnights.SharedKernel;

namespace GameKnights.Api.Screens;

/// <summary>
/// Feedback about the app (#113, User Story 3): anyone the app knows (signed in, or the name the club-link cookie
/// remembers) can give it; only system administrators read it. The server adds who and when.
/// </summary>
public sealed class AppFeedbackScreen(NightViewer viewer, IGiveAppFeedback give, IAppFeedbackQueries feedback, CurrentMember current, IMembershipQueries membership)
{
    public async Task<ApiResult<bool>> GiveAsync(AppFeedbackRequest request, CancellationToken ct)
    {
        if (await viewer.CallerAsync(ct) is not { } me)
        {
            return ApiResult<bool>.Fail(NightViewer.SignInOrNameRequired, "Give your name through the club link, or sign in, to send feedback.");
        }

        var given = await give.GiveAsync(me, request, ct);
        return given.IsSuccess ? ApiResult<bool>.Success(given.Value) : OpenLinkScreen.Fail<bool>(given.Refusal!);
    }

    /// <summary>The feedback given from one date to another, both included, in the club's local time, as in the audit trail.</summary>
    public async Task<ApiResult<IReadOnlyList<AppFeedbackDto>>> ListAsync(DateOnly? from, DateOnly? to, CancellationToken ct)
    {
        if (await current.GetPersonIdAsync() is not { } me || !await membership.IsSystemAdminAsync(me, ct))
        {
            return OpenLinkScreen.Fail<IReadOnlyList<AppFeedbackDto>>(Refuse.Forbidden("not-system-admin", "Only system administrators can read the feedback."));
        }

        if (ClubDays.Refused(from, to) is { } refused)
        {
            return OpenLinkScreen.Fail<IReadOnlyList<AppFeedbackDto>>(refused);
        }

        var (first, before) = ClubDays.Between(from, to, await membership.GetClubSettingsAsync(ct));
        return ApiResult<IReadOnlyList<AppFeedbackDto>>.Success(await feedback.ListAsync(first, before, ct));
    }
}
