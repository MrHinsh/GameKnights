# library

> **If you are editing a design, you MUST read [the design canvas rules](../../../docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

Code: `src/Library/` ([README](../../../src/Library/README.md)). Behaviour: [behaviour.md](behaviour.md).

## What it owns

- Games: loaded from BoardGameGeek (BGG) and kept, plus games a host added that are not on BGG, each with its game
  types.
- Game search.
- Members' BGG collections (owned and want to play), read by BGG username.
- The club's Collection page.

A collection comes only from BGG: it can't be built or hidden in the app. The app has no club copies or loans, game
requests, host suggestions, games for sale, ratings or notes.

## Screens

| Page or area | Where | Who |
| --- | --- | --- |
| Collection | `/collection` | Members |
| My want to play | A section of My account (`/me`) | The member |
| What members want to play | The Useful links column of Sheet view | Members |
| The game card and game finder | Shared components on the Night page, My picks, Host games and Collection | Everyone who sees a game |

## API and MCP tools

| Moment | API | MCP tool |
| --- | --- | --- |
| Browse and filter the Collection, with owners and want-to-play | `GET /api/collection` ([parameters](#collection-parameters)) | `get_collection` (the same, without `link`; `complexities`, `owners` and `mechanisms` take several) |
| See every game members want to play, with who wants it | `GET /api/want-to-play` (optional `search`, `page`, `pageSize`, 24 games when left out; with no account, `link`) | `get_club_want_to_play` (same, without `link`) |
| See my BGG want-to-play list | member read | `get_my_want_to_play` |
| Ask for my BGG collection to be read again | `POST /api/me/bgg-collection/sync` | `sync_my_bgg_collection` (no screen) |
| Find a game | `GET /api/games/search`, `GET /api/n/{link}/games/search` ([parameters](#search-parameters)) | `search_games` (in Selection's tools; same parameters) |
| Change a game not on BGG | game edit | `edit_game` (in Selection's tools) |

### Collection parameters

All are optional.

| Parameter | Takes |
| --- | --- |
| `search`, or `name` | Part of a game's name |
| `gameTypes`, `mechanism`, `owner` | One or more of each |
| `players` | A number of players: games that take at least that many |
| `playTime` | `short`, `medium` or `long`: up to 30, 60 or 120 minutes |
| `complexity` | One or more of Light, Medium, Heavy, Very heavy and Not rated |
| `sort` | `wanted`, `host`, `name`, `complexity` (lightest first) or `time` (shortest first); left out, `name` |
| `page` | The page, from 1 |
| `pageSize` | 25 or 50. Left out, a page is 24 games |
| `link` | The club link, for someone with no account |

The answer's `matching` counts the games that match, and a page past the end gives the last.

### Search parameters

All are optional, and an answer has at most 10 games.

| Parameter | Takes |
| --- | --- |
| `clubGamesOnly` | Answers from the games the club already knows, without asking BGG |
| `otherBggGamesOnly` | Gives BGG's other games alone |
| `gameTypes` | Game types |
| `sort` | `wanted`, `host`, `name`, `complexity` or `time`; left out, the games the club knows come first, then BGG's others |

### What the queries give

- **Useful links** shows, of the viewer's own list, only the BGG username and how the collection's last read went.
- **`GET /api/collection/count`** (`GetCollectionCountAsync`, a `CollectionCountView`) says how many games these filters
  would show (`matching`), for the same people as the Collection. The button on Collection's filter sheet uses it.
- **`IGameQueries`** gives games' names by id (`GetNamesAsync`) and games' weights (`GetWeightsAsync`): 0 for a game
  with no weight, and a game Library doesn't have is left out.
- **Want to play's names** come from the `Game` table's index on BGG id and name (`IX_games_Game_BggId_Name`).

Given only when asked:

| Answer | Parameter | Gives | Who asks |
| --- | --- | --- | --- |
| The Collection | `includeMechanisms` | The mechanism choices | The Collection page, once, in the call that fills its first page; an assistant, when it needs them |
| The Collection | `includeOwners` | The owner choices | The Collection page, once, in the call that fills its first page; an assistant, when it needs them |
| My want to play | `includeGames` | Its games | My account, `get_my_want_to_play` |

## Extension points

| Point | Strategies | Folder |
| --- | --- | --- |
| Game reference | BGG XML API; Recorded (development and tests) | `src/Library/Reference/` |
| Collection import | BGG collection, in the BGG strategy; a recorded stand-in | `src/Library/Reference/` |

## Related

- Rules: [Data safety](../rules.md#data-safety) (BGG is never called on a page load).
- Design history: [docs/archive/design.md](../../archive/design.md) (Games, library, hover card and ranking).
