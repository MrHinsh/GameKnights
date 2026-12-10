using System.ComponentModel;
using GameKnights.Api.Client;
using GameKnights.Notifications.Contracts;
using ModelContextProtocol.Server;

namespace GameKnights.Notifications.Mcp;

/// <summary>The emails the club sends you, for an AI assistant.</summary>
[McpServerToolType]
public sealed class EmailTools
{
    [McpServerTool(Name = "get_my_emails", ReadOnly = true, Idempotent = true)]
    [Description("Which notifications the club sends you (each kind, for example the three closes-soon reminders or tables published), whether each comes by email (On) and whether in the browser (Browser).")]
    public static async Task<IReadOnlyList<ChannelSettingView>> GetMyEmails(IClubApi api, CancellationToken ct) =>
        Answer.From(await api.GetMyChannelsAsync(ct));

    [McpServerTool(Name = "set_my_email", Idempotent = true)]
    [Description("Turn one kind of club email to you on or off. Use a kind from get_my_emails.")]
    public static async Task<IReadOnlyList<ChannelSettingView>> SetMyEmail(
        IClubApi api,
        [Description("The email kind from get_my_emails.")] string kind,
        [Description("True to receive it, false to stop it.")] bool on,
        CancellationToken ct) => Answer.From(await api.SetMyChannelAsync(kind, on, ct));

    [McpServerTool(Name = "set_my_browser_notification", Idempotent = true)]
    [Description("Turn one kind of club notification on or off as a browser notification (it reaches every browser you turned notifications on in, from the Notifications page). Use a kind from get_my_emails; its Browser field shows the current choice.")]
    public static async Task<IReadOnlyList<ChannelSettingView>> SetMyBrowserNotification(
        IClubApi api,
        [Description("The notification kind from get_my_emails.")] string kind,
        [Description("True to get it in the browser, false to stop it.")] bool on,
        CancellationToken ct) => Answer.From(await api.SetMyBrowserNotificationAsync(kind, on, ct));
}
