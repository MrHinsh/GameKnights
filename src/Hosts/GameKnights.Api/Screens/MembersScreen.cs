using GameKnights.Api.Auth;
using GameKnights.Membership.Contracts;
using GameKnights.People.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;
using GameKnights.Api.Client;

namespace GameKnights.Api.Screens;

/// <summary>
/// The organiser members screen (FR-001, FR-004, FR-006): the club's one link (copy or reset), adding name-only members, merging one into an account, and making a member an organiser or stepping one
/// down (FR-042). Composes People,
/// Membership; the rules live in the modules.
/// </summary>
public sealed class MembersScreen(
    IPeopleQueries people,
    IAddNameOnlyMember addNameOnly,
    IMergePeople merge,
    IMembershipQueries membership,
    IClubLink clubLink,
    IChangeRole changeRole,
    GameKnights.Seating.Contracts.IManagePlacementRules placement,
    GameKnights.GameNights.Contracts.IGameNightQueries nights,
    CurrentMember current,
    IClaimNotices claims)
{
    public async Task<ApiResult<MembersView>> GetAsync(CancellationToken ct)
    {
        var organiser = await OrganiserAsync(ct);
        if (!organiser.Ok)
        {
            return ApiResult<MembersView>.Fail(organiser.Code!, organiser.Message!);
        }

        var link = await clubLink.GetAsync(organiser.Value, ct);
        // New to the club, judged for the coming night: their first nights, or as an organiser marked them.
        var current = await nights.GetCurrentAsync(ct);
        var isNew = (await placement.GetNewcomersAsync(current?.Id, ct)).ToHashSet();
        var claimed = (await claims.ListAsync(ct, includeDismissed: true)).ToDictionary(c => c.Account, c => c.Name);
        var roles = new List<MemberView>();
        foreach (var a in await people.GetAccountsAsync(ct))
        {
            var role = await membership.GetRoleAsync(a.Id, ct);
            roles.Add(new MemberView(a.Id.Value, a.DisplayName, true, role?.ToString(), isNew.Contains(a.Id), claimed.GetValueOrDefault(a.Id)));
        }

        var nameOnly = (await people.GetNameOnlyMembersAsync(ct)).Select(p => new MemberView(p.Id.Value, p.DisplayName, false, "Member", isNew.Contains(p.Id))).ToList();
        return ApiResult<MembersView>.Success(new MembersView(
            Path(link.Value!),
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

    /// <summary>The club's one link, as a path (/n/{link}).</summary>
    public async Task<ApiResult<ClubLinkView>> GetClubLinkAsync(CancellationToken ct)
    {
        var organiser = await OrganiserAsync(ct);
        if (!organiser.Ok)
        {
            return ApiResult<ClubLinkView>.Fail(organiser.Code!, organiser.Message!);
        }

        var link = await clubLink.GetAsync(organiser.Value, ct);
        return link.IsSuccess ? ApiResult<ClubLinkView>.Success(new ClubLinkView(Path(link.Value!))) : OpenLinkScreen.Fail<ClubLinkView>(link.Refusal!);
    }

    /// <summary>
    /// A signed-in member's way to the club's nights (T228): a deployment has one club, so the app resolves its
    /// current link itself. Nothing is stored on the account; after a reset this is the new link.
    /// </summary>
    public async Task<ApiResult<ClubLinkView>> GetMyClubLinkAsync(CancellationToken ct)
    {
        if (await current.GetPersonIdAsync() is not { } me || await membership.GetRoleAsync(me, ct) is null)
        {
            return ApiResult<ClubLinkView>.Fail("sign-in-required", "Sign in first.");
        }

        return ApiResult<ClubLinkView>.Success(new ClubLinkView(Path(await clubLink.GetTokenAsync(ct))));
    }

    /// <summary>Reset the club link: a new link; the old one and every browser it remembered stop working.</summary>
    public async Task<ApiResult<MembersView>> ResetClubLinkAsync(CancellationToken ct)
    {
        var organiser = await OrganiserAsync(ct);
        if (!organiser.Ok)
        {
            return ApiResult<MembersView>.Fail(organiser.Code!, organiser.Message!);
        }

        var reset = await clubLink.ResetAsync(organiser.Value, ct);
        return reset.IsSuccess ? await GetAsync(ct) : OpenLinkScreen.Fail<MembersView>(reset.Refusal!);
    }

    private static string Path(string token) => "/n/" + Uri.EscapeDataString(token);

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
            ? ApiResult<MembersView>.Success(new MembersView("", [], []))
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
