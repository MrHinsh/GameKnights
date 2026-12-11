namespace GameKnights.Notifications.Contracts;

/// <summary>One of the signed-in member's message channels, and whether it is on.</summary>
/// <summary>When is set for the "closes soon" reminders: the club's time for that reminder.</summary>
public sealed record ChannelSettingView(string Kind, string Label, bool On, bool Browser = false, string? When = null);

/// <summary>The key a browser subscribes with (null when the club hasn't set push up) and how many of the member's browsers are on.</summary>
public sealed record BrowserPushView(string? PublicKey, int Browsers);

/// <summary>A browser's push subscription, as the browser gives it.</summary>
public sealed record PushSubscriptionChange(string Endpoint, string P256dh, string Auth);
