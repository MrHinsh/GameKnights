# library: behaviour

What the system does. The rules for nominating a game, one not on BGG and add-ons among them, are in
[rules.md](../rules.md#hosting-and-nominations).

## Games

### What is kept

- **A game's details** (picture, players, playing time, weight, game types, mechanisms and description) are kept in the
  club's database, so pages never wait on BGG.
- **A game loaded from BGG is kept permanently.** It never expires and is not refreshed.
- **A game not on BGG** has a name, players and playing time, with weight, link, picture and game types optional. It is
  kept for anyone to nominate again, and the host who added it can change it. Its card on the Night page looks like any
  other, with a plain placeholder where it has no picture. Collection labels it "Not on BGG" and gives it no BGG link.
- **Playing time against a night's closing time** is checked by a rule in the code that no screen shows.
- **The [weight bands](../lexicon.md#games-and-history)** are defined once, in `WeightBands` in Library's Contracts.

| Field | What it says |
| --- | --- |
| `BggAnsweredAt` | When BGG answered for the game. Empty for a game not on BGG, and for one whose details BGG has not yet given |
| `FetchedAt` | When the game's details were last saved, whether from BGG, the club import or a host |
| `AddOn` | That the game is an [add-on](../lexicon.md#games-and-history). Set when it is loaded, or when a search answer lists it as one |

### Loading in the background

- **The minute worker loads every BGG game saved with `BggAnsweredAt` empty** (`ILoadImportedGames`), such as one the
  club import added from its file. Each is read from BGG once.
- **A game BGG doesn't know** keeps its details and isn't asked for again. One in a member's collection isn't asked for
  again until the site restarts.
- **A game BGG didn't answer for** is tried again. Loading carries on after a batch BGG didn't answer for, and comes
  back to it later.
- **What to skip and what to come back to** is kept in memory, behind `IGameLoadingProgress`.

### Calling BGG

- **Every BGG call goes through one gate:** one at a time, at least 5 seconds apart, a failed call included.
- **Background work also holds a lease,** `bgg-refresh`, a row in Library's own `Lease` table, so only one worker does
  it.
- **BGG's "try again" answer** is retried through the gate. The site's standard HTTP retries are off for BGG.

## Finding a game

A game is found by name or by pasting a BGG link.

- **The games the club already knows show at once,** whatever the case typed. BGG's other games are added at the end
  when it answers.
- **When BGG doesn't answer,** the club's games stay, with "Try again", which searches the club's games and BGG again.
  The API and `search_games` refuse with `bgg-unavailable`, and answer when asked for `clubGamesOnly`.
- **When BGG gives a search its answer but not the details,** the games are listed by name.
- **`otherBggGamesOnly`** gives the games that would follow the club's in the whole answer, and none for a pasted link
  to a game the club knows. Asking for it with `clubGamesOnly` is refused with `invalid-filter`.
- **Each result carries the saved game,** empty when the club doesn't know it; its id is the game's `id`.

### Pasted links

- **A link to a game the club knows** shows at once. With `clubGamesOnly`, one it doesn't know gives an empty list.
- **What counts as a link to a game on BGG** is defined once, in `BggLink` in Library's Contracts.

### Add-ons

- **A search leaves add-ons out,** and a pasted link to one is refused with `game-not-found`.
- **An add-on a host nominates by BGG id** is saved with its mark, then refused.
- **An expansion a host adds to a game** is answered from the saved game when there is one, else from BGG, and refused
  with `bgg-unavailable` when BGG doesn't answer.

### Remembered searches

BGG's answer to a search is [remembered](../architecture.md#data) until the site restarts.

- **Past the most it keeps,** the oldest goes first.
- **The same search made twice at once** asks BGG once, and one person leaving does not stop the other's.
- **A search BGG didn't answer** is asked again.
- **Nothing is kept about who searched.**

### Who can search

- **Members with an account:** `GET /api/games/search` and `search_games`; anyone else is refused with `members-only`.
- **Members by the current club link:** `GET /api/n/{link}/games/search`; any other link is refused with `link-invalid`.

## Game types

Each game carries BGG's types: Strategy, Thematic, Wargames, Family, Party, Abstract, Customizable and Children's Games,
or "Unclassified" when BGG gives none. A game not on BGG takes its host's choice. Collection and My picks show them, and
the shared finder filters by them.

## The game card and finder

- **The card** shows the game's summary; its mechanisms and description show on hover, focus or tap.
- **The finder** searches, filters (game type among others) and sorts. It is used on the Night page, My picks,
  Collection and Host games.
- **On the Night page and My picks** the offered games also filter by players and playing time, and on My picks by "hide
  what I've picked" (`OfferedGameFilters`, the same for the desktop chips and the phone's filter sheet).
- **Several values in one filter,** such as two game types or two mechanisms, show games with any of them.

## Members' collections

### Reading them

- **Saving a BGG username on My account queues a read** of that collection: owned games and want to play. From that
  moment the member's own want-to-play read gives the new username as waiting to be read, with no games.
- **An import of a club data file** can add BGG usernames for members who have none; each queues a read.
- **The minute worker reads each collection again** about a day after it was last read. `sync_my_bgg_collection` queues
  a read, done within a few minutes.
- **A username changed or removed while it is being read** takes nothing from that read. A read asked for while one is
  running is done again after it.
- **A collection BGG can't give,** for any reason, is tried again later and never holds up the others.

### Merged names

- **An account with no username** keeps a collection that came with another name still merged into it. With several
  names merged in, it has the collection of the first; when that merge is undone, it has that of the name merged in
  latest.
- **When an organiser undoes a merge into a member's account,** the account keeps the username it has at that moment, or
  none, and a username saved since is read again.

## Collection

`/collection` lists every game members own, 24 at a time, with each game's owners and who wants to play it. "Next page"
and, from page 2, "Previous page" move through them.

- **Filters:** search, game type, players, playing time, complexity (Light, Medium, Heavy, Very heavy or Not rated),
  owner and mechanism. Within a filter a game matches any value chosen; across filters it must match every one.
- **Sort:** Most wanted, By name, Complexity or Playing time. It opens By name. A game with no weight, or no playing
  time, comes last in that order. The API and `get_collection` can also sort by host. The orders are defined once, in
  `GameSorts` in Library's Contracts (`ByComplexity` and `ByPlayingTime` among them).
- **The search box** keeps every letter while results are still coming, however slow the connection.

### Who can see it

The Collection, with the names of who owns and wants each game, is for members, with or without an account, on the page
and the API. An assistant needs a member's account. Who is asking is decided in this order, before anything else is
checked or read:

| Who is asking | Answer |
| --- | --- |
| A member known by sign-in or a remembered name, whatever link they send | The Collection |
| A member by the current club link | The Collection |
| Anyone with an old link | `link-invalid` (404) |
| Someone signed in who has never used the club link | `members-only` (403) |
| Nobody known | `sign-in-or-name-required` (401) |

## Want to play

- **"My want to play"** on My account shows up to 5 games from the member's own BGG want-to-play list, then "and n
  more.", and says the list is changed on BGG.
- **Sheet view's Useful links** lists every game members want to play, most wanted first and then by name, a page at a
  time, with how many want each and who. Games nobody owns are included. It is for [the same people as the
  Collection](#who-can-see-it).
