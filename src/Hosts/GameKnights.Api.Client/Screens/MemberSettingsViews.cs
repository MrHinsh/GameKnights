using GameKnights.Notifications.Contracts;

namespace GameKnights.Api.Client.Screens;

/// <summary>
/// A member's settings as an organiser sees them to change them for the member (FR-027a). Emails is empty
/// for a name-only member, who gets no email.
/// </summary>
public sealed record MemberSettingsView(Guid PersonId, string Name, bool HasAccount, IReadOnlyList<ChannelSettingView> Emails);
