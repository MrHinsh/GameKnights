# Library

> **If you are editing a design, you MUST read [the design canvas rules](../../docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

## Scope and acceptance

Optional own BGG username support is Slice1; own want-to-play is later and requires it, while host counts stay Slice1. Portable output must retain custom/BGG game data and all references. Required indexed game-type filtering is not waived by current JSON storage. BGG calls remain behind cached/throttled adapters, never on page load.

[Approved decisions](../../docs/archive/001-first-slice/decisions-2026-12-13.md) · [Completion plan](../../docs/archive/001-first-slice/completion-plan.md). Requirements and recorded implementation status are separate; see the completion plan for remaining verification.

## Why it exists

Every night is about games. Library keeps game details from BoardGameGeek close at hand, so hosts and players can find and judge games quickly. Later it will hold members' collections and the club's copies. The Games capability lives here until it is split out.

## What it owns

Games, as a cache of BGG data; game search. Later: collections, club copies and loans, and the club library built by syncing members' BGG collections, with search, filters and each game's owners. The library is designed for thousands of games (SSBG's holds about 2,730): it is read a page at a time, search and filters run in the database, and sync goes through the one throttled BGG queue (docs/archive/design.md, Club library and game requests; tasks T177 and T178 in docs/archive/001-first-slice/tasks.md).

Later too: the For sale section (decided 2026-12-09, not built; release 2, with the library). Everyone, name-only members included, can list a game they want to sell: the game, a price or "offers", its condition, a note and the seller's "Your name". The condition is one of five (New, Like new, Very good, Good, Acceptable). Anyone with the club link and signed-in members see the list. A listing expires after 60 days unless renewed (a club setting); a name-only member changes theirs through the club link, and an organiser can remove any. A member can turn off the BGG part. Buyers and sellers deal directly, outside the app, and the app takes no payment. For members with a BGG username it shows or links to their listings on BGG's marketplace, as far as BGG allows (docs/archive/design.md, Club library and game requests; tasks T187 to T190).

Built 2026-12-10 (T236, T240, T241): members' BGG collections, owned and want to play, read by each member's BGG username (MemberCollection, CollectionEntry), queued when the username is saved and re-read each night by the minute worker under the one BGG lease, with BGG's 202 retried; the Collection page `/collection` (club members only; linked under Nights in the header and in the Me menu on a phone, 2026-12-11), "My want to play" on `/me`, and want-to-play and owned counts on the host's search. Want to play is stored here, not in Tastes (docs/archive/design.md agrees since 2026-12-10). The Collection's filters run in memory after one query for now, not in the database. `GET /api/collection` and `get_collection` take optional `search`, `players`, `playTime` (`short`, `medium` or `long`: up to 30, 60 or 120 minutes) and `pageSize` (25 or 50; anything else is refused); with none the page is 24 games. `matching` says how many games match, and a page past the end gives the last.

## Extension points

- [Reference](Reference/README.md): where game details come from.
- Collection import (`IMemberCollectionImport`): where a member's games come from; BGG's collection API (built 2026-12-10, in the BGG reference option) and a recorded stand-in for development and tests.
- Sale listing sources: where games for sale come from; In-app listings and BGG GeekMarket (not built).

## Shared screens

Design boards (each screen is built to its board, with the later decisions in [the design canvas README](../../docs/design-canvas/README.md#later-decisions-that-override-the-boards); a screen with no board is not built until Martin approves one): the game card on [the Night page](../../docs/design-canvas/game-nights/core/NightPage.html) and [My picks](../../docs/design-canvas/selection/participant-choice/ranked-choice/MyPicks.html), and the "Host games" search [Host games](../../docs/design-canvas/selection/game-offering/host-picks/HostGames.html), in place on the Night page.

- The game card, used by the Night page, including its "Host games" search (`GameKnights.Library.Razor`). A host can nominate a game that isn't on BGG (FR-012d, T232); the host enters a name, players and playing time (weight, link and picture optional), the card shows it with a "Not on BGG" label in place of the BGG link and rating and a plain placeholder without a picture, and it is kept in the club's games for anyone to nominate again, editable by its host and skipped by the BGG refresh (NM-28, decided 2026-12-10; not built). Each card shows its game types, BGG's subdomains (Strategy, Thematic, Wargames, Family, Party, Abstract, Customizable, Children's; "Unclassified" when BGG gives none; a game not on BGG takes its host's choice), and the shared game finder filters by them (FR-013, FR-018a, T248, decided 2026-12-11; boards 32 and 32b approved 2026-12-11). Built 2026-12-11 (f6f8f32): `Game.GameTypes` (`GameKnights.Library.Contracts/GameTypes.cs`: Strategy, Thematic, Wargames, Family, Party, Abstract, Customizable, ChildrensGames), read from the BGG thing's `stats=1` family ranks on fetch and refresh, stored as JSON (migration `20261211115914_GameTypes`) and filtered in memory; the "Game type" multi-select, with Unclassified as a choice, in the shared finder on the Night page, My picks, Collection and "Find a game"; chips on `GameCard.razor`; `gameTypes` on `GET /api/games/search`, `GET /api/n/{link}/games/search` and `GET /api/collection`, and on the MCP tools `list_offered_games`, `search_games`, `get_collection`, `nominate_game` and `edit_game`. On Collection, Complexity, Host (owner) and Mechanism are multi-select too (2026-12-11): a game matches any value chosen within a filter and every filter; `GET /api/collection` takes repeated `complexity`, `owner` and `mechanism` (one value still works), `get_collection` takes `complexities`, `owners` and `mechanisms` lists beside its single values, and the summary joins several choices with "or".
