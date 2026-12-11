# Library

## Why it exists

Every night is about games. Library keeps game details from BoardGameGeek close at hand, so hosts and players can find and judge games quickly. Later it will hold members' collections and the club's copies. The Games capability lives here until it is split out.

## What it owns

Games, as a cache of BGG data; game search. Later: collections, club copies and loans, and the club library built by syncing members' BGG collections, with search, filters and each game's owners. The library is designed for thousands of games (SSBG's holds about 2,730): it is read a page at a time, search and filters run in the database, and sync goes through the one throttled BGG queue (docs/design.md, Club library and game requests; tasks T177 and T178 in specs/001-first-slice/tasks.md).

Later too: the For sale section (decided 2026-12-09, not built; release 2, with the library). Everyone, name-only members included, can list a game they want to sell: the game, a price or "offers", its condition, a note and the seller's first name. The condition is one of five (New, Like new, Very good, Good, Acceptable). Anyone with the club link and signed-in members see the list. A listing expires after 60 days unless renewed (a club setting); a name-only member changes theirs through the club link, and an organiser can remove any. A member can turn off the BGG part. Buyers and sellers deal directly, outside the app, and the app takes no payment. For members with a BGG username it shows or links to their listings on BGG's marketplace, as far as BGG allows (docs/design.md, Club library and game requests; tasks T187 to T190).

Projects: `GameKnights.Library` (Domain/, Application/, Data/ and Api/), `GameKnights.Library.Contracts` (requests, responses, events, queries and extension point interfaces), and `GameKnights.Library.Razor` (screens).

## Extension points

- [Reference](Reference/README.md): where game details come from.
- Collection import: where a member's games come from (not built).
- Sale listing sources: where games for sale come from; In-app listings and BGG GeekMarket (not built).

## Shared screens

Design boards (each screen is built to its board, with the later decisions in [the design canvas README](../../docs/design-canvas/README.md#later-decisions-that-override-the-boards); a screen with no board is not built until Martin approves one): the game card on the night's page [board 1](../../docs/design-canvas/Main.dc.html) and the "Host games" search [board 7](../../docs/design-canvas/Nominate.dc.html), in place on board 1.

- The game card, used by the game night page, including its "Host games" search (`GameKnights.Library.Razor`). A host can nominate a game that isn't on BGG (FR-012d, T232); the host enters a name, players and playing time (weight, link and picture optional), the card shows it with a "Not on BGG" label in place of the BGG link and rating and a plain placeholder without a picture, and it is kept in the club's games for anyone to nominate again, editable by its host and skipped by the BGG refresh (NM-28, decided 2026-12-10; not built). Each card shows its game types, BGG's subdomains (Strategy, Thematic, Wargames, Family, Party, Abstract, Customizable, Children's; "Unclassified" when BGG gives none; a game not on BGG takes its host's choice), and the shared game finder filters by them (FR-013, FR-018a, T248, decided 2026-12-11; board 32 awaiting approval; not built).
