using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;

namespace GameKnights.Membership.Contracts;

/// <summary>Driving port (FR-053, T194; board 28): a system admin's export of the club's data goes in the audit trail.</summary>
public interface IRecordClubExport
{
    Task<Result<bool>> RecordAsync(PersonId actor, string fileName, CancellationToken ct);
}

/// <summary>A system admin downloaded the whole club's data. Audited: who, the file, when.</summary>
public sealed record ClubDataExported(PersonId? Actor, string FileName) : DomainEvent, IAuditableEvent
{
    public Channel Channel => Channel.SignedIn;
    public string Action => nameof(ClubDataExported);
    public string Subject => "club";
    public string? Before => null;
    public string? After => FileName;
}
