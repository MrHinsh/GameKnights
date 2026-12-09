using GameKnights.Api.Auth;
using GameKnights.Api.Client.Screens;
using GameKnights.Membership.Contracts;
using GameKnights.Notifications.Contracts;
using GameKnights.People.Contracts;
using GameKnights.SharedKernel;

namespace GameKnights.Api.Screens;

/// <summary>
/// An organiser changes a member's settings for them, signed-in members included (FR-027a): display name
/// (People) and which emails they get (Notifications). Organisers only; each change is audited by the
/// module that owns it, with the organiser as actor. A member's sign-in and email are not settings.
/// </summary>
public sealed class MemberSettingsScreen(
    IPeopleQueries people,
    IRenameMember rename,
    IChannelPreferences channels,
    ISetMemberEmails setEmails,
    IMembershipQueries membership,
    CurrentMember current)
{
    public async Task<ApiResult<MemberSettingsView>> GetAsync(PersonId person, CancellationToken ct)
    {
        var organiser = await OrganiserAsync(ct);
        return organiser.Ok ? await ViewAsync(person, ct) : ApiResult<MemberSettingsView>.Fail(organiser.Code!, organiser.Message!);
    }

    public async Task<ApiResult<MemberSettingsView>> RenameAsync(PersonId person, string name, CancellationToken ct)
    {
        var organiser = await OrganiserAsync(ct);
        if (!organiser.Ok)
        {
            return ApiResult<MemberSettingsView>.Fail(organiser.Code!, organiser.Message!);
        }

        var renamed = await rename.RenameAsync(person, name, organiser.Value, ct);
        return renamed.IsSuccess ? await ViewAsync(person, ct) : OpenLinkScreen.Fail<MemberSettingsView>(renamed.Refusal!);
    }

    public async Task<ApiResult<MemberSettingsView>> SetEmailAsync(PersonId person, string kind, bool on, CancellationToken ct)
    {
        var organiser = await OrganiserAsync(ct);
        if (!organiser.Ok)
        {
            return ApiResult<MemberSettingsView>.Fail(organiser.Code!, organiser.Message!);
        }

        var member = await people.GetAsync(person, ct);
        if (member is null || member.Id != person)
        {
            return ApiResult<MemberSettingsView>.Fail("person-not-found", "That member no longer exists.");
        }

        if (member.Kind != PersonKindDto.Account)
        {
            return ApiResult<MemberSettingsView>.Fail("needs-account", $"{member.DisplayName} has no account, so the club sends them no email.");
        }

        var set = await setEmails.SetForAsync(person, kind, on, organiser.Value, ct);
        return set.IsSuccess ? await ViewAsync(person, ct) : OpenLinkScreen.Fail<MemberSettingsView>(set.Refusal!);
    }

    private async Task<ApiResult<MemberSettingsView>> ViewAsync(PersonId person, CancellationToken ct)
    {
        var member = await people.GetAsync(person, ct);
        if (member is null || member.Id != person)
        {
            return ApiResult<MemberSettingsView>.Fail("person-not-found", "That member no longer exists.");
        }

        var account = member.Kind == PersonKindDto.Account;
        var emails = account
            ? (await channels.GetAsync(person, ct)).Select(c => new ChannelSettingView(c.Kind, c.Label, c.On)).ToList()
            : [];
        return ApiResult<MemberSettingsView>.Success(new MemberSettingsView(person.Value, member.DisplayName, account, emails));
    }

    private async Task<ApiResult<PersonId>> OrganiserAsync(CancellationToken ct)
    {
        if (await current.GetPersonIdAsync() is not { } me)
        {
            return ApiResult<PersonId>.Fail("sign-in-required", "Sign in as an organiser first.");
        }

        return await membership.GetRoleAsync(me, ct) == RoleDto.Organiser
            ? ApiResult<PersonId>.Success(me)
            : ApiResult<PersonId>.Fail("organisers-only", "Only organisers can change a member's settings.");
    }
}
