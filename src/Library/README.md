# Library

## Why it exists

Every night is about games. Library keeps game details from BoardGameGeek close at hand, so hosts and players can find and judge games quickly. Later it will hold members' collections and the club's copies. The Games capability lives here until it is split out.

## What it owns

Games, as a cache of BGG data; game search. Later: collections, club copies and loans, and the club library built by syncing members' BGG collections, with search, filters and each game's owners. The library is designed for thousands of games (SSBG's holds about 2,730): it is read a page at a time, search and filters run in the database, and sync goes through the one throttled BGG queue (docs/design.md, Club library and game requests; tasks T177 and T178 in specs/001-first-slice/tasks.md).

Projects: `GameKnights.Library` (Domain/, Application/, Data/ and Api/), `GameKnights.Library.Contracts` (requests, responses, events, queries and extension point interfaces), and `GameKnights.Library.Razor` (screens).

## Extension points

- [Reference](Reference/README.md): where game details come from.
- Collection import: where a member's games come from (not built).

## Shared screens

- The game card, used by the game night page and Nominate games (`GameKnights.Library.Razor`).
