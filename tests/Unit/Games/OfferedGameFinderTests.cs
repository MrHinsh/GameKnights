using GameKnights.Api.Client.Screens;
using GameKnights.Library.Contracts;
using GameKnights.Selection.Contracts;

namespace GameKnights.Tests.Unit.Games;

/// <summary>FR-018a: search, filters (several of each) and sort for the offered games.</summary>
public class OfferedGameFinderTests
{
    private static OfferedGameView Game(string name, decimal weight, string host, string[] mechanisms, params string[] pickers) =>
        new(new GameView(Guid.NewGuid(), 1, name, null, 1, 4, null, 60, weight, 7m, mechanisms, null),
            [host], pickers.Length, true, pickers.Select((p, i) => new PickerView(p, i + 1)).ToList());

    private static readonly OfferedGameView[] Games =
    [
        Game("Azul", 1.8m, "Dana", ["Tile Placement", "Open Drafting"], "Ellis"),
        Game("Wingspan", 2.5m, "Alex", ["Engine Building"], "Frankie", "Ellis"),
        Game("Brass", 3.9m, "Dana", ["Network and Route Building"]),
    ];

    private static string[] Names(OfferedGameFinder f) => f.Apply(Games).Select(g => g.Game.Name).ToArray();

    [Fact]
    public void Search_finds_a_game_host_or_player()
    {
        Assert.Equal(["Wingspan"], Names(new("wing")));
        Assert.Equal(["Azul", "Brass"], Names(new("dana", Sort: OfferedGameFinder.ByName)));
        Assert.Equal(["Wingspan"], Names(new("frankie")));
    }

    [Fact]
    public void A_game_matches_any_choice_within_a_filter_and_every_filter_used()
    {
        Assert.Equal(["Azul", "Wingspan"], Names(new(Complexity: ["Light", "Medium"], Sort: OfferedGameFinder.ByName)));
        Assert.Equal(["Azul"], Names(new(Complexity: ["Light", "Medium"], Hosts: ["Dana"])));
        Assert.Equal(["Azul", "Wingspan"], Names(new(Mechanisms: ["Engine Building", "tile placement"], Sort: OfferedGameFinder.ByName)));
    }

    [Fact]
    public void Games_sort_by_most_wanted_by_host_or_by_name()
    {
        Assert.Equal(["Wingspan", "Azul", "Brass"], Names(new()));
        Assert.Equal(["Wingspan", "Azul", "Brass"], Names(new(Sort: OfferedGameFinder.ByHost)));
        Assert.Equal(["Azul", "Brass", "Wingspan"], Names(new(Sort: OfferedGameFinder.ByName)));
        Assert.Equal(["Azul", "Wingspan", "Brass"], Names(new(Sort: OfferedGameFinder.ByComplexity)));
    }

    /// <summary>The shared Sort sheet (shell.js GK.sortSheet) and My picks' Teaching choices; a chip shows Complexity as the sheet does.</summary>
    [Fact]
    public void The_Sort_sheet_offers_four_orders_and_Teaching_reads_Host_teaches_or_No_teach_offered()
    {
        Assert.Equal(["Most wanted", "By name", "Complexity", "Playing time"], OfferedGameFilters.Sorts.Select(s => s.Label));
        Assert.Equal("By name", OfferedGameFilters.SortLabel(OfferedGameFinder.ByName));
        Assert.Equal(["Host teaches", "No teach offered"], OfferedGameFilters.Choices(OfferedGameFilters.Teaching, []));
        Assert.Equal("Light (1–2)", OfferedGameFilters.ChoiceLabel(OfferedGameFilters.Weight, "Light"));
        var quick = Sized("Quick", 4, 20, "Watch a video");
        var epic = Sized("Epic", 4, 180, "Willing to teach");
        Assert.Equal(["Quick", "Epic"], new OfferedGameFinder(Sort: OfferedGameFinder.ByPlayingTime).Apply([epic, quick]).Select(g => g.Game.Name));
    }

    [Fact]
    public void The_list_says_how_many_are_shown_or_that_none_match()
    {
        Assert.Empty(new OfferedGameFinder("chess").Apply(Games));
        Assert.StartsWith("No games match", OfferedGameFinder.Shown(0, 3), StringComparison.Ordinal);
        Assert.Equal("Showing 1 of 3 games", OfferedGameFinder.Shown(1, 3));
        Assert.Equal("Showing all 3 games", OfferedGameFinder.Shown(3, 3));
    }

