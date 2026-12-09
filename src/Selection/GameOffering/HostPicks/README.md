# Selection.GameOffering: HostPicks

## How it works

Each host nominates up to a few games they will bring, marks one as preferred, and sets the player range and expansions. A host's first game is their preferred one until they choose another; players stay within BGG's range, or up to an expansion's maximum.

## Settings

`HostPicksSettings`:

| Setting | Default |
| --- | --- |
| Games per host (`ClubSettings.MaxNominationsPerHost`) | 3 |
| Expansions per game | 10 |
| Longest expansion name | 100 characters |

## Front ends

`GameKnights.Selection.GameOffering.HostPicks.Razor`: `NominateGames`, the "Offer games" area of the host call page (the host's games, players, expansions, preferred game, and finding a game to nominate).

## Journey moments

- A host nominates a game, finding it by name or BGG link.
- A host sets players, adds or removes expansions, marks a preferred game or withdraws a game.
