using System.ComponentModel;
using GameKnights.Api.Client;
using GameKnights.Api.Client.Screens;
using GameKnights.Notifications.Contracts;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace GameKnights.Notifications.Mcp;

/// <summary>
/// The club's own mail account for a system admin's AI assistant. The password is never sent through an
/// assistant: these tools keep the stored one, and the system admin types it on the Email setup screen.
/// </summary>
[McpServerToolType]
public sealed class EmailSetupTools
{
    [McpServerTool(Name = "get_email_setup", ReadOnly = true, Idempotent = true)]
    [Description("System admins: the club's mail account (SMTP server, port, from address, user name, whether a password is stored) and whether email is on. The password itself is never shown.")]
    public static async Task<EmailSetupView> GetEmailSetup(IClubApi api, CancellationToken ct) => Answer.From(await api.GetEmailSetupAsync(ct));

    [McpServerTool(Name = "set_email_setup", Idempotent = true)]
    [Description("System admins: change the club's mail account or switch email on or off. Keeps the stored password: the system admin enters a password on the Email setup screen only. Ask the person to confirm, then call with confirm=true.")]
    public static async Task<EmailSetupView> SetEmailSetup(
        IClubApi api,
        [Description("True to send the club's emails, false to stop them.")] bool on,
        [Description("The SMTP server, for example smtp.example.org.")] string host,
        [Description("The SMTP port, often 587.")] int port,
        [Description("The address emails come from, for example club@example.org.")] string from,
        [Description("The mail account's user name, if it needs one.")] string? userName,
        [Description("True to use TLS (most providers need it).")] bool useSsl,
        [Description("True only once the person has confirmed.")] bool confirm,
        CancellationToken ct) =>
        confirm
            ? Answer.From(await api.SaveEmailSetupAsync(new EmailSetupChange(on, host, port, from, userName, null, useSsl), ct))
            : throw new McpException("Not changed: ask the person to confirm, then call again with confirm=true.");

    [McpServerTool(Name = "send_test_email")]
    [Description("System admins: send a test email to your own address through the club's mail account, to check it works.")]
    public static async Task<EmailTestView> SendTestEmail(IClubApi api, CancellationToken ct) => Answer.From(await api.SendTestEmailAsync(ct));
}
