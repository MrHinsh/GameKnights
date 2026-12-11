using System.Xml.Linq;
using GameKnights.Api.Client.Screens;
using GameKnights.Games.Reference.Bgg;
using GameKnights.Games.Reference.Recorded;
using GameKnights.Library.Contracts;
using GameKnights.Library.Domain;
using GameKnights.SharedKernel;
using GameKnights.Selection.Contracts;

namespace GameKnights.Tests.Unit.Games;

/// <summary>
/// T248 (FR-013, FR-018a; boards 32 and 32b): a game's types are BGG's subdomains, read from the thing's family ranks;
/// a game with none is Unclassified; the finder matches any type chosen and every other filter used.
/// </summary>
public class GameTypeTests
{
    private static XDocument Thing(params (string Type, string Name)[] ranks) => XDocument.Parse($"""
        <items><item type="boardgame" id="174430">
          <name type="primary" value="Gloomhaven" />
          <minplayers value="1" /><maxplayers value="4" /><playingtime value="120" />
          <statistics page="1"><ratings>
            <average value="8.6" /><averageweight value="3.91" />
            <ranks>{string.Concat(ranks.Select(r => $"""<rank type="{r.Type}" id="1" name="{r.Name}" friendlyname="x" value="Not Ranked" bayesaverage="0" />"""))}</ranks>
          </ratings></statistics>
        </item></items>
        """);

    [Fact]
    public void Each_BGG_subdomain_rank_maps_to_its_type_and_other_ranks_are_ignored()
    {
        var data = BggGameReference.ParseThing(Thing(
            ("subtype", "boardgame"), ("family", "thematic"), ("family", "strategygames"), ("family", "wargames"), ("family", "familygames"),
            ("family", "partygames"), ("family", "abstracts"), ("family", "cgs"), ("family", "childrensgames"), ("family", "somethingnew")))!;

        Assert.Equal(GameTypes.All, data.GameTypes);
    }

    [Fact]
    public void A_BGG_game_with_no_subdomain_rank_has_no_types_and_shows_as_Unclassified()
    {
        var data = BggGameReference.ParseThing(Thing(("subtype", "boardgame")))!;

        Assert.Empty(data.GameTypes!);
        var game = Game.FromReference(data, DateTimeOffset.UnixEpoch);
        Assert.Empty(game.GameTypes);
        Assert.Equal([GameTypes.Unclassified], GameTypes.Shown(game.GameTypes));
    }

    [Fact]
    public void A_refresh_replaces_the_types()
    {
        var game = Game.FromReference(BggGameReference.ParseThing(Thing(("family", "thematic")))!, DateTimeOffset.UnixEpoch);
        game.Update(BggGameReference.ParseThing(Thing(("family", "strategygames"), ("family", "thematic")))!, DateTimeOffset.UnixEpoch.AddDays(8));

        Assert.Equal([GameTypes.Strategy, GameTypes.Thematic], game.GameTypes);
    }

    [Fact]
    public async Task The_recorded_stub_gives_types_as_BGG_does_and_none_for_Hamlet()
    {
        var stub = new RecordedBggStub();
        Assert.Equal([GameTypes.Party], (await stub.GetAsync(178900, TestContext.Current.CancellationToken))!.GameTypes);
        Assert.Null((await stub.GetAsync(276086, TestContext.Current.CancellationToken))!.GameTypes);
    }

    [Fact]
    public void A_game_not_on_BGG_takes_the_types_its_host_gives_and_changes_them_on_edit()
    {
        var host = PersonId.New();
        var game = Game.NotOnBgg(new OwnGameInput("Club-made game", 3, 6, 40, GameTypes: ["Party", "Children's", "nonsense"]), host, DateTimeOffset.UnixEpoch);
        Assert.Equal([GameTypes.Party, GameTypes.ChildrensGames], game.GameTypes);

        game.Describe(new OwnGameInput("Club-made game", 3, 6, 40), DateTimeOffset.UnixEpoch);
        Assert.Empty(game.GameTypes);
    }

    private static OfferedGameView Offered(string name, decimal weight, params string[] types) =>
        new(new GameView(Guid.NewGuid(), 1, name, null, 1, 4, null, 60, weight, 7m, [], null, GameTypes: types), ["Dana"], 0, true, []);

    private static readonly OfferedGameView[] Games =
    [
        Offered("Galactic Cruise", 3.6m, GameTypes.Strategy),
        Offered("Hate", 2.7m, GameTypes.Wargames, GameTypes.Thematic),
        Offered("Cascadia", 1.9m, GameTypes.Family),
        Offered("Spirit Island", 4.0m, GameTypes.Strategy, GameTypes.Thematic),
        Offered("Hamlet", 2.8m),
    ];

    private static string[] Names(OfferedGameFinder f) => f.Apply(Games).Select(g => g.Game.Name).ToArray();

    [Fact]
    public void A_game_matches_any_type_chosen()
    {
        Assert.Equal(["Cascadia", "Galactic Cruise", "Spirit Island"], Names(new(Sort: OfferedGameFinder.ByName, GameTypes: [GameTypes.Strategy, GameTypes.Family])));
        Assert.Equal(["Hamlet"], Names(new(GameTypes: [GameTypes.Unclassified])));
        Assert.Equal(5, Names(new()).Length);
    }

    [Fact]
    public void The_game_type_filter_must_also_match_every_other_filter_used()
    {
        Assert.Equal(["Hate"], Names(new(Complexity: ["Medium"], GameTypes: [GameTypes.Thematic])));
        Assert.Empty(Names(new("cascadia", GameTypes: [GameTypes.Strategy])));
    }

    [Fact]
    public void The_finder_offers_every_type_and_Unclassified_with_counts()
    {
        var choices = OfferedGameFinder.Choices(Games, "gametype");
        Assert.Equal(GameTypes.Choices, choices.Select(c => c.Choice));
        Assert.Contains((GameTypes.Strategy, 2), choices);
        Assert.Contains((GameTypes.Unclassified, 1), choices);
        Assert.Equal("Children's", GameTypes.Label(GameTypes.ChildrensGames));
    }

    [Fact]
    public void Search_results_keep_only_games_of_a_chosen_type()
    {
        GameSearchHitView Hit(string name, params string[] types) =>
            new(1, name, null, new GameView(Guid.NewGuid(), 1, name, null, 1, 4, null, 60, 2m, 7m, GameTypes: types));
        IReadOnlyList<GameSearchHitView> hits = [Hit("Codenames", GameTypes.Party), Hit("Azul", GameTypes.Abstract, GameTypes.Family), Hit("Hamlet"), new(9, "No details yet", null)];

        Assert.Equal(["Azul"], GameSearchHitView.OfTypes(hits, ["family"]).Select(h => h.Name));
        Assert.Equal(["Hamlet"], GameSearchHitView.OfTypes(hits, [GameTypes.Unclassified]).Select(h => h.Name));
        Assert.Equal(4, GameSearchHitView.OfTypes(hits, null).Count);
    }
}
