using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace GameKnights.Membership.Contracts;

/// <summary>One link on the public welcome page (FR-001e): what it says and where it goes.</summary>
public sealed record WelcomeLink(string Label, string Address);

/// <summary>
/// The public welcome page's text and links (FR-001e, T246; boards 23 and 23b), edited by organisers in Club
/// settings. The text is markdown: what comes before the first "## " heading is the welcome's opening line,
/// and each "## " heading starts a card. The first link is the How to join button; Find us lists them all.
/// </summary>
public static class WelcomeContent
{
    public const int MaxMarkdown = 8000;
    public const int MaxLinks = 20;
    public const int MaxLabel = 80;
    public const int MaxAddress = 400;

    /// <summary>What a club shows until an organiser writes its own (FR-001d's words).</summary>
    public const string DefaultMarkdown = """
        Sign up for game night and pick the games you'd like to play. No account needed.

        ## How to join

        1. **Find the link.** The organisers share the club's link in the WhatsApp group. It stays the same unless they reset it.
        2. **Add your name.** Open it, add your name and pick the games you'd like to play.
        3. **Find your table.** When the tables are ready, open the same link to see where you're sitting.

        ## How a night works

        Sign up and say which games you'd like to play, 1st, 2nd and 3rd. The games with the most points get tables, and you're seated at the one you wanted most where there's room.
        """;

    /// <summary>The public welcome from the club's settings, the same wherever it is given; the current night's date only when asked for.</summary>
    public static async Task<WelcomeView> WelcomeAsync(ClubSettingsDto s, bool includeCurrentNight, IClubCurrentNight currentNight, CancellationToken ct) => new(
        string.IsNullOrWhiteSpace(s.Name) ? "Game night" : s.Name, s.Venue, s.MeetingDay, s.StartTime, s.ClosingTime,
        string.IsNullOrWhiteSpace(s.WelcomeMarkdown) ? DefaultMarkdown : s.WelcomeMarkdown,
        s.WelcomeLinks ?? [], IsDefault: string.IsNullOrWhiteSpace(s.WelcomeMarkdown), Cost: s.Cost ?? "", MapLink: s.MapLink ?? "",
        CurrentNightDate: includeCurrentNight ? await currentNight.GetCurrentNightDateAsync(ct) : null);

    /// <summary>Why the content can't be saved, or null when it can.</summary>
    public static string? Problem(string? markdown, IReadOnlyList<WelcomeLink>? links)
    {
        if (markdown is { Length: > MaxMarkdown })
        {
            return $"The welcome text is too long: keep it under {MaxMarkdown} characters.";
        }

        if (links is null)
        {
            return null;
        }

        if (links.Count > MaxLinks)
        {
            return $"The welcome page can have at most {MaxLinks} links.";
        }

        foreach (var l in links)
        {
            if (string.IsNullOrWhiteSpace(l.Label) || l.Label.Trim().Length > MaxLabel || l.Label.IndexOfAny(['\t', '\r', '\n']) >= 0)
            {
                return $"Each link needs a label of up to {MaxLabel} characters on one line.";
            }

            if (!IsSafeAddress(l.Address?.Trim()))
            {
                return $"\"{l.Label.Trim()}\" needs a web address (https://…) or an email address (mailto:…).";
            }
        }

        return null;
    }

    public const int MaxCost = 80;

    /// <summary>Why the club's cost or map link can't be saved, or null when they can. Both are optional.</summary>
    public static string? FactsProblem(string? cost, string? mapLink)
    {
        if (cost is { } c && (c.Trim().Length > MaxCost || c.IndexOfAny(['\t', '\r', '\n']) >= 0))
        {
            return $"Cost is up to {MaxCost} characters on one line.";
        }

        if (!string.IsNullOrWhiteSpace(mapLink) && !IsWebAddress(mapLink.Trim()))
        {
            return "The map link needs a web address (https://…).";
        }

        return null;
    }

    /// <summary>A web (http, https) address only.</summary>
    public static bool IsWebAddress(string? address) =>
        IsSafeAddress(address) && Uri.TryCreate(address, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp);

    /// <summary>A web (http, https) or mail (mailto) address; nothing else is ever linked.</summary>
    public static bool IsSafeAddress(string? address) =>
        address is { Length: > 0 and <= MaxAddress }
        && address.IndexOfAny(['\t', '\r', '\n', ' ', '"', '<', '>']) < 0
        && Uri.TryCreate(address, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp || (uri.Scheme == Uri.UriSchemeMailto && address.Length > 7));

