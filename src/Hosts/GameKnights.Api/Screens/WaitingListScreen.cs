using GameKnights.Api.Auth;
using GameKnights.Api.Client.Screens;
using GameKnights.GameNights.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;

namespace GameKnights.Api.Screens;

/// <summary>
/// Withdrawing from a night, composed across GameNights and Selection (#113): a person can't withdraw
/// themself while they have a nomination on the night (409 <c>hosting</c>), an organiser included; an organiser can always
/// withdraw someone else who is hosting (FR-009).
/// GameNights can't see Selection's nominations, so the check sits here; GameNights asks it in the same turn as the
/// withdrawal, so a game offered at the same moment is either seen here or comes after the withdrawal.
/// </summary>
public sealed class WithdrawFromNightScreen(IRegister register, ISelectionQueries selection, IMembershipQueries membership)
{
    public const string Hosting = "hosting";

    public async Task<Result<bool>> WithdrawAsync(GameNightId night, PersonId person, PersonId? actor, Channel channel, CancellationToken ct)
    {
        var organiserForAnother = actor is { } a && a != person && await membership.GetRoleAsync(a, ct) == RoleDto.Organiser;
        return await register.WithdrawAsync(night, person, actor, channel, ct, organiserForAnother ? null : HostingAsync);

        async Task<Refusal?> HostingAsync(CancellationToken c) =>
            (await selection.GetHostsAsync(night, c)).Contains(person)
                ? Refuse.Conflict(Hosting, "You're hosting on this night. Withdraw your games first, or ask an organiser.")
                : null;
    }
}

/// <summary>
/// Join a full night's waiting list (#113, User Story 4): anyone of the club (signed in, or the name the club-link
/// cookie remembers) joins as themself; the first person waiting gets the next place.
/// </summary>
public sealed class WaitingListScreen(NightViewer viewer, IRegister register, CurrentMember current, ClubAccess access)
{
    /// <param name="link">The club link the page was opened by; someone signed in who is not a member needs the current one.</param>
    public async Task<ApiResult<bool>> WaitAsync(Guid night, string? link, CancellationToken ct)
    {
        if (await viewer.CallerAsync(ct) is not { } me)
        {
            return ApiResult<bool>.Fail(NightViewer.SignInOrNameRequired, "Give your name through the club link, or sign in, to join the reserves.");
        }

        if (await access.CheckAsync(link, ct) is { } refusal)
        {
            return ApiResult<bool>.Fail(refusal);
        }

        var signedIn = await current.GetPersonIdAsync();
        var waiting = await register.WaitForPlaceAsync(new GameNightId(night), me, signedIn ?? me, signedIn == me ? Channel.SignedIn : Channel.OpenLink, ct);
        return waiting.IsSuccess ? ApiResult<bool>.Success(true) : OpenLinkScreen.Fail<bool>(waiting.Refusal!);
    }
}
