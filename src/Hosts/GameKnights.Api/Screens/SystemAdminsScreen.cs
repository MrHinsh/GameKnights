using GameKnights.Api.Auth;
using GameKnights.Api.Client.Screens;
using GameKnights.Membership.Contracts;
using GameKnights.People.Contracts;
using GameKnights.SharedKernel;

namespace GameKnights.Api.Screens;

/// <summary>
/// The System admins page (FR-054a, T227; board 30): the system admins with their names and emails, and the
/// club's members with an account who could be added. Composes Membership's use case with People's names.
/// </summary>
public sealed class SystemAdminsScreen(CurrentMember current, IManageSystemAdmins admins, IMembershipQueries membership, IPeopleQueries people)
{
    public Task<ApiResult<SystemAdminsView>> GetAsync(CancellationToken ct) => RunAsync((me, c) => admins.ListAsync(me, c), ct);

    public Task<ApiResult<SystemAdminsView>> AddAsync(Guid personId, CancellationToken ct) =>
        RunAsync((me, c) => admins.AddAsync(new PersonId(personId), me, c), ct);

    public Task<ApiResult<SystemAdminsView>> RemoveAsync(Guid personId, CancellationToken ct) =>
        RunAsync((me, c) => admins.RemoveAsync(new PersonId(personId), me, c), ct);

    private async Task<ApiResult<SystemAdminsView>> RunAsync(
        Func<PersonId, CancellationToken, Task<Result<IReadOnlyList<PersonId>>>> act, CancellationToken ct)
    {
        if (await current.GetPersonIdAsync() is not { } me)
        {
            return ApiResult<SystemAdminsView>.Fail("sign-in-required", "Sign in as a system admin first.");
        }

        var done = await act(me, ct);
        if (!done.IsSuccess)
        {
            return ApiResult<SystemAdminsView>.Fail(done.Refusal!);
        }

        var ids = done.Value!.ToHashSet();
        var names = await people.GetManyAsync(ids, ct);
        var emails = await people.GetEmailsAsync(ids, ct);
        var list = ids.Select(id => new SystemAdminView(id.Value, names.TryGetValue(id, out var p) ? p.DisplayName : "Someone", emails.GetValueOrDefault(id), id == me));

        var others = (await people.GetAccountsAsync(ct)).Where(a => !ids.Contains(a.Id)).ToList();
        var members = await membership.GetRolesAsync([.. others.Select(a => a.Id)], ct);
        var candidates = others.Where(a => members.ContainsKey(a.Id)).Select(a => new SystemAdminCandidateView(a.Id.Value, a.DisplayName));

        return ApiResult<SystemAdminsView>.Success(new SystemAdminsView(
            [.. list.OrderByDescending(a => a.You).ThenBy(a => a.Name, StringComparer.OrdinalIgnoreCase)],
            [.. candidates.OrderBy(c => c.Name, StringComparer.OrdinalIgnoreCase)]));
    }
}