    private static OfferedGameView Sized(string name, int max, int minutes, string teaching) =>
        new(new GameView(Guid.NewGuid(), 1, name, null, 1, max, null, minutes, 2m, 7m, [], null), ["Dana"], 0, true, [], Teaching: teaching);

    [Fact]
    public void Players_playing_time_teaching_and_hide_what_I_have_picked_narrow_the_list()
    {
        // FR-312-1/2: "4+" is a game for at least four; short, medium and long are up to 30, 60 and 120 minutes.
        var quick = Sized("Quick", 2, 20, "Watch a video");
        var party = Sized("Party", 8, 45, "Willing to teach");
        var epic = Sized("Epic", 4, 180, "Willing to teach");
        OfferedGameView[] games = [quick, party, epic];
        string[] Of(OfferedGameFinder f, Guid[]? mine = null) => f.Apply(games, mine).Select(g => g.Game.Name).Order().ToArray();

        Assert.Equal(["Epic", "Party"], Of(new(Players: 4)));
        Assert.Equal(["Quick"], Of(new(PlayTime: "short")));
        Assert.Equal(["Party", "Quick"], Of(new(PlayTime: "medium")));
        Assert.Equal(["Party", "Quick"], Of(new(PlayTime: "long")));
        Assert.Equal(["Epic", "Party"], Of(new(Teaching: true)));
        Assert.Equal(["Quick"], Of(new(Teaching: false)));
        Assert.Equal(["Epic", "Quick"], Of(new(HidePicked: true), [party.Game.Id]));
        Assert.Equal(["Epic", "Party", "Quick"], Of(new(HidePicked: false), [party.Game.Id]));
        Assert.True(new OfferedGameFinder(Players: 3).AnyFilter);
        Assert.Equal("Up to 60 min", OfferedGameFinder.PlayTimeWords("medium"));
    }

    [Fact]
    public void A_game_with_no_weight_is_not_rated_and_Heavy_takes_in_very_heavy()
    {
        OfferedGameView[] games = [Game("Own", 0m, "Dana", []), Game("Azul", 1.8m, "Dana", []), Game("Brass", 3.9m, "Dana", []), Game("Kanban", 4.3m, "Dana", [])];
        string[] Of(OfferedGameFinder f) => f.Apply(games).Select(g => g.Game.Name).Order().ToArray();
        OfferedGameFinder Chip(string choice) => OfferedGameFilters.Flip(new(), OfferedGameFilters.Weight, choice);

        Assert.Equal(["Azul"], Of(Chip("Light")));
        Assert.Equal(["Brass", "Kanban"], Of(Chip("Heavy")));
        Assert.Equal(["Own"], Of(new(Complexity: ["not rated"])));
        Assert.Equal([("Light", 1), ("Heavy", 1), ("Very heavy", 1), ("Not rated", 1)], OfferedGameFinder.Choices(games, "complexity"));
        Assert.Equal(["Light (1–2)", "Medium (2–3)", "Heavy (3+)"], OfferedGameFilters.Weights.Select(w => OfferedGameFilters.ChoiceLabel(OfferedGameFilters.Weight, w)));
    }

    [Theory]
    [InlineData(0, "Not rated")]
    [InlineData(1.99, "Light")]
    [InlineData(2, "Medium")]
    [InlineData(2.99, "Medium")]
    [InlineData(3, "Heavy")]
    [InlineData(3.99, "Heavy")]
    [InlineData(4, "Very heavy")]
    public void Each_weight_is_in_one_band(decimal weight, string band) => Assert.Equal(band, WeightBands.Of(weight));

    [Fact]
    public void Filter_choices_count_the_games_with_each()
    {
        Assert.Contains(("Dana", 2), OfferedGameFinder.Choices(Games, "host"));
        Assert.Contains(("Heavy", 1), OfferedGameFinder.Choices(Games, "complexity"));
        Assert.Contains(("Engine Building", 1), OfferedGameFinder.Choices(Games, "mechanism"));
    }
}
