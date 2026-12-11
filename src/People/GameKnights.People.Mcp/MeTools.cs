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
    [Description("Who you are signed in as in the board game club: your person id, your name and your role (Member or Organiser), and whether you are a system admin (who looks after the club's theme and email). Call this first to know whose nights, picks and tables the other tools act on.")]
    public static async Task<MeView> WhoAmI(IClubApi api, CancellationToken ct) => Answer.From(await api.GetMeAsync(ct));

    [McpServerTool(Name = "get_my_account", ReadOnly = true, Idempotent = true)]
    [Description("Your account in the club (My account): your display name, the email you sign in with, and your BoardGameGeek username if you set one.")]
    public static async Task<MyAccountView> GetMyAccount(IClubApi api, CancellationToken ct) => Answer.From(await api.GetMyAccountAsync(ct));

    [McpServerTool(Name = "set_my_account", Idempotent = true)]
    [Description("Change your display name and your BoardGameGeek username. Give both: the name you want (1 to 40 characters, not used by anyone else in the club) and the BGG username, or an empty BGG username to clear it. The Board Game Arena username (for planning online games) is optional: leave it out to keep it, or give an empty one to clear it. Your sign-in email cannot be changed here.")]
    public static async Task<MyAccountView> SetMyAccount(
        IClubApi api,
        [Description("Your display name.")] string name,
        [Description("Your BoardGameGeek username; empty to clear it.")] string? bggUsername,
        CancellationToken ct,
        [Description("Your Board Game Arena username; leave out to keep it, empty to clear it.")] string? bgaUsername = null) =>
        Answer.From(await api.SaveMyAccountAsync(new MyAccountChange(name, bggUsername, bgaUsername), ct));
}
