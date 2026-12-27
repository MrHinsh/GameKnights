# library

> **If you are editing a design, you MUST read [the design canvas rules](../../../docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

Code: `src/Library/` ([README](../../../src/Library/README.md)). Behaviour: [behaviour.md](behaviour.md).

## What it owns today

Games, loaded from BoardGameGeek (BGG) and kept (#149, not built yet), plus games a host added that are not on BGG; game search; each
game's types; members' BGG collections (owned and want to play), read by BGG username; and the club's Collection
page. The design's separate Games module lives here.

Not here: collections built in the app, hiding a collection, club copies and loans, game requests, host
suggestions, For sale, ratings and notes (Feature issues #18 to #21).

## Screens

| Page | Route | Who |
| --- | --- | --- |
| Collection | `/collection` | Club members, and everyone with the club link |
| My want to play | A section of `/me` | The member |
| What members want to play | The Useful links column of Sheet view | Club members, and everyone with the club link |
| The game card and game finder | Shared components on the Night page, My picks, Host games and Collection | Everyone who sees a game |

## API and MCP tools

| Moment | API | MCP tool |
| --- | --- | --- |
| Browse and filter the Collection, with owners and want-to-play; search, players, playing time and page size | `GET /api/collection` (optional `search`, `players`, `playTime` short, medium or long, `complexity` Light, Medium, Heavy, Very heavy or Not rated, `sort` `wanted`, `host` or `name` (with #137, not built yet: by complexity and by playing time too), `pageSize` 25 or 50; `matching` counts the games that match). With no account, `link` is the club link | `get_collection` (same parameters) |
| See every game members want to play, with who wants it (#113) | `GET /api/want-to-play` (optional `search`, `page`, `pageSize`; with no account, `link`) | `get_club_want_to_play` (same, without `link`) |
| See my BGG want-to-play list | member read | `get_my_want_to_play` |
| Ask for my BGG collection to be read again | `POST /api/me/bgg-collection/sync` | `sync_my_bgg_collection` (no screen) |
| Find a game; `clubGamesOnly` (#149, not built yet) answers from the games the club already knows, without asking BGG | `GET /api/games/search`, `GET /api/n/{link}/games/search` (optional `clubGamesOnly`, `gameTypes`, `sort` `wanted`, `host` or `name`; at most 10 games) | `search_games` (in Selection's tools; same parameters) |
| Change a game not on BGG | game edit | `edit_game` (in Selection's tools) |

With #45, not built yet:

- `GET /api/collection` and `get_collection` give the mechanism choices (`includeMechanisms`) and the owner choices
  (`includeOwners`) only when asked. The Collection page asks for both once, in the call that fills its first page.
- My want to play gives its games only when asked (`includeGames`), as My account and `get_my_want_to_play` do. Useful links
  shows only the BGG username and how the collection's last read went.
- `GET /api/collection/count` (`GetCollectionCountAsync`, a `CollectionCountView`) says how many games these filters would
  show (`matching`), for the same people as the Collection. The filter sheet's button uses it.
- `IGameQueries` gives games' names by id (`GetNamesAsync`) and how many games there are (`CountGamesAsync`).
- The `Game` table has an index on BGG id and name (`IX_games_Game_BggId_Name`), which gives want to play its names.

## Extension points

| Point | Built | Folder |
| --- | --- | --- |
| Game reference | BGG XML API; Recorded (development and tests) | `src/Library/Reference/` |
| Collection import | BGG collection, in the BGG strategy; a recorded stand-in | `src/Library/Reference/` |

## Related

- Rules: [Data safety](../rules.md) (BGG is never called on a page load).
- Design history: [docs/archive/design.md](../../archive/design.md) (Games, library, hover card and ranking).
