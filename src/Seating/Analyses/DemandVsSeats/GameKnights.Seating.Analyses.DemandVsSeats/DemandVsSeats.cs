using GameKnights.Seating.Contracts;
using GameKnights.SharedKernel.Options;

namespace GameKnights.Seating.Analyses.DemandVsSeats;

/// <summary>Demand vs seats has no settings of its own.</summary>
public sealed record DemandVsSeatsSettings;

/// <summary>
/// Demand vs seats (docs/archive/design.md, Analyses and forecasts; T109): for each offered game, how many people
/// want it (ranked 1st, 2nd or 3rd, or ticked OK) against the seats the draft gives it and the game's
/// player limits. A game with more 1st choices than seats, or none running with people wanting it, is
/// marked. It only reports: it never changes the tables.
/// </summary>
public sealed class DemandVsSeats : ITableAnalysis
{
    public string Name => "DemandVsSeats";

    public OptionDescription Description { get; } = new(
        "Demand vs seats",
        "For each game, how many people want it against the seats this draft gives it.",
        []);

    public Type SettingsType => typeof(DemandVsSeatsSettings);

    public IReadOnlyList<TableAnalysisLine> Analyse(TableAnalysisInput input)
    {
        var ballots = input.Night.Ballots;
        return input.Night.Offers
            .GroupBy(o => o.GameId)
            .Select(g =>
            {
                var game = g.Key;
                int At(int place) => ballots.Count(b => b.PlaceOf(game) == place);
                var ok = ballots.Count(b => b.Ok.Contains(game) && b.PlaceOf(game) is null);
                var tables = input.Draft.Where(t => t.GameId == game).ToList();
                // Seats for players other than the host: what the draft can still give the people who want it.
                var seats = tables.Sum(t => Math.Max(t.MaxPlayers - 1, 0));
                var min = g.Min(o => o.MinPlayers);
                var max = g.Max(o => o.MaxPlayers);
                var wanted = At(0) + At(1) + At(2);
                var value = $"1st {At(0)} · 2nd {At(1)} · 3rd {At(2)} · OK {ok}; "
                    + (tables.Count == 0 ? "not running in this draft" : $"{tables.Count} {(tables.Count == 1 ? "table" : "tables")}, {seats} seats besides the {(tables.Count == 1 ? "host" : "hosts")}")
                    + $" ({min} to {max} players)";
                var warning = (tables.Count > 0 && At(0) > seats) || (tables.Count == 0 && At(0) > 0);
                return (Points: input.Night.Points.For(game, ballots), Wanted: wanted, Line: new TableAnalysisLine(WarningText.Game(game), value, warning));
            })
            .OrderByDescending(x => x.Points)
            .ThenByDescending(x => x.Wanted)
            .ThenBy(x => x.Line.Label, StringComparer.Ordinal)
            .Select(x => x.Line)
            .ToList();
    }
}
