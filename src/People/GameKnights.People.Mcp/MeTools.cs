using GameKnights.People.Contracts;
using System.ComponentModel;
using GameKnights.Api.Client;
using GameKnights.Api.Client.Screens;
using ModelContextProtocol.Server;

namespace GameKnights.People.Mcp;

/// <summary>People's journeys for an AI assistant: who the signed-in person is.</summary>
[McpServerToolType]
public sealed class MeTools
{
    [McpServerTool(Name = "who_am_i", ReadOnly = true, Idempotent = true)]
    [Description("Who you are signed in as in the board game club: your person id, your name and your role (Member or Organiser), whether you are a system admin (who looks after the club's theme and email), how you sign in (read only, for example Google and your email; never changed on the site) and your notifications email, where the club's emails go (none means no emails). Call this first to know whose nights, picks and tables the other tools act on.")]
    public static async Task<MeView> WhoAmI(IClubApi api, CancellationToken ct) => Answer.From(await api.GetMeAsync(ct));

    [McpServerTool(Name = "get_my_account", ReadOnly = true, Idempotent = true)]
    [Description("Your account in the club (My account): your display name, the email you sign in with, your BoardGameGeek username if you set one, and democracyView: the view Democracy nights open in for you (SheetView or NightPage; empty means the club's Default view).")]
    public static async Task<MyAccountView> GetMyAccount(IClubApi api, CancellationToken ct) => Answer.From(await api.GetMyAccountAsync(ct));

    [McpServerTool(Name = "set_my_account", Idempotent = true)]
    [Description("Change your display name and your BoardGameGeek username. Give both: the name you want (1 to 40 characters, not used by anyone else in the club) and the BGG username, or an empty BGG username to clear it. The Board Game Arena username (for planning online games) is optional: leave it out to keep it, or give an empty one to clear it. democracyView (SheetView or NightPage) is optional: leave it out to keep it. Your sign-in email cannot be changed here.")]
    public static async Task<MyAccountView> SetMyAccount(
        IClubApi api,
        [Description("Your display name.")] string name,
        [Description("Your BoardGameGeek username; empty to clear it.")] string? bggUsername,
        CancellationToken ct,
        [Description("Your Board Game Arena username; leave out to keep it, empty to clear it.")] string? bgaUsername = null,
        [Description("The view Democracy nights open in for you: SheetView or NightPage; leave out to keep it.")] DemocracyView? democracyView = null)
    {
        var saved = Answer.From(await api.SaveMyAccountAsync(new MyAccountChange(name, bggUsername, bgaUsername), ct));
        if (democracyView is not { } view)
        {
            return saved;
        }

        Answer.From(await api.SetMyDemocracyViewAsync(view, ct));
        return saved with { DemocracyView = view };
    }

    [McpServerTool(Name = "set_my_democracy_view", Idempotent = true)]
    [Description("Choose the view Democracy nights open in for you: SheetView (laid out like the club's sign-up sheet) or NightPage (the app's night page). Just for you: nobody else's view changes. Until you choose, nights open in the club's Default view (get_club_defaults).")]
    public static async Task<bool> SetMyDemocracyView(
        IClubApi api,
        [Description("SheetView or NightPage.")] DemocracyView view,
        CancellationToken ct) =>
        Answer.From(await api.SetMyDemocracyViewAsync(view, ct));

    [McpServerTool(Name = "set_notifications_email", Idempotent = true)]
    [Description("Set, change or clear your notifications email: where the club's emails go, separate from how you sign in. Give an address like name@example.com, or an empty one to clear it; with none you get no emails from the club. It is stored as entered. Which emails you get is set in Notifications.")]
    public static async Task<MyAccountView> SetNotificationsEmail(
        IClubApi api,
        [Description("The email address the club's emails go to; empty to have none.")] string? email,
        CancellationToken ct) =>
        Answer.From(await api.SetNotificationsEmailAsync(new NotificationsEmailChange(email), ct));
}
