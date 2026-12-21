using GameKnights.Api.Auth;
using GameKnights.Membership.Contracts;
using GameKnights.People.Contracts;
using GameKnights.SharedKernel;

namespace GameKnights.Api.Screens;

/// <summary>
/// Feedback about the app (#113, User Story 3): anyone the app knows (signed in, or the name the club-link cookie
/// remembers) can send it; only system administrators read it. The server adds who and when.
/// </summary>
public sealed class FeedbackScreen(NightViewer viewer, ISendFeedback send, IFeedbackQueries feedback, CurrentMember current, IMembershipQueries membership)
{
    public async Task<ApiResult<bool>> SendAsync(FeedbackRequest request, CancellationToken ct)
    {
        if (await viewer.CallerAsync(ct) is not { } me)
        {
            return ApiResult<bool>.Fail(NightViewer.SignInOrNameRequired, "Give your name through the club link, or sign in, to send feedback.");
        }

        var sent = await send.SendAsync(me, request, ct);
        return sent.IsSuccess ? ApiResult<bool>.Success(sent.Value) : OpenLinkScreen.Fail<bool>(sent.Refusal!);
    }

    public async Task<ApiResult<IReadOnlyList<FeedbackDto>>> ListAsync(DateTimeOffset? from, DateTimeOffset? to, CancellationToken ct)
    {
        if (await current.GetPersonIdAsync() is not { } me || !await membership.IsSystemAdminAsync(me, ct))
        {
            return OpenLinkScreen.Fail<IReadOnlyList<FeedbackDto>>(Refuse.Forbidden("system-admin-only", "Only system administrators can read the feedback."));
        }

        return ApiResult<IReadOnlyList<FeedbackDto>>.Success(await feedback.ListAsync(from, to, ct));
    }
}
