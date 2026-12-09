using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;

namespace GameKnights.Notifications.Contracts;

/// <summary>One message kind and whether the member gets it by email.</summary>
public sealed record ChannelSettingDto(string Kind, string Label, bool On);

/// <summary>Driving port: a member's email on/off per message kind (FR-028).</summary>
public interface IChannelPreferences
{
    Task<IReadOnlyList<ChannelSettingDto>> GetAsync(PersonId person, CancellationToken ct);

    Task<Result<IReadOnlyList<ChannelSettingDto>>> SetAsync(PersonId person, string kind, bool on, CancellationToken ct);
}

/// <summary>Driving port: an organiser turns one of a member's emails on or off for them (FR-027a), audited.</summary>
public interface ISetMemberEmails
{
    Task<Result<IReadOnlyList<ChannelSettingDto>>> SetForAsync(PersonId person, string kind, bool on, PersonId organiser, CancellationToken ct);
}

/// <summary>An organiser changed which emails a member gets (FR-027a); audited with the organiser as actor.</summary>
public sealed record MemberEmailChanged(PersonId PersonId, string Kind, bool On, PersonId? Actor, Channel Channel)
    : DomainEvent, IAuditableEvent
{
    public string Action => "MemberSettingsChanged";
    public string Subject => PersonId.ToString();
    public string? Before => $"{Kind}: {(On ? "off" : "on")}";
    public string? After => $"{Kind}: {(On ? "on" : "off")}";
}
