namespace GameKnights.Notifications.Contracts;

/// <summary>One of the signed-in member's message channels, and whether it is on.</summary>
public sealed record ChannelSettingView(string Kind, string Label, bool On);
