using GameKnights.Membership.Contracts;
using GameKnights.SharedKernel;

namespace GameKnights.Membership.Application;

/// <summary>A system admin's club export goes in the audit trail (FR-053, T194; board 28).</summary>
public sealed class RecordClubExport(ISystemAdminStore store, TimeProvider clock) : IRecordClubExport
{
    public async Task<Result<bool>> RecordAsync(PersonId actor, string fileName, CancellationToken ct)
    {
        if (await store.GetMembershipAsync(actor, ct) is not { IsSystemAdmin: true })
        {
            return Refuse.Forbidden("not-system-admin", "Only system admins can export the club's data.");
        }

        store.Outbox.Add(new ClubDataExported(actor, fileName) { OccurredAt = clock.GetUtcNow() });
        await store.SaveAsync(ct);
        return Result<bool>.Ok(true);
    }
}
