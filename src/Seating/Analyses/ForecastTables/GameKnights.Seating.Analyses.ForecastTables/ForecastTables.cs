using GameKnights.Seating.Contracts;
using GameKnights.SharedKernel.Options;

namespace GameKnights.Seating.Analyses.ForecastTables;

/// <summary>Forecast tables has no settings of its own.</summary>
public sealed record ForecastTablesSettings;

/// <summary>
/// Forecast tables (docs/archive/design.md, Analyses and forecasts; T109): the tables the night's table building
/// strategy gives on the ballots so far, each set beside what this draft does with that game. Nothing to
/// show when the night builds by hand. It only reports: it never changes the tables.
/// </summary>
public sealed class ForecastTables : ITableAnalysis
{
    public string Name => "ForecastTables";

    public OptionDescription Description { get; } = new(
        "Forecast tables",
        "What the tables would look like on the votes so far, under the night's strategy, beside this draft.",
        []);

    public Type SettingsType => typeof(ForecastTablesSettings);

    public IReadOnlyList<TableAnalysisLine> Analyse(TableAnalysisInput input)
    {
        if (input.Forecast is not { } forecast)
        {
            return [new TableAnalysisLine("Forecast", "Nothing to forecast: this night builds its tables by hand.")];
        }

        if (forecast.Count == 0)
        {
            return [new TableAnalysisLine("Forecast", "No game can run on the votes so far.", Warning: true)];
        }

        var lines = forecast.Select(t =>
        {
            var inDraft = input.Draft.Where(d => d.GameId == t.GameId).Sum(d => d.Seats.Count);
            var draft = input.Draft.Any(d => d.GameId == t.GameId) ? $"this draft seats {inDraft}" : "not running in this draft";
            return new TableAnalysisLine(
                $"{WarningText.Game(t.GameId)} (hosted by {WarningText.Person(t.Host)})",
                $"{t.Seats.Count} forecast ({t.MinPlayers} to {t.MaxPlayers} players); {draft}",
                t.Seats.Count < t.MinPlayers);
        }).ToList();

        var seated = forecast.SelectMany(t => t.Seats).ToHashSet();
        var unseated = input.Night.Participants.Distinct().Count(p => !seated.Contains(p));
        lines.Add(new TableAnalysisLine("Not seated in the forecast", unseated.ToString(System.Globalization.CultureInfo.InvariantCulture), unseated > 0));
        return lines;
    }
}