    /// <summary>The links as stored: one per line, the label, a tab, then the address.</summary>
    public static string Store(IEnumerable<WelcomeLink> links) =>
        string.Join("\n", links.Select(l => $"{l.Label.Trim()}\t{l.Address.Trim()}"));

    public static IReadOnlyList<WelcomeLink> Read(string? stored) =>
        string.IsNullOrEmpty(stored) ? [] :
        stored.Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.Split('\t', 2))
            .Where(p => p.Length == 2)
            .Select(p => new WelcomeLink(p[0], p[1]))
            .ToList();
}

/// <summary>
/// Turns the welcome text's markdown into HTML that is safe to show: every character typed is encoded, so
/// no HTML gets through; only paragraphs, ### headings, lists, **bold**, *italic* and [links](https://…)
/// are made, and a link is made only to a web or mail address.
/// </summary>
public static partial class WelcomeMarkdown
{
    public sealed record Section(string Heading, string Html);

    /// <summary>The opening text (before the first "## " heading) and each section after it.</summary>
    public static (string IntroHtml, IReadOnlyList<Section> Sections) Split(string? markdown)
    {
        var intro = new List<string>();
        var sections = new List<(string Heading, List<string> Lines)>();
        foreach (var raw in (markdown ?? "").Replace("\r\n", "\n").Split('\n'))
        {
            if (raw.StartsWith("## ", StringComparison.Ordinal))
            {
                sections.Add((raw[3..].Trim(), []));
            }
            else if (sections.Count == 0)
            {
                intro.Add(raw);
            }
            else
            {
                sections[^1].Lines.Add(raw);
            }
        }

        return (ToHtml(string.Join("\n", intro)), sections.Select(s => new Section(s.Heading, ToHtml(string.Join("\n", s.Lines)))).ToList());
    }

    public static string ToHtml(string? markdown)
    {
        var html = new StringBuilder();
        var paragraph = new List<string>();
        string? list = null;

        void EndParagraph()
        {
            if (paragraph.Count > 0)
            {
                html.Append("<p>").Append(Inline(string.Join(" ", paragraph))).Append("</p>");
                paragraph.Clear();
            }
        }

        void EndList()
        {
            if (list is not null)
            {
                html.Append("</").Append(list).Append('>');
                list = null;
            }
        }

        foreach (var raw in (markdown ?? "").Replace("\r\n", "\n").Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0)
            {
                EndParagraph();
                EndList();
                continue;
            }

            if (Heading().Match(line) is { Success: true } h)
            {
                EndParagraph();
                EndList();
                html.Append("<h3>").Append(Inline(h.Groups[1].Value)).Append("</h3>");
                continue;
            }

            var bullet = Bullet().Match(line);
            var number = bullet.Success ? Match.Empty : Numbered().Match(line);
            if (bullet.Success || number.Success)
            {
                EndParagraph();
                var kind = bullet.Success ? "ul" : "ol";
                if (list != kind)
                {
                    EndList();
                    html.Append('<').Append(kind).Append('>');
                    list = kind;
                }

                html.Append("<li>").Append(Inline((bullet.Success ? bullet : number).Groups[1].Value)).Append("</li>");
                continue;
            }

            if (list is not null)
            {
                EndList();
            }

            paragraph.Add(line);
        }

        EndParagraph();
        EndList();
        return html.ToString();
    }

    /// <summary>Encodes the text first, then makes links, bold and italic from the encoded text.</summary>
    private static string Inline(string text)
    {
        var encoded = WebUtility.HtmlEncode(text);
        encoded = Link().Replace(encoded, m =>
        {
            var address = WebUtility.HtmlDecode(m.Groups[2].Value);
            return WelcomeContent.IsSafeAddress(address)
                ? $"<a href=\"{WebUtility.HtmlEncode(address)}\">{m.Groups[1].Value}</a>"
                : m.Groups[1].Value;
        });
        encoded = Bold().Replace(encoded, "<strong>$1</strong>");
        return Italic().Replace(encoded, "<em>$1</em>");
    }

    [GeneratedRegex(@"^#{1,6}\s+(.+)$")]
    private static partial Regex Heading();

    [GeneratedRegex(@"^[-*]\s+(.+)$")]
    private static partial Regex Bullet();

    [GeneratedRegex(@"^\d{1,3}[.)]\s+(.+)$")]
    private static partial Regex Numbered();

    [GeneratedRegex(@"\[([^\]]+)\]\(([^)\s]+)\)")]
    private static partial Regex Link();

    [GeneratedRegex(@"\*\*(.+?)\*\*")]
    private static partial Regex Bold();

    [GeneratedRegex(@"(?<![\w*])\*(?!\s)(.+?)(?<!\s)\*(?![\w*])")]
    private static partial Regex Italic();
}
