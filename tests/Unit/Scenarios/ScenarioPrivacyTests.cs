using System.Text.Json;
using System.Text.RegularExpressions;

namespace GameKnights.Tests.Unit.Scenarios;

/// <summary>
/// tests/assets/senario-democracy-01.json is public: it names no real person. Every person in it is a made-up
/// name from the people map, and no real name the map holds (private/club-import/people-map.json, git-ignored)
/// appears in any of its strings. Where the private map is absent (a fresh clone), only the first check runs.
/// </summary>
public class ScenarioPrivacyTests
{
    private static string? RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "tests", "assets", "senario-democracy-01.json"))) dir = dir.Parent;
        return dir?.FullName;
    }

    private static string Key(string s) => Regex.Replace(Regex.Replace(s, @"[^\p{L}\p{N} ]", ""), @"\s+", " ").Trim().ToLowerInvariant();

    private static IEnumerable<string> Persons(JsonElement root)
    {
        foreach (var m in root.GetProperty("members").EnumerateArray()) yield return m.GetString()!;
        foreach (var n in root.GetProperty("history").EnumerateArray())
        {
            foreach (var t in n.GetProperty("tables").EnumerateArray())
            {
                if (t.TryGetProperty("host", out var h) && h.ValueKind == JsonValueKind.String) yield return h.GetString()!;
                foreach (var p in t.GetProperty("players").EnumerateArray()) if (p.ValueKind == JsonValueKind.String) yield return p.GetString()!;
            }
            if (n.TryGetProperty("nominations", out var noms)) foreach (var x in noms.EnumerateArray()) yield return x.GetProperty("host").GetString()!;
            if (n.TryGetProperty("ballots", out var bs)) foreach (var x in bs.EnumerateArray()) yield return x.GetProperty("voter").GetString()!;
        }
        if (root.TryGetProperty("current", out var c))
        {
            yield return c.GetProperty("organiser").GetString()!;
            foreach (var h in c.GetProperty("hosts").EnumerateArray()) yield return h.GetProperty("name").GetString()!;
            foreach (var b in c.GetProperty("ballots").EnumerateArray()) yield return b.GetProperty("voter").GetString()!;
        }
    }

    private static IEnumerable<string> Strings(JsonElement e)
    {
        switch (e.ValueKind)
        {
            case JsonValueKind.String: yield return e.GetString()!; break;
            case JsonValueKind.Array: foreach (var x in e.EnumerateArray()) foreach (var s in Strings(x)) yield return s; break;
            case JsonValueKind.Object:
                foreach (var p in e.EnumerateObject()) { yield return p.Name; foreach (var s in Strings(p.Value)) yield return s; }
                break;
        }
    }

    [Fact]
    public void The_scenario_names_no_real_person()
    {
        var repo = RepoRoot();
        Assert.NotNull(repo);
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(repo, "tests", "assets", "senario-democracy-01.json")));
        var root = doc.RootElement;

        var members = root.GetProperty("members").EnumerateArray().Select(m => m.GetString()!).ToHashSet();
        Assert.All(Persons(root), p => Assert.Contains(p, members));
        Assert.False(root.TryGetProperty("bggUsernames", out _));

        var mapFile = Path.Combine(repo, "private", "club-import", "people-map.json");
        if (!File.Exists(mapFile)) return;
        using var map = JsonDocument.Parse(File.ReadAllText(mapFile));
        var people = map.RootElement.GetProperty("people").EnumerateArray().ToList();
        var made = people.Select(p => p.GetProperty("name").GetString()!).ToHashSet();
        // Every member is a made-up name the map gives.
        Assert.All(members, m => Assert.Contains(m, made));

        var madeKeys = made.Select(Key).ToHashSet();
        var real = people
            .Where(p => p.TryGetProperty("real", out var r) && r.ValueKind == JsonValueKind.String)
            .Select(p => Key(p.GetProperty("real").GetString()!))
            .Where(k => k.Length > 0 && !madeKeys.Contains(k))
            .ToHashSet();

        var strings = Strings(root).Select(Key).ToHashSet();
        // A whole string that is a real name; and a two-word real name ("first initial") anywhere inside a string.
        var hits = real.Count(r => strings.Contains(r) || (r.Contains(' ') && strings.Any(s => $" {s} ".Contains($" {r} "))));
        Assert.True(hits == 0, $"{hits} real names from the people map appear in the scenario.");
    }
}
