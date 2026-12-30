# Library

> **If you are editing a design, you MUST read [the design canvas rules](../../docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

## Why it exists

Every night is about games. Library keeps game details from BoardGameGeek close at hand, so hosts and players can find and judge games quickly. It also holds members' collections.

## What it owns

Games, loaded from BGG once and kept; game search, from the club's own games at once and then with BGG's other matches; and the club's Collection, built by syncing members' BGG collections, with search, filters and each game's owners. It is designed for thousands of games: it is read a page at a time, search and filters run in the database, and sync goes through the one throttled BGG queue.

What every member wants to play, most wanted first with who wants each (`GET /api/want-to-play`, `get_club_want_to_play`) is what Sheet view's Useful links shows. Who may read it and the Collection is asked of `ICollectionAccess`, which the API host answers (`ClubAccess`).

Members' BGG collections, owned and want to play, are read by each member's BGG username (MemberCollection, CollectionEntry), queued when the username is saved and re-read about a day after the last read by the minute worker under the one BGG lease, with BGG's 202 retried; the Collection page `/collection` (for members; linked under Nights in the header and in the Me menu on a phone), "My want to play" on `/me`, and want-to-play and owned counts on the host's search. Want to play is stored here. The Collection's filters, counts, order and paging run in the database. An index, `IX_games_Game_BggId_Name`, gives want to play its names, and the mechanism and owner choices and my want to play's games are given when asked for ([the operations](../../docs/specs/library/README.md#api-and-mcp-tools)). `GET /api/collection` and `get_collection` take optional `search`, `players`, `playTime` (`short`, `medium` or `long`: up to 30, 60 or 120 minutes) and `pageSize` (25 or 50; anything else is refused); with none the page is 24 games. `matching` says how many games match, and a page past the end gives the last. `GET /api/collection/count` gives `matching` alone, with the same filters: the button on Collection's filter sheet uses it.

## Extension points

- [Reference](Reference/README.md): where game details come from.
- Collection import (`IMemberCollectionImport`): where a member's games come from; BGG's collection API (in the BGG reference strategy) and a recorded stand-in for development and tests.

## Shared screens

Design boards: the game card on [the Night page](../../docs/design-canvas/game-nights/core/NightPage.html) and [My picks](../../docs/design-canvas/selection/participant-choice/ranked-choice/MyPicks.html), and the "Host games" search [Host games](../../docs/design-canvas/selection/game-offering/host-picks/HostGames.html), in place on the Night page.

- The game card (`GameCard.razor` in `GameKnights.Library.Razor`), used by the Night page and the sheets Sheet view opens: picture, name and one line of details, which ends with "Tutorial ↗" when the host gave a link. A host can nominate a game that isn't on BGG; the host enters a name, players and playing time (weight, link, picture and game types optional), the card shows it like any other, with a plain placeholder without a picture (only Collection labels it "Not on BGG"), and it is kept in the club's games for anyone to nominate again, editable by its host. My picks and Collection show a game's types, BGG's subdomains (Strategy, Thematic, Wargames, Family, Party, Abstract, Customizable, Children's; "Unclassified" when BGG gives none; a game not on BGG takes its host's choice), and the shared game finder filters by them (boards 32 and 32b). `Game.GameTypes` (`GameKnights.Library.Contracts/GameTypes.cs`: Strategy, Thematic, Wargames, Family, Party, Abstract, Customizable, ChildrensGames) is read from the BGG thing's `stats=1` family ranks when the game is loaded, stored as JSON (migration `20261211115914_GameTypes`) and, in Collection, filtered in the database; the "Game type" multi-select, with Unclassified as a choice, in the shared finder on the Night page, My picks, Collection and "Find a game"; chips on a search result; `gameTypes` on `GET /api/games/search`, `GET /api/n/{link}/games/search` and `GET /api/collection`, and on the MCP tools `list_offered_games`, `search_games`, `get_collection`, `nominate_game` and `edit_game`. On Collection, Complexity, Host (owner) and Mechanism are multi-select too: a game matches any value chosen within a filter and every filter; `GET /api/collection` takes repeated `complexity`, `owner` and `mechanism` (one value still works), `get_collection` takes `complexities`, `owners` and `mechanisms` lists beside its single values, and the summary joins several choices with "or".
