using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;

namespace GameKnights.Notifications.Contracts;

/// <summary>One message kind, whether the member gets it by email (On), and whether as a browser notification.</summary>
public sealed record ChannelSettingDto(string Kind, string Label, bool On, bool Browser = false, string? When = null, string? Help = null);

/// <summary>The VAPID key a browser subscribes with (null when push isn't set up) and how many browsers the member has on.</summary>
public sealed record BrowserPushDto(string? PublicKey, int Browsers);

/// <summary>Driving port: the member's browsers that take notifications (board 19).</summary>
public interface IBrowserPush
{
    Task<BrowserPushDto> GetAsync(PersonId person, CancellationToken ct);

    Task<Result<BrowserPushDto>> SubscribeAsync(PersonId person, string endpoint, string p256dh, string auth, CancellationToken ct);

    Task<Result<BrowserPushDto>> UnsubscribeAsync(PersonId person, string endpoint, CancellationToken ct);
}

/// <summary>Driving port: a member's email on/off per message kind (FR-028).</summary>
public interface IChannelPreferences
{
    Task<IReadOnlyList<ChannelSettingDto>> GetAsync(PersonId person, CancellationToken ct);

    Task<Result<IReadOnlyList<ChannelSettingDto>>> SetAsync(PersonId person, string kind, bool on, CancellationToken ct);

    /// <summary>Turns one kind on or off as a browser notification.</summary>
    Task<Result<IReadOnlyList<ChannelSettingDto>>> SetBrowserAsync(PersonId person, string kind, bool on, CancellationToken ct);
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
