# Extension points and strategies

GameKnights lets each club run its nights its own way without changing code. An **extension point** is a place
where the app can work in more than one way. A **strategy** is one named way of doing it, chosen in settings.
Items marked *(later)* are planned but not built.

The aim is that every extension point offers at least two working strategies (decided 2026-12-11). Many have only
one today, such as host selection (Open host call; Raffle is later) and game offering (Host picks; Curated is
later); feature 002 closes the gap, and [docs/archive/design.md](archive/design.md#two-options-at-every-extension-point-decided-by-martin-2026-12-11)
lists each point and what is built.

## The extension points

1. **Selection mode**: the whole recipe for a night, made from points 2 to 5.
   - Democracy: hosts volunteer, each offers up to X games, players vote, and the organiser builds the tables (By hand by default).
   - Sortition *(later)*: hosts are drawn by raffle, each brings 1 game, there's no vote, and players claim seats.
   - Custom *(later)*: the club's own saved mix of stage strategies.
   - Electoral College *(later)*: players vote for hosts, and the elected hosts pick the games.
   - Curated *(later)*: the organiser or a theme curator picks every game, and players vote.
   - Rota *(later)*: hosts take turns from a fixed rota.
   - Auction *(later)*: players bid points on games, and unspent points carry over.
   - Take turns *(later)*: players pick seats in turn, those who missed out recently first.
   - Matchmaking *(later)*: no hosts; tables form from tastes, then an owner is asked to bring each game.
2. **Host selection**: who hosts.
   - Open host call (still named `Volunteer` in the code; the rename to `open-host-call` is task T219): members put themselves forward.
   - Raffle *(later)*: X hosts are drawn at random, weighted by tickets earned by attending. It adds a "Volunteer as Table Host" switch to every member's profile, the opt-in to the draw, only when the club uses it; a member without an account opts in on the club link, or an organiser sets it for them. Each member sees their own ticket count, the night page explains how hosts are drawn, and everyone's counts show once the draw is done.
   - Elected *(later)*: players vote for hosts, and the votes are counted when the host vote closes.
   - Rota *(later)*: hosts take turns in a fixed order.
   - None *(later)*: the night has no hosts.
3. **Game offering**: which games are put up.
   - Host picks: each host offers up to X games (exactly 1 in Sortition).
   - Curated *(later)*: the organiser sets the list.
   - From requests *(later)*: the games come from members' requests.
4. **Participant choice**: how players vote. Voting only collects ballots; they are assessed at table building.
   - Ranked choice: players list the games they want, in order. OK marks are available on every night; "Not for me" is hidden on nights that start as STV. For each game listed, a player can say "Needs a teach" or "Knows the game" (optional; built today; #137 removes it). In place of picks, a player can say they will play any game.
   - No choice *(later)*: no vote.
   - Approval *(later)*: players tick every game they'd play.
   - Points bidding *(later)*: players spend points on games.
5. **Table building**: decides the games that run and who sits where, together. The organiser always has the final say and publishes.
   - By hand: the organiser picks the games and seats everyone. Works with any ballot.
   - Borda: points by rank decide the games, then players are seated 1st choices first, then 2nd, and so on, then a game they marked OK. Players who will play any game are seated last and add no points.
   - STV: fills the most-wanted games first and passes their surplus on; when no game is full, drops the weakest. OK marks count as an equal last choice, a vote split equally across the OK games still running once all ranked games are out; warns when players can rank 3 or fewer games. Players who will play any game are seated last and have no vote.
   - [Choosing an autobuilder](guides/choosing-an-autobuilder.md) compares Borda and STV on the same night.
   - Players claim seats *(later)*: players pick a seat at a host's table; anyone unclaimed goes to the unseated list.
   - Take turns *(later)*: players pick seats in turn.
   - Optimiser *(later)*: finds the best overall fit.
6. **Policies** (placement rules in the code): where a person may or should sit, on top of whichever table building strategy runs. Each policy is hard (must not be broken) or soft (a preference). The organiser chooses which apply and their order, and can override any of them on any seat. They are set on one page grouped by feature, at club, series and night level: a series or night inherits the club's until changed, and freezes when a night opens. Tools: `get_policies` and `set_policies` (scope club, series or night), and `set_table_teach` for a host's table (built today; #137 removes it).
   - Keep-apart pairs (hard): two people the organiser has listed are not seated at the same table.
   - Newcomers off heavy games (soft): avoids seating a newcomer at a game at or above the weight limit where it can, unless they ranked it or are on any game and said heavy.
   - Prefer tables of at least N (soft): prefers tables of at least N players, the host included. Off until the club turns it on.
   - Newcomers at teaching tables (soft; built today; #137 removes it): prefers tables whose host is "Willing to teach".
   - Players who need a teach at teaching tables (soft; built today; #137 removes it): prefers seating a player who said "Needs a teach" for a game where its host is "Willing to teach".
   - Fairness (soft): people who missed their top choices recently get priority.
   - Sit-with *(later)* (soft): members ask to sit with someone, and organisers see the requests.
   - Mixing *(later)* (soft): prefers people who have rarely played together.
7. **Table analyses**: reports that help build tables. Visual only.
   - Demand vs seats: votes and requests for each game against its player limits.
   - Forecast tables: what the tables would look like on the votes so far.
   - Choice satisfaction *(later)*: how many players got each of their choices.
   - At risk *(later)*: tables likely to fall below their minimum.
   - Mixing *(later)*: how often people at a table have played together.
   - Fairness *(later)*: who has missed their top choices recently.
   - What-if *(later)*: previews the effect of a change.
8. **Host suggestions**: games suggested to a host to bring. Visual only.
   - Requests *(later)*: games members have asked for.
   - Most popular *(later)*: games the club most wants to play.
   - Shelf of shame *(later)*: owned games never played.
   - Fits tonight *(later)*: games that fit the expected numbers and time.
   - Not seen lately *(later)*: games the club hasn't played for a while.
   - Right size *(later)*: games whose best player count fits.
   - Newcomer-friendly *(later)*: light games that are easy to teach.
   - New on the shelf *(later)*: games recently added to collections.
9. **Ranking algorithms**: how games are ordered for each member. Visual only.
   - BGG community *(later)*: by BGG's average rating.
   - My ratings *(later)*: by the member's own ratings.
   - Similar to my favourites *(later)*: by how alike they are to games the member rates highly.
   - Friends' ratings *(later)*: by ratings from people the member plays with.
   - Taste model *(later)*: an optional AI prediction.
   - Not played yet *(later)*: games the member hasn't played first.
10. **Notification channels**: how messages reach members.
    - Email.
    - Web push.
    - Native app push *(later)*.
11. **Game reference**: where game details come from.
    - BGG XML API.
    - Recorded: game details saved from BGG, for tests and offline runs.
    - Board Game Arena *(later)*, if it has an API.
12. **Collection import**: where a member's games come from.
    - BGG collection: owned and want-to-play games, synced about once a day or on request. Ratings *(later)*.
13. **Sale listing sources** *(later)*: where the games in the For sale section come from.
    - In-app listings: what members list themselves.
    - BGG GeekMarket: what a member with a BGG username has for sale or trade on BGG, as far as BGG allows, with a link to it.

Voters by game (open a game and see everyone who voted for it) is always on the Build tables screen; it is not an
extension point.

## Where each extension point lives in the code

The app is built from **capabilities** (People, Membership, Library, GameNights, Selection, Seating, Notifications,
Stats and the SharedKernel; Stats has no extension points). The numbered list above covers the choices a club
makes; the tables also show the deployment's choices (sign-in, backups, signed links, live updates).
Each capability has **extension points**: a decision a club makes (how hosts are chosen, how tables are built) or an
outside service it uses (sign-in, game data, email). A **strategy** is one way to fill an extension point, in its own
folder `src/<Capability>/<ExtensionPoint>/<Name>/` with its code, its settings record with defaults, and its own
screens (and, later, MCP tools). The strategy used is chosen by name in settings, never in code, and anyone can
contribute a new one by pull request. Each extension point's README lists its strategies.

### People

| Extension point | What it decides | Who chooses | Strategies |
| --- | --- | --- | --- |
| [SignIn](../src/People/SignIn/README.md) | How someone proves who they are | The deployment | [Auth0](../src/People/SignIn/Auth0/README.md), [Development](../src/People/SignIn/Development/README.md) |

### Membership

| Extension point | What it decides | Who chooses | Strategies |
| --- | --- | --- | --- |
| [Backups](../src/Membership/Backups/README.md) | Where the club's backups are kept | The deployment | [AzureBlob](../src/Membership/Backups/AzureBlob/README.md) (a folder when it is not set up) |

### Library

| Extension point | What it decides | Who chooses | Strategies |
| --- | --- | --- | --- |
| [Reference](../src/Library/Reference/README.md) | Where game details come from | The deployment | [Bgg](../src/Library/Reference/Bgg/README.md), [Recorded](../src/Library/Reference/Recorded/README.md), Board Game Arena (not built) |
| Collection import | Where a member's games come from | The member | BGG collection (built in Library core, no strategy folder yet) |
| Ranking algorithms | How games are ordered for each member | The member | BGG community, My ratings, Similar to my favourites (none built) |
| Sale listing sources | Where games for sale come from | The club; a member for their own BGG listings | In-app listings, BGG GeekMarket (neither built) |

### GameNights

| Extension point | What it decides | Who chooses | Strategies |
| --- | --- | --- | --- |
| [Links](../src/GameNights/Links/README.md) | How signed links are made and read | The deployment | [DataProtection](../src/GameNights/Links/DataProtection/README.md) |

### Selection

| Extension point | What it decides | Who chooses | Strategies |
| --- | --- | --- | --- |
| [Modes](../src/Selection/Modes/README.md) | The preset naming each stage's strategy | The club (`SelectionMode`) | [Democracy](../src/Selection/Modes/Democracy/README.md), Sortition (not built), Custom (not built) |
| [HostSelection](../src/Selection/HostSelection/README.md) | Who hosts | The selection mode | [Open host call](../src/Selection/HostSelection/Volunteer/README.md) (folder still named Volunteer; moving to `src/Selection/HostSelection/OpenHostCall/`, task T219), Raffle (not built) |
| [GameOffering](../src/Selection/GameOffering/README.md) | Which games are offered | The selection mode | [HostPicks](../src/Selection/GameOffering/HostPicks/README.md), Curated (not built) |
| [ParticipantChoice](../src/Selection/ParticipantChoice/README.md) | How players say what they want | The selection mode | [RankedChoice](../src/Selection/ParticipantChoice/RankedChoice/README.md), NoChoice (not built) |
| Host suggestions | Games suggested to a host | The club | Requests (not built), Most popular (not built) |

### Seating

| Extension point | What it decides | Who chooses | Strategies |
| --- | --- | --- | --- |
| [TableBuilding](../src/Seating/TableBuilding/README.md) | Which games run and the first draft of seats | The organiser, on Build tables | [ByHand](../src/Seating/TableBuilding/ByHand/README.md) (default), [Borda](../src/Seating/TableBuilding/Borda/README.md), [Stv](../src/Seating/TableBuilding/Stv/README.md) |
| [Analyses](../src/Seating/Analyses/README.md) | What is shown beside a draft | The organiser | [DemandVsSeats](../src/Seating/Analyses/DemandVsSeats/README.md), [ForecastTables](../src/Seating/Analyses/ForecastTables/README.md) (API and MCP `get_table_analyses`; screen held until its board is approved) |
| [PlacementRules](../src/Seating/PlacementRules/README.md) (shown as Policies) | Where a person may or should sit, on top of whichever table building strategy runs | The organiser: which policies are on, their order, and an override on any seat; club, series and night levels | [KeepApart](../src/Seating/PlacementRules/KeepApart/README.md), [NewcomersOffHeavyGames](../src/Seating/PlacementRules/NewcomersOffHeavyGames/README.md), [NewcomersAtTeachingTables](../src/Seating/PlacementRules/NewcomersAtTeachingTables/README.md), [NeedsATeachAtTeachingTables](../src/Seating/PlacementRules/NeedsATeachAtTeachingTables/README.md) (the last two are built today; #137 removes them), Fairness (not built) |

### Notifications

| Extension point | What it decides | Who chooses | Strategies |
| --- | --- | --- | --- |
| [Channels](../src/Notifications/Channels/README.md) | How a message reaches a member | Each member; the deployment configures | [Email](../src/Notifications/Channels/Email/README.md), [WebPush](../src/Notifications/Channels/WebPush/README.md) |

### SharedKernel

| Extension point | What it decides | Who chooses | Strategies |
| --- | --- | --- | --- |
| [LiveUpdates](../src/SharedKernel/LiveUpdates/README.md) | How live changes reach open pages | The deployment | [SignalR](../src/SharedKernel/LiveUpdates/SignalR/README.md) |
