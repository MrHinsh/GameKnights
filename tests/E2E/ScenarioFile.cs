using System.Text.Json.Nodes;

namespace GameKnights.Tests.E2E;

/// <summary>
/// The scenario club (tests/assets/senario-democracy-01.json) with its one-off night moved to the first Saturday at
/// least a week after today, so tests that expect the one-off to be upcoming hold whatever the date.
/// </summary>
public static class ScenarioFile
{
    public static string Source => Path.Combine(AppContext.BaseDirectory, "assets", "senario-democracy-01.json");

    /// <summary>A copy of the scenario whose one-off falls on <paramref name="oneOff"/>, a Saturday a week or more ahead.</summary>
    public static string WithOneOffAhead(out DateOnly oneOff)
    {
        var day = DateOnly.FromDateTime(DateTime.Today).AddDays(7);
        while (day.DayOfWeek != DayOfWeek.Saturday)
        {
            day = day.AddDays(1);
        }

        oneOff = day;
        var root = JsonNode.Parse(File.ReadAllText(Source))!;
        foreach (var night in root["oneOffs"]!.AsArray())
        {
            night!["date"] = day.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        }

        var copy = Path.Combine(Path.GetTempPath(), $"bgc-scenario-{Guid.NewGuid():N}.json");
        File.WriteAllText(copy, root.ToJsonString());
        return copy;
    }
}
