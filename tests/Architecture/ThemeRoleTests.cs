using System.Text.RegularExpressions;

namespace GameKnights.Tests.Architecture;

/// <summary>
/// No page names a colour or font (AGENTS.md; #113 T009): every colour and font is a theme role in
/// src/Hosts/GameKnights.Web/wwwroot/app.css, used through var(--role). Sheet view's columns use the roles the board
/// names (Nominations --accent, Voting --accent-2, Tables --surface, Useful links --bar), with no new roles.
/// </summary>
public partial class ThemeRoleTests
{
    /// <summary>Files allowed to name a colour, each with its reason.</summary>
    private static readonly Dictionary<string, string> Exempt = new(StringComparer.OrdinalIgnoreCase)
    {
        ["App.razor"] = "The document shell, not a page: the browser's theme-color meta takes a literal colour per theme.",
    };

    private static string Src()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src")))
        {
            dir = dir.Parent;
        }

        return Path.Combine(dir?.FullName ?? throw new DirectoryNotFoundException("src"), "src");
    }

    private static IEnumerable<string> Pages() =>
        Directory.GetFiles(Src(), "*.razor", SearchOption.AllDirectories)
            .Concat(Directory.GetFiles(Src(), "*.razor.css", SearchOption.AllDirectories))
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !Exempt.ContainsKey(Path.GetFileName(f)));

    /// <summary>The CSS in a file: all of a .razor.css, and only the style attributes and style blocks of a .razor.</summary>
    private static string CssOf(string file)
    {
        var text = File.ReadAllText(file);
        if (file.EndsWith(".razor.css", StringComparison.OrdinalIgnoreCase))
        {
            return text;
        }

        return string.Join('\n', StyleBlock().Matches(text).Select(m => m.Groups[1].Value)
            .Concat(StyleAttribute().Matches(text).Select(m => m.Groups[1].Value)));
    }

    [Fact]
    public void No_page_names_a_colour()
    {
        var found = Pages()
            .SelectMany(f => NamedColour().Matches(CssOf(f)).Select(m => $"{Path.GetFileName(f)}: {m.Value}"))
            .ToList();

        Assert.True(found.Count == 0, "Use a theme role from app.css (var(--…)), not a colour:\n" + string.Join('\n', found));
    }

    [Fact]
    public void No_page_names_a_font()
    {
        var found = Pages()
            .SelectMany(f => NamedFont().Matches(CssOf(f)).Select(m => $"{Path.GetFileName(f)}: {m.Value}"))
            .ToList();

        Assert.True(found.Count == 0, "Use the theme's font from app.css, not a font of the page's own:\n" + string.Join('\n', found));
    }

    [Fact]
    public void Sheet_view_columns_roles_exist_in_app_css()
    {
        var css = File.ReadAllText(Path.Combine(Src(), "Hosts", "GameKnights.Web", "wwwroot", "app.css"));

        foreach (var role in new[] { "--accent", "--accent-ink", "--accent-2", "--accent-2-ink", "--surface", "--ink", "--bar", "--bar-ink", "--line" })
        {
            Assert.Matches(new Regex($@"{Regex.Escape(role)}\s*:"), css);
        }
    }

    [GeneratedRegex(@"<style[^>]*>(.*?)</style>", RegexOptions.Singleline | RegexOptions.IgnoreCase)]
    private static partial Regex StyleBlock();

    [GeneratedRegex(@"\bstyle\s*=\s*""([^""]*)""", RegexOptions.IgnoreCase)]
    private static partial Regex StyleAttribute();

    [GeneratedRegex(@"#[0-9a-fA-F]{3,8}\b|\b(?:rgba?|hsla?|hwb|lab|lch|oklab|oklch)\s*\(|(?:^|[;{\s])(?:color|background(?:-color)?|border(?:-color)?|fill|stroke)\s*:\s*(?:red|blue|green|black|white|yellow|orange|purple|gr[ae]y|pink|brown|gold|navy)\b", RegexOptions.IgnoreCase | RegexOptions.Multiline)]
    private static partial Regex NamedColour();

    [GeneratedRegex(@"\bfont(?:-family)?\s*:[^;}""]*(?:serif|sans-serif|monospace|cursive|""[^""]+""|'[^']+'|\b[A-Z][a-z]+(?:\s[A-Z][a-z]+)*\b)", RegexOptions.None)]
    private static partial Regex NamedFont();
}
