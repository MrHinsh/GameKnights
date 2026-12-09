using System.Text.RegularExpressions;
using GameKnights.Membership.Contracts;

namespace GameKnights.Tests.Unit.Membership;

/// <summary>
/// FR-033, FR-038 (T099, T180): every theme passes the WCAG AA contrast check, OK, warnings and errors
/// included on each theme's own backgrounds, and the checked colours are the ones app.css uses.
/// </summary>
public class ClubThemeContrastTests
{
    [Fact]
    public void The_contrast_ratio_follows_WCAG()
    {
        Assert.Equal(21, ClubThemes.Ratio("#000000", "#ffffff"), 2);
        Assert.Equal(1, ClubThemes.Ratio("#777777", "#777777"), 2);
    }

    public static TheoryData<string> Themes() => new(ClubThemes.All.Select(t => t.Theme));

    /// <summary>Themes are built into the app: this check, over every theme, fails the build if one fails AA.</summary>
    [Theory]
    [MemberData(nameof(Themes))]
    public void Every_theme_passes_AA(string theme)
    {
        var roles = ClubThemes.All.Single(t => t.Theme == theme).Roles;
        var failed = ClubThemes.Check(roles).Where(c => !c.Passes).Select(c => $"{c.What} {c.Ratio}:1").ToList();
        Assert.True(failed.Count == 0, $"{theme} fails: {string.Join(", ", failed)}");
    }

    [Fact]
    public void A_dark_theme_lightens_the_status_colours()
    {
        foreach (var role in new[] { "ok", "warn", "no" })
        {
            Assert.True(ClubThemes.Luminance(ClubThemes.Ssbg[role]) > ClubThemes.Luminance(ClubThemes.Neutral[role]), role);
        }
    }

    [Theory]
    [InlineData("neutral", ":root {")]
    [InlineData("ssbg", "[data-theme=\"ssbg\"] {")]
    public void The_checked_colours_are_the_ones_app_css_uses(string theme, string selector)
    {
        var css = File.ReadAllText(Path.Combine(Repo(), "src", "Hosts", "GameKnights.Web", "wwwroot", "app.css"));
        var start = css.IndexOf(selector, StringComparison.Ordinal);
        var block = css[start..css.IndexOf('}', start)];
        foreach (var (role, colour) in ClubThemes.All.Single(t => t.Theme == theme).Roles)
        {
            var m = Regex.Match(block, $@"--{Regex.Escape(role)}:\s*(#[0-9a-fA-F]{{6}})");
            Assert.True(m.Success, $"app.css {theme} has no --{role}");
            Assert.Equal(colour, m.Groups[1].Value, ignoreCase: true);
        }
    }

    private static string Repo()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "GameKnights.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new DirectoryNotFoundException("The repository root.");
    }
}
