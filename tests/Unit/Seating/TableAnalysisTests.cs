using GameKnights.Seating.Analyses.DemandVsSeats;
using GameKnights.Seating.Analyses.ForecastTables;
using GameKnights.Seating.Contracts;
using GameKnights.Seating.TableBuilding.Borda;
using GameKnights.SharedKernel;

namespace GameKnights.Tests.Unit.Seating;

/// <summary>The table analyses Demand vs seats and Forecast tables (FR-041, T109).</summary>
public class TableAnalysisTests
{
    private static readonly GameId Ark = GameId.New(), Azul = GameId.New();
    private static readonly PersonId Rachel = PersonId.New(), Lorna = PersonId.New();
    private static readonly PersonId Ann = PersonId.New(), Ben = PersonId.New(), Cat = PersonId.New(), Dan = PersonId.New();

    private static TableBuildingInput Night(params VoterBallot[] ballots) => new(
        [new(Guid.NewGuid(), Ark, Rachel, 2, 3, false), new(Guid.NewGuid(), Azul, Lorna, 2, 4, false)],
        ballots,
        [Rachel, Lorna, Ann, Ben, Cat, Dan],
        [],
        null,
        new PointsPerRank());

    [Fact]
    public void Demand_vs_seats_counts_each_place_and_OK_against_the_seats_the_draft_gives()
    {
        var night = Night(
            new VoterBallot(Ann, [Ark, Azul], []),
            new VoterBallot(Ben, [Ark], [Azul]),
            new VoterBallot(Cat, [Ark], []),
            new VoterBallot(Dan, [Azul], [Ark]));
        TableDto[] draft = [new(1, Ark, Rachel, 2, 3, [Ann, Ben])];

        var lines = new DemandVsSeats().Analyse(new TableAnalysisInput(night, draft, null));

        var ark = Assert.Single(lines, l => l.Label == WarningText.Game(Ark));
        Assert.Equal("1st 3 · 2nd 0 · 3rd 0 · OK 1; 1 table, 2 seats besides the host (2 to 3 players)", ark.Value);
        Assert.True(ark.Warning); // three want it first, two seats
        var azul = Assert.Single(lines, l => l.Label == WarningText.Game(Azul));
        Assert.StartsWith("1st 1 · 2nd 1 · 3rd 0 · OK 1; not running in this draft", azul.Value, StringComparison.Ordinal);
        Assert.True(azul.Warning); // wanted first and not running
        Assert.Equal(WarningText.Game(Ark), lines[0].Label); // most points first
    }

    /// <summary>#113 (FR-018, FR-021): a choice counts as the place it holds, whatever is empty before it, and any game is a wish for no game in particular.</summary>
    [Fact]
    public void Demand_vs_seats_counts_a_lone_3rd_as_a_3rd_and_any_game_for_no_game()
    {
        var none = new GameId(Guid.Empty);
        var night = Night(
            new VoterBallot(Ann, [none, none, Ark], []),
            new VoterBallot(Ben, [none, Azul], []),
            new VoterBallot(Cat, [], [], AnyGame: true));

        var lines = new DemandVsSeats().Analyse(new TableAnalysisInput(night, [], null));

        Assert.Equal(2, lines.Count);
        var ark = Assert.Single(lines, l => l.Label == WarningText.Game(Ark));
        Assert.StartsWith("1st 0 · 2nd 0 · 3rd 1 · OK 0;", ark.Value, StringComparison.Ordinal);
        var azul = Assert.Single(lines, l => l.Label == WarningText.Game(Azul));
        Assert.StartsWith("1st 0 · 2nd 1 · 3rd 0 · OK 0;", azul.Value, StringComparison.Ordinal);
        Assert.All(lines, l => Assert.False(l.Warning)); // nobody wants either first
    }

    [Fact]
    public void Forecast_tables_runs_the_nights_strategy_and_sets_it_beside_the_draft()
    {
        var night = Night(
            new VoterBallot(Ann, [Ark], []),
            new VoterBallot(Ben, [Ark], []),
            new VoterBallot(Cat, [Azul], []),
            new VoterBallot(Dan, [Azul], []));
        var forecast = new Borda().Propose(night).Tables;
        TableDto[] draft = [new(1, Ark, Rachel, 2, 3, [Ann])];

        var lines = new ForecastTables().Analyse(new TableAnalysisInput(night, draft, forecast));

        Assert.Contains(lines, l => l.Label.StartsWith(WarningText.Game(Ark), StringComparison.Ordinal) && l.Value.EndsWith("this draft seats 1", StringComparison.Ordinal));
        Assert.Contains(lines, l => l.Label.StartsWith(WarningText.Game(Azul), StringComparison.Ordinal) && l.Value.EndsWith("not running in this draft", StringComparison.Ordinal));
        Assert.Contains(lines, l => l.Label == "Not seated in the forecast");
    }

    [Fact]
    public void Forecast_tables_has_nothing_to_forecast_when_the_night_builds_by_hand()
    {
        var line = Assert.Single(new ForecastTables().Analyse(new TableAnalysisInput(Night(), [], null)));
        Assert.Contains("by hand", line.Value, StringComparison.Ordinal);
    }

    [Fact]
    public void Forecast_tables_warns_when_no_game_can_run_on_the_votes_so_far()
    {
        var line = Assert.Single(new ForecastTables().Analyse(new TableAnalysisInput(Night(), [], [])));
        Assert.True(line.Warning);
    }
}
