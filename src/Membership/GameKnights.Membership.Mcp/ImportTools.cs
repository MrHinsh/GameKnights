using System.ComponentModel;
using GameKnights.Api.Client;
using GameKnights.Api.Client.Screens;
using ModelContextProtocol.Server;

namespace GameKnights.Membership.Mcp;

/// <summary>The club import (contracts/club-import.md) for an AI assistant: a dry run first, then confirm.</summary>
[McpServerToolType]
public sealed class ImportTools
{
    [McpServerTool(Name = "import_club_data", Destructive = false)]
    [Description("Organisers: bring a club data file (JSON with club, members, games, history and current, as in contracts/club-import.md) into the club, adding only what is missing. It never changes accounts, roles, the club link or anything already there; importing the same file twice adds nothing. Without confirm it is a dry run: it returns what it would add and skip, kind by kind, with warnings, and changes nothing. Show the person that summary and call again with confirm=true to import. The file's club settings are applied only with applyClubSettings=true. Refused for anyone who is not an organiser.")]
    public static async Task<ImportSummaryView> ImportClubData(
        IClubApi api,
        [Description("The whole club data file, as JSON text.")] string fileJson,
        [Description("True to import; false (the default) for a dry run that changes nothing.")] bool confirm = false,
        [Description("True to also apply the file's club settings (name, venue, day, times, tables...); off by default.")] bool applyClubSettings = false,
        CancellationToken ct = default) =>
        Answer.From(await api.ImportClubDataAsync(fileJson, dryRun: !confirm, applyClubSettings, ct));

    [McpServerTool(Name = "get_last_club_import", ReadOnly = true)]
    [Description("Organisers: the last club import you ran since the site started: running, done with what it added and skipped, or failed with why. Use it when import_club_data was cut off: the import carries on to the end regardless.")]
    public static async Task<ImportRunView> GetLastClubImport(IClubApi api, CancellationToken ct = default) =>
        Answer.From(await api.GetLastImportAsync(ct));
}
