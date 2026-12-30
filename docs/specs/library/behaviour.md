# library: behaviour

What the system does.

## Games

- A game is found by name or BGG link. Its details (picture, players, playing time, weight, game types, mechanics
  and description) are kept in the club's database, so pages never wait on BGG.
- A game loaded from BGG is kept permanently. It never expires and is not refreshed.
- `BggAnsweredAt` is when BGG answered for a game. It is empty for a game not on BGG, and for a game whose details
  BGG has not yet given, such as one the club import added from its file. The minute worker loads those games in the background
  (`ILoadImportedGames`). A game BGG doesn't know keeps
  its details and isn't asked for again; one BGG didn't answer for is tried again. Every BGG game saved with it empty
  is read from BGG once.
- Loading carries on after a batch BGG didn't answer for, and comes back to it later. A game in a member's collection that
  BGG doesn't know isn't asked for again until the site restarts. Both are kept in memory, behind `IGameLoadingProgress`.
- `FetchedAt` is when a game's details were last saved, whether from BGG, the club import or a host. Nothing reads it.
- When a host looks for a game to offer, the games the club already knows show at once, whatever the case typed. BGG's
  other games are added at the end when it answers. If it doesn't answer, the club's games stay, with "Try again", which
  searches the club's games and BGG again. The API and `search_games` refuse with `bgg-unavailable`, and answer when asked for `clubGamesOnly`.
  `otherBggGamesOnly` gives BGG's other games alone: those that would follow the club's games in the whole answer, and
  none for a pasted link to a game the club knows. Asking for both is refused with `invalid-filter`.
- BGG's answer to a search is remembered until the site restarts; past 1,000 searches the oldest goes first. The same search
  made twice at once asks BGG once, and one person leaving does not stop the other's. A search BGG didn't answer is asked
  again. Nothing is kept about who searched.
- Expansions and accessories are left out of a search, and a pasted link to one is refused with `game-not-found`. An
  add-on can't be offered as a game, however it is chosen. A pasted link to a game the club knows shows at once; with
  `clubGamesOnly`, one it doesn't know gives an empty list. What counts as a link to a game on BGG is defined once, in
  `BggLink` in Library's Contracts. A saved game is marked `AddOn` when it is loaded, or when a search answer lists it
  as an add-on.
- Every BGG call goes through one gate: one at a time, at least 5 seconds apart, a failed call included. Background work
  also holds a lease, `bgg-refresh`, a row in Library's own `Lease` table, so only one worker does it. BGG's "try again"
  answer is retried through the gate, and the site's standard HTTP retries are off for BGG.
- A search result carries the saved game, empty when the club doesn't know it; its id is the game's `id`. When BGG gives a
  search its answer but not the details, the games are listed by name.
- `GET /api/games/search` and `search_games` are for members with an account (else `members-only`);
  `GET /api/n/{link}/games/search` is for members by the current club link (else `link-invalid`).
- An expansion a host adds is answered from the saved game when there is one, else from BGG; `bgg-unavailable` when BGG
  doesn't answer. An add-on a host nominates by BGG id is saved with its mark, then refused.
- A game not on BGG has a name, players and playing time, with weight, link, picture and game types optional. Its
  card on the Night page looks like any other, with a plain placeholder without a picture; Collection labels it "Not on
  BGG" and gives it no BGG link.
  It is kept for anyone to nominate again, and can be changed by the host who added it.
- Playing time can be checked against a night's closing time (a pure rule in the code; hosts are not shown it).
- The [weight bands](../lexicon.md) are defined once, in `WeightBands` in Library's Contracts. Another capability that needs only games'
  weights reads them with `GetWeightsAsync` on `IGameQueries`: 0 for a game with no weight, and a game Library doesn't
  have is left out.

## Game types

Each game carries BGG's types: Strategy, Thematic, Wargames, Family, Party, Abstract, Customizable and Children's
Games, or "Unclassified" when BGG gives none. A game not on BGG takes its host's choice. Collection and My picks show
them, and the shared finder filters by them. Several chosen in one filter, such as two game types or two mechanisms, show games with any of them.

## The game card and finder

- The card shows the game's summary; its mechanics and description show on hover, focus or tap.
- Where a card lists who picked it, each person shows by their "Your name", exactly as stored.
- The finder searches, filters (game type among others) and sorts. It is used on the Night page, My picks,
  Collection and Host games. On the Night page and My picks the offered games also filter by players and
  playing time, and on My picks by "hide what I've picked" (`OfferedGameFilters`, one logic for the desktop chips and the phone filter
  sheet).

## Members' collections

- A member who saves a BGG username on My account has their collection queued to be read: owned games and
  want-to-play. From the moment they save or change it, their own want-to-play read gives the new username as waiting to be
  read, with no games. If an organiser then undoes their claim of a name, or any merge into their account, their account keeps the
  username it has at that moment, or none, and a username saved since is read again. An account with no username keeps a
  collection that came with another name still merged into it. With several names merged in, it has the collection of the first; when that merge is undone, it
  has that of the name merged in latest.
- Collections are read again by the minute worker, each about a day after it was last read. A username changed or removed while
  it is being read takes nothing from that read. A read asked for while one is running is done again after it. A collection
  that BoardGameGeek can't give, for any reason, is tried again later and never holds up the others.
- An import of a club data file can add BGG usernames for members who have none; each queues a read.
- `sync_my_bgg_collection` asks for a read now. There is no button for it on the screens.

## Collection

- `/collection` lists every game members own, a page at a time, with each game's owners and who wants to play it.
- Filters: search, game type, players, playing time, complexity (Light, Medium, Heavy, Very heavy or Not rated), owner and mechanism. Within a filter a game matches any value chosen;
  across filters it must match every one.
- The shared Sort (Most wanted, By name, Complexity, Playing time) orders the list. It opens By name. A game with no
  weight, or no playing time, comes last in that order. The API and `get_collection` also take `host`. The orders are
  defined once, in `GameSorts` in Library's Contracts (`ByComplexity` and `ByPlayingTime` among them).
- The search box keeps every letter while results are still coming, however slow the connection.
- The filters, the counts, the order and the paging run in the database. The mechanism and
  owner choices are given only when asked for (`includeMechanisms`, `includeOwners`).
- `get_collection` and `GET /api/collection` also take `search` (as name), `players` (at least that many),
  `playTime` (`short`, `medium` or `long`: up to 30, 60 or 120 minutes) and `pageSize` (25 or 50; anything else is
  refused); with no `pageSize` the page is 24 games. `matching` says how many games match, and a page past the end
  gives the last.
- It is for members, names included, on the page and the API.
  Who asks is decided in this order, before anything else is checked or read: a member known by sign-in or a remembered name
  reads it, whatever link they send, and so does a member by the current link; an old link is `link-invalid` (404); signed in and never used
  the link is `members-only` (403); nobody known is `sign-in-or-name-required` (401). An AI assistant needs a member's account.

## Want to play

- "My want to play" on My account shows up to 5 games from the member's own BGG want-to-play list, then "and n more.", and says the list is changed on BGG.
- When a host searches for a game to nominate, each result shows how many members want to play it, which, and how
  many own it.
- Sheet view's Useful links lists every game members want to play, most wanted first and then by name, a page at a time,
  with how many want each and who; games nobody owns are included. It is for the same people as Collection:
  `GET /api/want-to-play`, and `get_club_want_to_play` for an assistant.

## Stats

Stats reads members' collections through Library's Contracts for the My collection tab.
