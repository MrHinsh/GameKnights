using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;

namespace GameKnights.Membership.Contracts;

/// <summary>
/// Driving port (FR-054a, T227; board 30): a system admin names or removes other system admins. Only a member
/// with an account can be one, and the club always keeps at least one.
/// </summary>
public interface IManageSystemAdmins
{
    /// <summary>Everyone who is a system admin now; for system admins only.</summary>
    Task<Result<IReadOnlyList<PersonId>>> ListAsync(PersonId actor, CancellationToken ct);

    Task<Result<IReadOnlyList<PersonId>>> AddAsync(PersonId person, PersonId actor, CancellationToken ct);

    Task<Result<IReadOnlyList<PersonId>>> RemoveAsync(PersonId person, PersonId actor, CancellationToken ct);
}

/// <summary>Someone was made a system admin, or stopped being one. Audited: who, whom, when.</summary>
public sealed record SystemAdminChanged(PersonId PersonId, bool IsSystemAdmin, PersonId? Actor) : DomainEvent, IAuditableEvent
{
    public Channel Channel => Channel.SignedIn;
    public string Action => nameof(SystemAdminChanged);
    public string Subject => PersonId.ToString();
    public string? Before => IsSystemAdmin ? null : "System admin";
    public string? After => IsSystemAdmin ? "System admin" : null;
}
