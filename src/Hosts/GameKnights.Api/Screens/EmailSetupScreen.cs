using GameKnights.Api.Auth;
using GameKnights.Api.Client.Screens;
using GameKnights.Membership.Contracts;
using GameKnights.Notifications.Contracts;
using GameKnights.People.Contracts;
using GameKnights.SharedKernel;

namespace GameKnights.Api.Screens;

/// <summary>
/// The organiser sets up the club's own mail account (docs/design.md, Email: SMTP, off until it is set
/// up, in the app and never in the deployment) and sends a test email to themself. Organisers only. The
/// password is stored encrypted by Notifications and never comes back out of the API.
/// </summary>
public sealed class EmailSetupScreen(
    IEmailSetup setup,
    ISmtpSettings smtp,
    INotificationChannel channel,
    IPeopleQueries people,
    IMembershipQueries membership,
    CurrentMember current)
{
    public async Task<ApiResult<EmailSetupView>> GetAsync(CancellationToken ct)
    {
        var organiser = await OrganiserAsync(ct);
        return organiser.Ok ? ApiResult<EmailSetupView>.Success(await setup.GetAsync(ct)) : ApiResult<EmailSetupView>.Fail(organiser.Code!, organiser.Message!);
    }

    public async Task<ApiResult<EmailSetupView>> SaveAsync(EmailSetupChange change, CancellationToken ct)
    {
        var organiser = await OrganiserAsync(ct);
        if (!organiser.Ok)
        {
            return ApiResult<EmailSetupView>.Fail(organiser.Code!, organiser.Message!);
        }

        var saved = await setup.SaveAsync(change, organiser.Value, ct);
        return saved.IsSuccess ? ApiResult<EmailSetupView>.Success(saved.Value!) : OpenLinkScreen.Fail<EmailSetupView>(saved.Refusal!);
    }

    /// <summary>Send a test email to the signed-in organiser's own address through the club's account.</summary>
    public async Task<ApiResult<EmailTestView>> SendTestAsync(CancellationToken ct)
    {
        var organiser = await OrganiserAsync(ct);
        if (!organiser.Ok)
        {
            return ApiResult<EmailTestView>.Fail(organiser.Code!, organiser.Message!);
        }

        if (await smtp.GetAsync(ct) is null)
        {
            return ApiResult<EmailTestView>.Fail("email-off", "Email is off. Set up the club's mail account and switch it on first.");
        }

        var to = await people.GetNotificationsEmailAsync(organiser.Value, ct);
        if (string.IsNullOrWhiteSpace(to))
        {
            return ApiResult<EmailTestView>.Fail("no-email", "Your account has no email address to send the test to.");
        }

        try
        {
            await channel.SendAsync(new OutgoingNotification(organiser.Value, to,
                "Test email from your club",
                "This is a test. If you can read it, the club's email is set up and members will get their messages.", null), ct);
            return ApiResult<EmailTestView>.Success(new EmailTestView(to, true, $"Sent to {to}. Check that inbox, and its spam folder."));
        }
        catch (Exception e) when (e is System.Net.Mail.SmtpException or InvalidOperationException or System.Net.Sockets.SocketException or IOException)
        {
            return ApiResult<EmailTestView>.Success(new EmailTestView(to, false, $"Not sent: {e.Message} Check the server, port, user name and password with your mail provider."));
        }
    }

    private async Task<ApiResult<PersonId>> OrganiserAsync(CancellationToken ct)
    {
        if (await current.GetPersonIdAsync() is not { } me)
        {
            return ApiResult<PersonId>.Fail("sign-in-required", "Sign in as a system admin first.");
        }

        // Email setup is in the System admin area (FR-050, FR-051a; T192).
        return await membership.IsSystemAdminAsync(me, ct)
            ? ApiResult<PersonId>.Success(me)
            : ApiResult<PersonId>.Fail("not-system-admin", "Only system admins can set up the club's email.");
    }
}
