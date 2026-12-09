using GameKnights.Api.Auth;
using GameKnights.GameNights.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.People.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;
using GameKnights.Api.Client;

namespace GameKnights.Api.Screens;

/// <summary>
/// The organiser members screen (FR-004, FR-006): the invite link, the current night's open link
/// (replace or close), adding name-only members, merging one into an account, and making a member an organiser or stepping one
/// down (FR-042). Composes People,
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
    IChangeRole changeRole,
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

    /// <summary>Make a member with an account an organiser (FR-042).</summary>
    public Task<ApiResult<MembersView>> MakeOrganiserAsync(PersonId person, CancellationToken ct) => ChangeRoleAsync(person, RoleDto.Organiser, ct);

    /// <summary>Step an organiser, the caller included, down to member; the club keeps its organiser minimum (FR-042).</summary>
    public Task<ApiResult<MembersView>> StepDownAsync(PersonId person, CancellationToken ct) => ChangeRoleAsync(person, RoleDto.Member, ct);

    private async Task<ApiResult<MembersView>> ChangeRoleAsync(PersonId person, RoleDto role, CancellationToken ct)
    {
        var organiser = await OrganiserAsync(ct);
        if (!organiser.Ok)
        {
            return ApiResult<MembersView>.Fail(organiser.Code!, organiser.Message!);
        }

        var changed = await changeRole.ChangeAsync(person, role, organiser.Value, ct);
        if (!changed.IsSuccess)
        {
            return OpenLinkScreen.Fail<MembersView>(changed.Refusal!);
        }

        // An organiser who stepped themself down can no longer read the members screen.
        return person == organiser.Value && role == RoleDto.Member
            ? ApiResult<MembersView>.Success(new MembersView("", null, [], []))
            : await GetAsync(ct);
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
