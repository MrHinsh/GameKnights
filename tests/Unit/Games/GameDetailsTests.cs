using GameKnights.Library.Contracts;
using GameKnights.Library.Domain;

namespace GameKnights.Tests.Unit.Games;

/// <summary>FR-013: BGG's mechanisms and description are cached with each game.</summary>
public class GameDetailsTests
{
    [Fact]
    public void A_game_keeps_its_mechanisms_and_a_bounded_description()
    {
        var data = new GameReferenceData(1, "Long", null, 1, 4, null, 60, 2m, 7m, null, ["Dice Rolling", "dice rolling"], new string('x', Game.DescriptionLength + 50));

        var game = Game.FromReference(data, DateTimeOffset.UnixEpoch);

        Assert.Equal(["Dice Rolling"], game.Mechanisms);
        Assert.Equal(Game.DescriptionLength, game.Description!.Length);
    }
}
