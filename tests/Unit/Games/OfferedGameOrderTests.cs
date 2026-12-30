using GameKnights.Api.Client.Screens;
using GameKnights.Library.Contracts;
using GameKnights.Selection.Contracts;

namespace GameKnights.Tests.Unit.Games;

/// <summary>The offered games keep the order they had when the page opened, until the sort, search or filters change (#45).</summary>
public class OfferedGameOrderTests
{
    private static readonly Guid Night = Guid.NewGuid();
    private static readonly OfferedGameView Azul = Game("Azul", 1), Brass = Game("Brass", 2), Catan = Game("Catan", 0);

    private static OfferedGameView Game(string name, int picked) => Picked(
        new(new GameView(Guid.NewGuid(), 1, name, null, 1, 4, null, 60, 2m, 7m, [], null), ["Dana"], 0, true, []), picked);

    private static OfferedGameView Picked(OfferedGameView game, int picked) =>
        game with { RankedCount = picked, PickedBy = Enumerable.Range(1, picked).Select(p => new PickerView("Person " + p, 1)).ToList() };

    private static string[] Names(IReadOnlyList<OfferedGameView> games) => games.Select(g => g.Game.Name).ToArray();

    [Fact]
    public void Games_stay_where_they_are_as_people_pick_and_show_the_new_counts()
    {
        var (order, finder) = (new OfferedGameOrder(), new OfferedGameFinder());
        Assert.Equal(["Brass", "Azul", "Catan"], Names(order.Apply(Night, finder, [Azul, Brass, Catan])));

        var after = order.Apply(Night, finder, [Azul, Brass, Picked(Catan, 9)]);
        Assert.Equal(["Brass", "Azul", "Catan"], Names(after));
        Assert.Equal(9, after[2].RankedCount);
    }

    [Fact]
    public void They_sort_again_when_the_sort_search_or_filters_change_and_on_another_night()
    {
        var (order, finder) = (new OfferedGameOrder(), new OfferedGameFinder());
        order.Apply(Night, finder, [Azul, Brass, Catan]);
        OfferedGameView[] now = [Azul, Brass, Picked(Catan, 9)];

        Assert.Equal(["Azul", "Brass", "Catan"], Names(order.Apply(Night, finder with { Sort = OfferedGameFinder.ByName }, now)));
        Assert.Equal(["Catan", "Brass", "Azul"], Names(order.Apply(Night, finder with { Search = "a" }, now)));
        order.Apply(Night, finder, [Azul, Brass, Catan]);
        Assert.Equal(["Catan", "Brass", "Azul"], Names(order.Apply(Guid.NewGuid(), finder, now)));
    }

    [Fact]
    public void A_game_offered_meanwhile_goes_at_the_end_and_one_withdrawn_leaves()
    {
        var (order, finder) = (new OfferedGameOrder(), new OfferedGameFinder());
        order.Apply(Night, finder, [Azul, Brass]);
        Assert.Equal(["Brass", "Azul", "Catan"], Names(order.Apply(Night, finder, [Azul, Brass, Picked(Catan, 9)])));
        Assert.Equal(["Azul", "Catan"], Names(order.Apply(Night, finder, [Azul, Catan])));
    }

    [Fact]
    public void A_game_hidden_once_picked_comes_back_in_its_own_place()
    {
        var (order, finder) = (new OfferedGameOrder(), new OfferedGameFinder(HidePicked: true));
        Assert.Equal(["Azul", "Catan"], Names(order.Apply(Night, finder, [Azul, Brass, Catan], [Brass.Game.Id])));
        Assert.Equal(["Brass", "Azul", "Catan"], Names(order.Apply(Night, finder, [Azul, Brass, Catan], [])));
    }
}
