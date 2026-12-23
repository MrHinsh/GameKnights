using GameKnights.Api.Auth;
using GameKnights.Api.Client.Screens;
using GameKnights.GameNights.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.People.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;

namespace GameKnights.Api.Screens;

/// <summary>
/// Withdrawing from a night, composed across GameNights and Selection (#113, research R5): a person can't withdraw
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
            (await selection.GetOfferedGamesAsync(night, c)).Any(o => o.Hosts.Any(h => h.Host == person))
                ? Refuse.Conflict(Hosting, "You're hosting a game this night. Withdraw your games first, or ask another organiser to take you off.")
                : null;
    }
}

/// <summary>
/// Join a full night's waiting list (#113, User Story 4): anyone the app knows (signed in, or the name the club-link
/// cookie remembers) joins as themself; the first person waiting gets the next place.
/// </summary>
public sealed class WaitingListScreen(NightViewer viewer, IRegister register, IPeopleQueries people, CurrentMember current)
{
    public async Task<ApiResult<PersonView>> WaitAsync(Guid night, CancellationToken ct)
    {
        if (await viewer.CallerAsync(ct) is not { } me)
        {
            return ApiResult<PersonView>.Fail(NightViewer.SignInOrNameRequired, "Give your name through the club link, or sign in, to join the reserves.");
        }

        var signedIn = await current.GetPersonIdAsync();
        var waiting = await register.WaitForPlaceAsync(new GameNightId(night), me, signedIn ?? me, signedIn == me ? Channel.SignedIn : Channel.OpenLink, ct);
        if (!waiting.IsSuccess)
        {
            return OpenLinkScreen.Fail<PersonView>(waiting.Refusal!);
        }

        return ApiResult<PersonView>.Success(OpenLinkScreen.ToView((await people.GetAsync(me, ct))!));
    }
}
