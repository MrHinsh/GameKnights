using GameKnights.Library.Contracts;

namespace GameKnights.Api.Client.Screens;

/// <summary>
/// The game a host nominates: a BGG game by its id, a game already in the club's games by its id (such as
/// one added before that is not on BGG), or a new game that is not on BGG (FR-012d). Exactly one is given.
/// </summary>
public sealed record GameChoiceInput(int? BggId = null, Guid? GameId = null, OwnGameInput? NotOnBgg = null)
{
    public static GameChoiceInput Bgg(int bggId) => new(BggId: bggId);
}
