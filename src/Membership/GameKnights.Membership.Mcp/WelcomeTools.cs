using System.ComponentModel;
using GameKnights.Api.Client;
using GameKnights.Membership.Contracts;
using ModelContextProtocol.Server;

namespace GameKnights.Membership.Mcp;

/// <summary>The public welcome page's text and links (FR-001e), for an AI assistant. Anyone reads them; organisers change them.</summary>
[McpServerToolType]
public sealed class WelcomeTools
{
    [McpServerTool(Name = "get_welcome_content", ReadOnly = true, Idempotent = true)]
    [Description("The club's public welcome page: the club's name, usual night, times and venue (from the club defaults), cost (what a night costs, shown as a fact, e.g. \"Free\") and mapLink (the venue's map, shown as Map), both empty when not set, currentNightDate (the date of the club's current night, the only thing a visitor sees of the nights; missing when no night is coming up), the welcome text as markdown (isDefault is true while the club shows the starting text) and its links in order (label and address). The text before the first \"## \" heading is the opening line; each \"## \" heading starts a card; the first link is the How to join button.")]
    public static async Task<WelcomeView> GetWelcomeContent(IClubApi api, CancellationToken ct) => Answer.From(await api.GetWelcomeAsync(includeCurrentNight: true, ct));

    [McpServerTool(Name = "set_welcome_content", Idempotent = true)]
    [Description("Organisers: save the public welcome page's text (markdown: paragraphs, \"## \" headings for cards, lists, **bold**, *italic*, [links](https://…); no HTML) and its links in order, each a label and an address (https://, http:// or mailto:). Saves both as given, so read them with get_welcome_content first and change only what the person asked for. Empty markdown shows the starting text. cost (up to 80 characters, e.g. \"Free\") and mapLink (an https:// or http:// address) are optional: leave them out to keep what is saved, or pass empty to clear.")]
    public static async Task<WelcomeView> SetWelcomeContent(IClubApi api, string markdown, IReadOnlyList<WelcomeLink> links, CancellationToken ct, string? cost = null, string? mapLink = null) =>
        Answer.From(await api.SaveWelcomeAsync(new WelcomeContentInput(markdown, links, cost, mapLink), includeCurrentNight: true, ct));
}
