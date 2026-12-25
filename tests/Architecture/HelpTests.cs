using System.Text.RegularExpressions;

namespace GameKnights.Tests.Architecture;

/// <summary>
/// Help on every screen (FR-033a, T153; docs/archive/design.md, Help throughout): every routable page carries the
/// shared help block, <c>&lt;p class="help" role="note"&gt;&lt;strong&gt;Help:&lt;/strong&gt; …&lt;/p&gt;</c>,
/// in plain language: what the page is for, what to do next and what each choice means.
/// </summary>
public partial class HelpTests
{
    /// <summary>Pages that show nothing of their own, each with its reason.</summary>
    private static readonly Dictionary<string, string> PagesWithoutHelp = new()
    {
        ["Seating.razor"] = "The old seating address: it only redirects to Build tables, which has help.",
        ["OldChannels.razor"] = "The old Notifications address (/me/channels): it only redirects to /me/emails, which has help.",
        ["HostCall.razor"] = "The old hosting address: it only goes to the night's page, which has help (T231).",
        ["LinkHostCall.razor"] = "The old hosting address through the club link: it only goes to the night's page, which has help (T231).",
    };

    /// <summary>
    /// Views with no route of their own that stand in for a page, so carry the page's help themselves: Sheet view (#113,
    /// FR-012) is the Night page laid out as the sign-up sheet, shown inside /n/{link}/nights/{id}.
    /// </summary>
    private static readonly string[] PageParts =
    [
        "Selection/Modes/Democracy/GameKnights.Selection.Modes.Democracy.Razor/SheetView.razor",
    ];

    public static TheoryData<string> Pages()
    {
        var src = Path.Combine(RepositoryRoot(), "src");
        var pages = Directory.GetFiles(src, "*.razor", SearchOption.AllDirectories)
            .Where(f => !f.Split(Path.DirectorySeparatorChar).Any(p => p is "bin" or "obj"))
            .Where(f => PageDirective().IsMatch(File.ReadAllText(f)))
            .Select(f => Path.GetRelativePath(src, f).Replace('\\', '/'));
        return [.. pages.Concat(PageParts)];
    }

    [Theory]
    [MemberData(nameof(Pages))]
    public void Every_page_has_plain_language_help(string page)
    {
        if (PagesWithoutHelp.ContainsKey(Path.GetFileName(page)))
        {
            return;
        }

        var text = File.ReadAllText(Path.Combine(RepositoryRoot(), "src", page));
        var help = HelpBlock().Match(text);
        Assert.True(help.Success, $"{page} has no help block (<p class=\"help\" role=\"note\"><strong>Help:</strong> …</p>).");
        Assert.True(help.Groups["text"].Value.Trim().Length >= 40, $"{page}: the help is too short to say what the page is for.");
    }

    [GeneratedRegex(@"(?m)^@page\s")]
    private static partial Regex PageDirective();

    [GeneratedRegex(@"<p(?=[^>]*\sclass=""(?:[^""]*\s)?help[\s""])(?=[^>]*\srole=""note"")[^>]*>\s*<strong>Help:</strong>(?<text>.*?)</p>", RegexOptions.Singleline)]
    private static partial Regex HelpBlock();

    internal static string RepositoryRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "GameKnights.slnx")))
            {
                return dir.FullName;
            }
        }

        throw new InvalidOperationException("Can't find the repository root (GameKnights.slnx).");
    }
}
