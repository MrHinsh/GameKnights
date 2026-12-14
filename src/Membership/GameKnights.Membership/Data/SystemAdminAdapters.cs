using GameKnights.Membership.Application;
using GameKnights.Membership.Contracts;
using GameKnights.Membership.Domain;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.Membership.Data;

public sealed class SystemAdminStore(MembershipDbContext db) : ISystemAdminStore
{
    public async Task<IReadOnlyList<ClubMembership>> GetSystemAdminsAsync(CancellationToken ct) =>
        await db.Memberships.Where(m => m.IsSystemAdmin).ToListAsync(ct);

    public Task<ClubMembership?> GetMembershipAsync(PersonId person, CancellationToken ct) =>
        db.Memberships.FirstOrDefaultAsync(m => m.PersonId == person, ct);

    public IOutbox Outbox => db;

    public Task SaveAsync(CancellationToken ct) => db.SaveChangesAsync(ct);

    public void ForgetLoaded() => db.ChangeTracker.Clear();

    /// <summary>One write transaction (SQLite takes the write lock at its start): a second removal waits, then sees the first.</summary>
    public Task<bool> SaveKeepingASystemAdminAsync(CancellationToken ct) =>
        // Through the execution strategy, which may retry a busy file, so the whole check is retried together.
        db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            await db.SaveChangesAsync(ct);
            if (await db.Memberships.CountAsync(m => m.IsSystemAdmin, ct) == 0)
            {
                await tx.RollbackAsync(ct);
                db.ChangeTracker.Clear();
                return false;
            }

            await tx.CommitAsync(ct);
            return true;
        });
}

public static class SystemAdminsModule
{
    /// <summary>The System admins page and the export's audit entry (T227, T194).</summary>
    public static IServiceCollection AddSystemAdmins(this IServiceCollection services)
    {
        services.AddScoped<ISystemAdminStore, SystemAdminStore>();
        services.AddScoped<IManageSystemAdmins, ManageSystemAdmins>();
        services.AddScoped<IRecordClubExport, RecordClubExport>();
        // Backups (T195, T213): the store and the database copy are adapters the host plugs in.
        services.AddScoped<IManageBackups, ManageBackups>();
        return services;
    }
}
