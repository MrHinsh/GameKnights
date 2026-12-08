using BoardGameClub.App.Auth;
using BoardGameClub.GameNights.Contracts;
using BoardGameClub.Membership.Contracts;
using BoardGameClub.People.Contracts;
using BoardGameClub.SharedKernel;
using BoardGameClub.SharedKernel.Events;
using BoardGameClub.Web.Api;

namespace BoardGameClub.App.Screens;

/// <summary>
/// The organiser members screen (FR-004, FR-006): the invite link, the current night's open link
/// (replace or close), adding name-only members and merging one into an account. Composes People,
/// Membership and GameNights; the rules live in the modules.
/// </summary>
public sealed class MembersScreen(
    IPeopleQueries people,
    IAddNameOnlyMember addNameOnly,
    IMergePeople merge,
    IMembershipQueries membership,
    IInvitations invitations,
    IGameNightQueries nights,
    IManageOpenLink openLink,
    CurrentMember current)
{
    public async Task<ApiResult<MembersView>> GetAsync(CancellationToken ct)
    {
        var organiser = await OrganiserAsync(ct);
        if (!organiser.Ok)
        {
            return ApiResult<MembersView>.Fail(organiser.Code!, organiser.Message!);
        }

        var invite = await invitations.GetInviteAsync(organiser.Value, ct);
        var night = await nights.GetCurrentAsync(ct);
        var roles = new List<MemberView>();
        foreach (var a in await people.GetAccountsAsync(ct))
        {
            var role = await membership.GetRoleAsync(a.Id, ct);
            roles.Add(new MemberView(a.Id.Value, a.DisplayName, true, role?.ToString()));
        }

        var nameOnly = (await people.GetNameOnlyMembersAsync(ct)).Select(p => new MemberView(p.Id.Value, p.DisplayName, false, "Member")).ToList();
        return ApiResult<MembersView>.Success(new MembersView(
            "/join/" + invite.Value,
            night is null ? null : new OpenLinkControlView(night.Id.Value, night.Date, "/n/" + await nights.GetOpenLinkTokenAsync(night.Id, ct), night.OpenLinkClosed),
            roles,
            nameOnly));
    }

    public async Task<ApiResult<MembersView>> AddNameOnlyAsync(string name, CancellationToken ct)
    {
        var organiser = await OrganiserAsync(ct);
        if (!organiser.Ok)
        {
            return ApiResult<MembersView>.Fail(organiser.Code!, organiser.Message!);
        }

        var added = await addNameOnly.AddAsync(name, organiser.Value, Channel.SignedIn, ct);
        return added.IsSuccess ? await GetAsync(ct) : OpenLinkScreen.Fail<MembersView>(added.Refusal!);
    }

    public async Task<ApiResult<MembersView>> MergeAsync(PersonId nameOnly, PersonId account, CancellationToken ct)
    {
        var organiser = await OrganiserAsync(ct);
        if (!organiser.Ok)
        {
            return ApiResult<MembersView>.Fail(organiser.Code!, organiser.Message!);
        }

        var merged = await merge.MergeAsync(nameOnly, account, organiser.Value, ct);
        return merged.IsSuccess ? await GetAsync(ct) : OpenLinkScreen.Fail<MembersView>(merged.Refusal!);
    }

    public async Task<ApiResult<MembersView>> ReplaceOpenLinkAsync(GameNightId night, CancellationToken ct)
    {
        var organiser = await OrganiserAsync(ct);
        if (!organiser.Ok)
        {
            return ApiResult<MembersView>.Fail(organiser.Code!, organiser.Message!);
        }

        var replaced = await openLink.ReplaceAsync(night, organiser.Value, ct);
        return replaced.IsSuccess ? await GetAsync(ct) : OpenLinkScreen.Fail<MembersView>(replaced.Refusal!);
    }

    public async Task<ApiResult<MembersView>> CloseOpenLinkAsync(GameNightId night, CancellationToken ct)
    {
        var organiser = await OrganiserAsync(ct);
        if (!organiser.Ok)
        {
            return ApiResult<MembersView>.Fail(organiser.Code!, organiser.Message!);
        }

        var closed = await openLink.CloseAsync(night, organiser.Value, ct);
        return closed.IsSuccess ? await GetAsync(ct) : OpenLinkScreen.Fail<MembersView>(closed.Refusal!);
    }

    private async Task<ApiResult<PersonId>> OrganiserAsync(CancellationToken ct)
    {
        if (await current.GetPersonIdAsync() is not { } me)
        {
            return ApiResult<PersonId>.Fail("sign-in-required", "Sign in as an organiser first.");
        }

        return await membership.GetRoleAsync(me, ct) == RoleDto.Organiser
            ? ApiResult<PersonId>.Success(me)
            : ApiResult<PersonId>.Fail("organisers-only", "Only organisers can manage members.");
    }
}
