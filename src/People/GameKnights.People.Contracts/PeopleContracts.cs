using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;

namespace GameKnights.People.Contracts;

public enum PersonKindDto
{
    NameOnly,
    Account,
}

public sealed record PersonSummary(PersonId Id, string DisplayName, PersonKindDto Kind);

/// <summary>Queries other modules may ask People (People is first in the dependency order).</summary>
public interface IPeopleQueries
{
    Task<PersonSummary?> GetAsync(PersonId id, CancellationToken ct);
    Task<IReadOnlyDictionary<PersonId, PersonSummary>> GetManyAsync(IEnumerable<PersonId> ids, CancellationToken ct);
    /// <summary>Name-only members, for the open link's "pick your name" list.</summary>
    Task<IReadOnlyList<PersonSummary>> GetNameOnlyMembersAsync(CancellationToken ct);
    /// <summary>Account holders, for an organiser choosing whom to merge a name-only member into.</summary>
    Task<IReadOnlyList<PersonSummary>> GetAccountsAsync(CancellationToken ct);
    /// <summary>A member's email, for Notifications only.</summary>
    Task<string?> GetEmailAsync(PersonId id, CancellationToken ct);
}

/// <summary>Driving port: add a name-only member (open link, or an organiser).</summary>
public interface IAddNameOnlyMember
{
    Task<Result<PersonSummary>> AddAsync(string name, PersonId? actor, Channel channel, CancellationToken ct);
}

/// <summary>Driving port: sign in with an outside identity, creating the account on first sign-in.</summary>
public interface ISignIn
{
    Task<Result<PersonSummary>> SignInAsync(string provider, string subject, string email, string name, CancellationToken ct);
}

/// <summary>Driving port: an organiser merges a name-only member into an account.</summary>
public interface IMergePeople
{
    Task<Result<PersonSummary>> MergeAsync(PersonId nameOnly, PersonId account, PersonId organiser, CancellationToken ct);
}

/// <summary>
/// Driving port: an organiser changes a member's display name for them, signed-in members included
/// (FR-027a). Their sign-in and email are not settings and stay theirs.
/// </summary>
public interface IRenameMember
{
    Task<Result<PersonSummary>> RenameAsync(PersonId person, string name, PersonId organiser, CancellationToken ct);
}

/// <summary>A member's display name changed for them by an organiser (FR-027a); audited with the organiser as actor.</summary>
public sealed record MemberRenamed(PersonId PersonId, string From, string To, PersonId? Actor, Channel Channel)
    : DomainEvent, IAuditableEvent
{
    public string Action => "MemberSettingsChanged";
    public string Subject => PersonId.ToString();
    public string? Before => $"name: {From}";
    public string? After => $"name: {To}";
}

public sealed record NameOnlyMemberAdded(PersonId PersonId, string DisplayName, PersonId? Actor, Channel Channel)
    : DomainEvent, IAuditableEvent
{
    public string Action => nameof(NameOnlyMemberAdded);
    public string Subject => PersonId.ToString();
    public string? Before => null;
    public string? After => DisplayName;
}

public sealed record AccountCreated(PersonId PersonId, string DisplayName) : DomainEvent;

public sealed record PeopleMerged(PersonId From, PersonId To, PersonId? Actor, Channel Channel)
    : DomainEvent, IAuditableEvent
{
    public string Action => nameof(PeopleMerged);
    public string Subject => To.ToString();
    public string? Before => From.ToString();
    public string? After => To.ToString();
}
