using System.Text.Json;

namespace GameKnights.Tests.Unit.Scenarios;

/// <summary>
/// tests/assets/senario-democracy-01.json holds every Monday night of 2026: the past ones in history and
/// the open one as `current`, with no gap between them.
/// </summary>
public class ScenarioNightsTests
{
    private static JsonElement Scenario()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "tests", "assets", "senario-democracy-01.json"))) dir = dir.Parent;
        Assert.NotNull(dir);
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(dir.FullName, "tests", "assets", "senario-democracy-01.json")));
        return doc.RootElement.Clone();
    }

    [Fact]
    public void Every_2026_Monday_up_to_the_current_night_is_in_the_scenario()
    {
        var root = Scenario();
        var current = DateOnly.Parse(root.GetProperty("current").GetProperty("date").GetString()!);
        var nights = root.GetProperty("history").EnumerateArray()
            .Select(n => DateOnly.Parse(n.GetProperty("date").GetString()!))
            .Where(d => d.Year == 2026).Append(current).ToHashSet();

        var first = new DateOnly(2026, 1, 1);
        while (first.DayOfWeek != DayOfWeek.Monday) first = first.AddDays(1);
        var missing = new List<DateOnly>();
        for (var d = first; d <= current; d = d.AddDays(7))
            if (!nights.Contains(d)) missing.Add(d);

        Assert.Equal(DayOfWeek.Monday, current.DayOfWeek);
        Assert.Empty(missing);
        Assert.DoesNotContain(root.GetProperty("history").EnumerateArray(), n => n.GetProperty("date").GetString() == root.GetProperty("current").GetProperty("date").GetString());
    }
}
