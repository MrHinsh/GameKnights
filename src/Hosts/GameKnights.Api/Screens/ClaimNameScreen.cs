using GameKnights.Api.Auth;
using GameKnights.Api.Client.Screens;
using GameKnights.Membership.Contracts;
using GameKnights.People.Contracts;
using GameKnights.SharedKernel;

namespace GameKnights.Api.Screens;

/// <summary>
/// Claiming a name (FR-006a, T234): the signed-in member's one-time "Are you one of these people?" step on
/// the night page, and the organisers' dashboard line with Undo and Dismiss. Composes People and Membership;
/// the rules live in People.
/// </summary>
public sealed class ClaimNameScreen(
    CurrentMember current,
    IPeopleQueries people,
    IMembershipQueries membership,
    IClaimName claim,
    IUndoMerge undo,
    IClaimNotices notices,
    ClubAccess access)
{
    public async Task<ApiResult<ClaimStepView>> GetStepAsync(CancellationToken ct, string? query = null, string? link = null)
    {
        if (await AccountAsync(ct) is not { } me)
        {
            return MembersOnly<ClaimStepView>();
        }

        if (await MayClaimAsync(link, ct) is { } refused)
        {
            return ApiResult<ClaimStepView>.Fail(refused);
        }

        if (!await claim.NeedsStepAsync(me.Id, ct))
        {
            return ApiResult<ClaimStepView>.Success(new ClaimStepView(false, []));
        }

        // Never the whole list (UX-0003): suggestions closest to the sign-in name, or at most 8 matches for what was typed.
        var names = (await claim.FindNamesAsync(me.Id, query, ct)).Select(p => new ClaimNameOption(p.Id.Value, p.DisplayName)).ToList();
        return ApiResult<ClaimStepView>.Success(new ClaimStepView(true, names, string.IsNullOrWhiteSpace(query) ? null : query.Trim()));
    }

    public async Task<ApiResult<ClaimStepView>> ClaimAsync(ClaimNameInput input, CancellationToken ct, string? link = null)
    {
        if (await AccountAsync(ct) is not { } me)
        {
            return MembersOnly<ClaimStepView>();
        }

        if (await MayClaimAsync(link, ct) is { } refused)
        {
            return ApiResult<ClaimStepView>.Fail(refused);
        }

        if (input.PersonId is null && !input.None)
        {
            return ApiResult<ClaimStepView>.Fail("claim-choose", "Pick your name, or \"None of these, I'm new\".");
        }

        var claimed = await claim.ClaimAsync(me.Id, input.None ? null : new PersonId(input.PersonId!.Value), ct);
        return claimed.IsSuccess ? await GetStepAsync(ct, link: link) : OpenLinkScreen.Fail<ClaimStepView>(claimed.Refusal!);
    }

    public async Task<ApiResult<IReadOnlyList<ClaimNoticeView>>> GetNoticesAsync(CancellationToken ct) =>
        await OrganiserAsync(ct) is { } fail ? fail : ApiResult<IReadOnlyList<ClaimNoticeView>>.Success(await ListAsync(ct));

    public async Task<ApiResult<IReadOnlyList<ClaimNoticeView>>> DismissAsync(Guid account, CancellationToken ct)
    {
        if (await OrganiserAsync(ct) is { } fail)
        {
            return fail;
        }

        var done = await notices.DismissAsync(new PersonId(account), ct);
        return done.IsSuccess ? ApiResult<IReadOnlyList<ClaimNoticeView>>.Success(await ListAsync(ct)) : OpenLinkScreen.Fail<IReadOnlyList<ClaimNoticeView>>(done.Refusal!);
    }

    public async Task<ApiResult<IReadOnlyList<ClaimNoticeView>>> UndoAsync(Guid account, CancellationToken ct)
    {
        if (await OrganiserAsync(ct) is { } fail)
        {
            return fail;
        }

        var done = await undo.UndoAsync(new PersonId(account), (await current.GetPersonIdAsync())!.Value, ct);
        return done.IsSuccess ? ApiResult<IReadOnlyList<ClaimNoticeView>>.Success(await ListAsync(ct)) : OpenLinkScreen.Fail<IReadOnlyList<ClaimNoticeView>>(done.Refusal!);
    }

    private async Task<IReadOnlyList<ClaimNoticeView>> ListAsync(CancellationToken ct) =>
        (await notices.ListAsync(ct)).Select(n => new ClaimNoticeView(n.Account.Value, n.AccountName, n.NameOnly.Value, n.Name, n.At)).ToList();

    private async Task<ApiResult<IReadOnlyList<ClaimNoticeView>>?> OrganiserAsync(CancellationToken ct)
    {
        if (await current.GetPersonIdAsync() is not { } me)
        {
            return ApiResult<IReadOnlyList<ClaimNoticeView>>.Fail("sign-in-required", "Sign in as an organiser first.");
        }

        return await membership.GetRoleAsync(me, ct) == RoleDto.Organiser
            ? null
            : ApiResult<IReadOnlyList<ClaimNoticeView>>.Fail("organisers-only", "Only organisers can see or undo claims.");
    }

    /// <summary>A member, or anyone signed in with the club's current link: the one thing the link gives someone who is not a member.</summary>
    private async Task<Refusal?> MayClaimAsync(string? link, CancellationToken ct) =>
        await access.CheckAsync(null, ct) is not { } refused ? null
        : string.IsNullOrWhiteSpace(link) ? refused
        : await access.CheckCurrentAsync(link, ct);

    private async Task<PersonSummary?> AccountAsync(CancellationToken ct) =>
        await current.GetPersonIdAsync() is { } id && await people.GetAsync(id, ct) is { Kind: PersonKindDto.Account } p ? p : null;

    private static ApiResult<T> MembersOnly<T>() => ApiResult<T>.Fail("members-only", "Sign in with your account first.");
}
