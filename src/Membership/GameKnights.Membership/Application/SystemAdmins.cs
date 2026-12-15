using GameKnights.Membership.Contracts;
using GameKnights.Membership.Domain;
using GameKnights.People.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;

namespace GameKnights.Membership.Application;

/// <summary>Driven port: the club's memberships as the System admins page needs them.</summary>
public interface ISystemAdminStore
{
    Task<IReadOnlyList<ClubMembership>> GetSystemAdminsAsync(CancellationToken ct);
    Task<ClubMembership?> GetMembershipAsync(PersonId person, CancellationToken ct);
    IOutbox Outbox { get; }
    Task SaveAsync(CancellationToken ct);

    /// <summary>Forget what was read, so the next read sees the data as it is now (after a restore replaced it).</summary>
    void ForgetLoaded() { }

    /// <summary>
    /// Save, unless that would leave the club with no system admin (T263): checked inside the same write, so two system
    /// admins removing each other at once cannot both succeed. False when nothing was saved.
    /// </summary>
    async Task<bool> SaveKeepingASystemAdminAsync(CancellationToken ct)
    {
        await SaveAsync(ct);
        return true;
    }
}

/// <summary>Who may be a system admin (FR-054a): a member with an account; the club always keeps one.</summary>
public static class SystemAdminRule
{
    public static Refusal? CanBecomeSystemAdmin(bool isMember, bool hasAccount) =>
        !isMember ? Refuse.NotFound("not-a-member", "That person is not a member of the club.")
        : !hasAccount ? Refuse.Invalid("system-admin-needs-account", "Only a member with an account can be a system admin. Ask them to sign in first.")
        : null;

    public static Refusal? CanStopBeingSystemAdmin(int systemAdmins) =>
        systemAdmins <= 1 ? Refuse.Conflict("system-admins-last", "There must always be one system admin.") : null;
}

public sealed class ManageSystemAdmins(ISystemAdminStore store, IPeopleQueries people, TimeProvider clock) : IManageSystemAdmins
{
    public async Task<Result<IReadOnlyList<PersonId>>> ListAsync(PersonId actor, CancellationToken ct) =>
        await RefuseAsync(actor, ct) is { } refused ? refused : await AdminsAsync(ct);

    public async Task<Result<IReadOnlyList<PersonId>>> AddAsync(PersonId person, PersonId actor, CancellationToken ct)
    {
        if (await RefuseAsync(actor, ct) is { } refused)
        {
            return refused;
        }

        var target = await store.GetMembershipAsync(person, ct);
        if (SystemAdminRule.CanBecomeSystemAdmin(target is not null, (await people.GetAsync(person, ct))?.Kind == PersonKindDto.Account) is { } cannot)
        {
            return cannot;
        }

        if (!target!.IsSystemAdmin)
        {
            target.MakeSystemAdmin();
            store.Outbox.Add(new SystemAdminChanged(person, true, actor) { OccurredAt = clock.GetUtcNow() });
            await store.SaveAsync(ct);
        }

        return await AdminsAsync(ct);
    }

    public async Task<Result<IReadOnlyList<PersonId>>> RemoveAsync(PersonId person, PersonId actor, CancellationToken ct)
    {
        if (await RefuseAsync(actor, ct) is { } refused)
        {
            return refused;
        }

        if (await store.GetMembershipAsync(person, ct) is { IsSystemAdmin: true } target)
        {
            if (SystemAdminRule.CanStopBeingSystemAdmin((await store.GetSystemAdminsAsync(ct)).Count) is { } cannot)
            {
                return cannot;
            }

            target.StopBeingSystemAdmin();
            store.Outbox.Add(new SystemAdminChanged(person, false, actor) { OccurredAt = clock.GetUtcNow() });
            if (!await store.SaveKeepingASystemAdminAsync(ct))
            {
                return SystemAdminRule.CanStopBeingSystemAdmin(1)!;
            }
        }

        return await AdminsAsync(ct);
    }

    private async Task<Refusal?> RefuseAsync(PersonId actor, CancellationToken ct) =>
        await store.GetMembershipAsync(actor, ct) is { IsSystemAdmin: true }
            ? null
            : Refuse.Forbidden("not-system-admin", "Only system admins can manage system admins.");

    private async Task<Result<IReadOnlyList<PersonId>>> AdminsAsync(CancellationToken ct) =>
        Result<IReadOnlyList<PersonId>>.Ok([.. (await store.GetSystemAdminsAsync(ct)).Select(m => m.PersonId)]);
}
