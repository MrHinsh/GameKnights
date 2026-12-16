using System.Globalization;

namespace GameKnights.Membership.Contracts;

/// <summary>One pair of theme roles a page puts together: text (or a mark) on a background.</summary>
public sealed record ContrastCheckView(string What, string Foreground, string Background, double Ratio, double Needed, bool Passes);

/// <summary>A theme an organiser can choose, with its colours. Every built-in theme passes WCAG 2.2 AA:
/// a unit test checks each one, and choosing a failing theme is refused.</summary>
public sealed record ThemeChoiceView(string Theme, string Name, bool Dark, bool Current, IReadOnlyDictionary<string, string> Roles);

/// <summary>The theme settings screen: the club's theme and every theme it can choose.</summary>
public sealed record ThemeSettingsView(string ClubName, string Current, IReadOnlyList<ThemeChoiceView> Themes);

/// <summary>
/// The themes' colour roles, as <c>app.css</c> sets them (docs/archive/design.md, Layout and club theme), and the
/// contrast check every theme must pass (FR-033, FR-038). The hues for OK, warnings and errors are the
/// same in every theme; a dark theme uses lighter tints of them (FR-038). A test keeps these values and
/// <c>app.css</c> in step.
/// </summary>
public static class ClubThemes
{
    /// <summary>Normal text needs 4.5:1; large text and marks such as pill fills need 3:1.</summary>
    public const double TextAa = 4.5;
    public const double MarkAa = 3.0;

    public static IReadOnlyDictionary<string, string> Neutral { get; } = new Dictionary<string, string>
    {
        ["paper"] = "#f6f6f4", ["surface"] = "#ffffff", ["surface-2"] = "#ecece8", ["ink"] = "#1b1b1f", ["ink-muted"] = "#5c5c63",
        ["bar"] = "#23262d", ["bar-ink"] = "#ffffff", ["bar-accent"] = "#7ea6ef", ["accent"] = "#2e5aac", ["accent-ink"] = "#ffffff",
        ["accent-2"] = "#0f766e", ["accent-2-ink"] = "#ffffff", ["link"] = "#1d4fae",
        ["ok"] = "#2a7339", ["warn"] = "#8a4b00", ["warn-bg"] = "#fff3df", ["no"] = "#b42318", ["no-bg"] = "#fdecea",
    };

    public static IReadOnlyDictionary<string, string> Ssbg { get; } = new Dictionary<string, string>
    {
        ["paper"] = "#0b0b0b", ["surface"] = "#1a1a1a", ["surface-2"] = "#262626", ["ink"] = "#ffffff", ["ink-muted"] = "#bdbdbd",
        ["bar"] = "#0b0b0b", ["bar-ink"] = "#ffffff", ["bar-accent"] = "#fdb515", ["accent"] = "#fdb515", ["accent-ink"] = "#0b0b0b",
        ["accent-2"] = "#2b8fe0", ["accent-2-ink"] = "#0b0b0b", ["link"] = "#fdb515",
        ["ok"] = "#6fcf86", ["warn"] = "#f5b65a", ["warn-bg"] = "#2b2112", ["no"] = "#ff8a80", ["no-bg"] = "#2e1513",
    };

    /// <summary>Every theme by its setting name, with its display name and whether it is dark.</summary>
    public static IReadOnlyList<(string Theme, string Name, bool Dark, IReadOnlyDictionary<string, string> Roles)> All { get; } =
    [
        ("neutral", "Neutral", false, Neutral),
        ("ssbg", "SSBG", true, Ssbg),
    ];

    /// <summary>The role pairs the pages use, and the ratio each needs.</summary>
    private static readonly (string What, string Fg, string Bg, double Needed)[] Pairs =
    [
        ("Text on the page", "ink", "paper", TextAa),
        ("Text on cards", "ink", "surface", TextAa),
        ("Quiet text on the page", "ink-muted", "paper", TextAa),
        ("Quiet text on cards", "ink-muted", "surface", TextAa),
        ("Text on chips and tiles", "ink", "surface-2", TextAa),
        ("Header text", "bar-ink", "bar", TextAa),
        ("Accent text on the bar", "bar-accent", "bar", TextAa),
        ("Text on the main accent", "accent-ink", "accent", TextAa),
        ("Text on the second accent", "accent-2-ink", "accent-2", TextAa),
        ("Links on the page", "link", "paper", TextAa),
        ("Links on cards", "link", "surface", TextAa),
        ("OK on the page", "ok", "paper", TextAa),
        ("OK on cards", "ok", "surface", TextAa),
        ("OK on chips and tiles", "ok", "surface-2", TextAa),
        ("Warnings on the page", "warn", "paper", TextAa),
        ("Warnings on their panel", "warn", "warn-bg", TextAa),
        ("Errors on the page", "no", "paper", TextAa),
        ("Errors on their panel", "no", "no-bg", TextAa),
        ("1st pick mark on cards", "accent", "surface", MarkAa),
        ("2nd pick mark on cards", "accent-2", "surface", MarkAa),
    ];

    public static IReadOnlyList<ContrastCheckView> Check(IReadOnlyDictionary<string, string> roles) =>
        Pairs.Select(p =>
        {
            var ratio = Math.Round(Ratio(roles[p.Fg], roles[p.Bg]), 2);
            return new ContrastCheckView(p.What, p.Fg, p.Bg, ratio, p.Needed, ratio >= p.Needed);
        }).ToList();

    /// <summary>WCAG 2.2 contrast ratio between two #rrggbb colours.</summary>
    public static double Ratio(string a, string b)
    {
        var (la, lb) = (Luminance(a), Luminance(b));
        return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
    }

    public static double Luminance(string hex)
    {
        var h = hex.TrimStart('#');
        double Channel(int i)
        {
            var c = int.Parse(h.AsSpan(i, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture) / 255.0;
            return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        }

        return (0.2126 * Channel(0)) + (0.7152 * Channel(2)) + (0.0722 * Channel(4));
    }

    public static ThemeSettingsView Settings(string clubName, string current) => new(
        clubName,
        current,
        All.Select(t => new ThemeChoiceView(t.Theme, t.Name, t.Dark, t.Theme == current, t.Roles)).ToList());
}
