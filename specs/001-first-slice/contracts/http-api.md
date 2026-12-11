# HTTP API: First Slice

Minimal API endpoints under `/api`, mapped by GameKnights.Api, all thin adapters over use cases; the API description is at `/openapi/v1.json` and GameKnights.Api.Client is the typed client over it. `{link}` is the club link's signed token
(there is no tables token since 2026-12-09: the tables are on the club link). Auth: **Open** = the club link's current token, **Member** / **Organiser** =
signed in with that role. Errors use RFC 9457 problem details.

## In line with the plan (2026-12-09)

`plan.md` section 4 lists every journey moment of slice 1 (M01 to M96) with the operation it uses;
this file holds each operation's body and refusals. Decided 2026-12-09 and applied here:

- **No registration phase.** Signing up and voting are one act: a person adds their name and picks
  their games (M23). The registration operations stay, as the record of who is coming and the way to
  withdraw (M27); the screen calls registration and ballot together. A Democracy night has two
  phases, `HostCall` and `Voting`. `Registration` as a phase kind, the three
  `/game-nights/{id}/registration/…` routes and the Registration part of a phase schedule are as
  built and are to be removed (T197); they are marked "to remove" where they appear below.
- **Phases belong to the selection mode.** How Host call and Voting close is a setting of Democracy
  (see Selection mode), not a general club setting. As built it travels as `phaseSchedule` in the
  club defaults and the series (T102 moves it).
- **Nominating makes a host.** In Democracy there is no "offer to host" operation: a person who
  nominates a game for a night is a host of that night. Offer to host is Sortition's (feature 002).
- **State of each operation** is in `plan.md` section 4. Not built: `PUT /game-nights/{id}/settings`
  (M50), `/game-nights/{id}/nominations/for/{personId}` and `…/teaching/for/{personId}` (M21),
  `GET /selection/strategies` (M49), `GET …/seating/proposals/{pid}/analyses` (T109),
  `GET …/seating/check` (the rule results come back on each seat of the draft instead), `PUT
  /club/settings` (built as `/club/defaults`) and the new System admin operations.
### Decided later on 2026-12-09 (plan.md section 4i)

To remove (T204): the club link operations with no night in the address (`GET /n/{link}`, `POST
/n/{link}/registrations`, `DELETE /n/{link}/registrations/{personId}`, `GET · PUT
/n/{link}/ballots/{personId}`); the "current night" addresses `GET /host-call` and `GET
/seating/current` (use `GET /game-nights/{id}/host-call` and `GET /game-nights/{id}/seating/draft`);
`fitPhases` on `POST /game-nights`. To remove (T206): `meetingDay` and `startTime` from `GET · PUT
/club/defaults`; a series and a one-off night must be given their own times. To change (T205): a
ballot `PUT` with no ranked game is saved; `PUT …/players` is not refused for a range outside
BGG's; `PUT …/tutorial` and `…/teaching` work after voting closes; a first nomination is not marked
preferred by itself. To change (T208): `POST …/seating/build` adopts its draft only when none is
adopted, otherwise keeps a proposal; `PUT …/seating/draft` seating a person who has not signed up
signs them up. To change (T202): `tables` on the club defaults is empty for none, the default. Kept
as decided: `POST /auth/sign-out` (not under `/api`); `PUT …/seating/draft/tables/{tableNo}` `{
minPlayers, maxPlayers }`; the answer to `POST …/seating/publish` names everyone who was told; the
answers to `/move` and `/cancel` carry a text for WhatsApp. The `suspended` notice code goes (T207).
The BGG token has no operation: it stays in Key Vault.

## Club link (no account)

`{link}` is the club link: one link for the whole club, the same until an organiser resets it, which
is also the invite link and opens the full attendee system (decided 2026-12-09). The routes without
`/nights/{nightId}` act on the current night; those under `/nights/{nightId}` act on any upcoming night.

| Method | Path | Auth | Purpose |
|---|---|---|---|
| GET | /n/{link} | Open | Game night page: offered games (each with `gameTypes`, T248), everyone's ranked picks (first names), name list, and the tables once published (first names only) |
| POST | /n/{link}/registrations | Open | Register `{ name }` or `{ personId }` (name-only only) |
| DELETE | /n/{link}/registrations/{personId} | Open | Withdraw a name-only member |
| GET · PUT | /n/{link}/ballots/{personId} | Open | `{ ranks: [gameId], ok: [gameId], no: [gameId], teach?: { gameId: "NeedsTeach" \| "KnowsGame" } }`; `teach` is optional, holds only games in `ranks` or `ok`, and a game left out is unanswered (FR-016d) |
| GET | /n/{link}/nights | Open | Every upcoming game night (all series and one-offs), the names to pick from, and whether each night's tables are published. Decided 2026-12-10 (board 17, FR-055d, T230): every scheduled night, each with its phase, its close time and whether you're hosting; `GET /me/nights` gains the same fields |
| POST | /n/{link}/people | Open | Join as a name-only member `{ name }` (the club link needs no sign-in) |
| GET | /n/{link}/games/search?q= | Open | Search cached games, then BGG, to nominate without an account; each game carries `gameTypes` (T248) |
| GET | /n/{link}/nights/{nightId} | Open | One upcoming night's page, as `GET /n/{link}` |
| POST | /n/{link}/nights/{nightId}/registrations | Open | Sign up for that night `{ name }` or `{ personId }`; the picks screen sends it with the ballot `PUT` below, as one act (M23) |
| DELETE | /n/{link}/nights/{nightId}/registrations/{personId} | Open | Withdraw from that night |
| GET · PUT | /n/{link}/nights/{nightId}/ballots/{personId} | Open | That night's ballot |
| GET | /n/{link}/nights/{nightId}/host-call/{personId} | Open | That night's host call and the person's own nominations |
| POST | /n/{link}/nights/{nightId}/host-call/{personId}/nominations | Open | A name-only member nominates a game, which makes them a host: `{ bggId, preferred, minPlayers?, maxPlayers? }`; a game not on BGG is sent in place of `bggId` as `game: { name, minPlayers, maxPlayers, playingTimeMinutes, weight?, link?, imageUrl?, gameTypes? }` and saved in the club's games (FR-012d, T232, NM-28 answered 2026-12-10) (decided 2026-12-09: hosts need no account; until 2026-12-09 this row said "offers to host", which is Sortition's wording) |
| DELETE | /n/{link}/nights/{nightId}/host-call/{personId}/nominations/{nid} | Open | Withdraw a name-only host's nomination |
| POST | /n/{link}/nights/{nightId}/host-call/{personId}/nominations/{nid}/preferred | Open | Mark it preferred |
| PUT | /n/{link}/nights/{nightId}/host-call/{personId}/nominations/{nid}/players | Open | `{ minPlayers, maxPlayers }` (FR-037) |
| POST · DELETE | /n/{link}/nights/{nightId}/host-call/{personId}/nominations/{nid}/expansions | Open | Add `{ bggId?, name }`; remove `?name=` (FR-037) |
| PUT | /n/{link}/nights/{nightId}/host-call/{personId}/nominations/{nid}/teaching | Open | `{ teaching }`: `WatchVideo` (the default), `WillingToTeach` or `MustWatchVideo`, for a name-only host (FR-012b) |
| PUT | /n/{link}/nights/{nightId}/host-call/{personId}/nominations/{nid}/tutorial | Open | `{ tutorialLink }`: a name-only host's tutorial link for the game (FR-012a; built, d964d8d) |
| GET | /n/{link}/help/{screen} | Open | Plain-language help for a screen; needs no account (FR-033a). Not built as an operation: each page carries its own help block, club link pages included, and `tests/Architecture/HelpTests.cs` fails when a page has none (7249935) |

**The attendee cookie (not under `/api`).** Opening `/n/{link}` in a browser sets the first-party
cookie `club_link` (HttpOnly, Secure over HTTPS, SameSite=Lax, protected with Data Protection, one
year, renewed on each visit) holding the link and, once given, the name-only member id.
`GET /attend/remember?link=&person=&returnUrl=` records the name (name-only members only);
`GET /attend/forget?returnUrl=` clears it ("Not you? Forget me on this device"). The home page sends
a browser with a working cookie back to its link; the cookie holds the link token itself, so
resetting the club link stops it letting the browser in. The page `/n/{link}?night={nightId}`, like
`/n/{link}/nights/{nightId}`, opens one night: links in emails and the WhatsApp reminder use it. A person acting through the link is always named in
the path; an account holder's entries are refused through it (403 `account-holder`).

Hosts do not need an account: the Member nomination operations below are the same operations for a
signed-in host. A feature that needs an account is returned to a club link caller as locked, with
the reason "Login required", so the screen can show it locked rather than hide it (FR-001b).

Refusals: 409 duplicate name (add an initial or nickname); 403 person has an account; 409 phase
closed; 409 game night full (only when the club has set a capacity limit; with none, the default, a
registration is never refused for numbers); 404 `link-invalid` for a link that was reset or is not the club's.

## Members

| Method | Path | Auth | Purpose |
|---|---|---|---|
| GET | /join/{link} | — | Not under `/api`. The club link's sign-in landing, kept only for "Sign in instead": signed in, joins with the account and goes to the home page; otherwise goes to /n/{link} to join by name, no sign-in; ?signin=1 ("Sign in instead") starts sign-in, then joins. A link that is not the club's current one, or a refused join, redirects to `/notice/{code}` (see Sign-in, notices and pages for what can't go ahead) |
| GET | /host-call | Member | The current night's host call and the member's own nominations, each with its points (a host sees the points for their own games only) and how many of its likely players said "Needs a teach" (a count, no names; FR-016d). To remove (T204): hosting is on the night's page (FR-012c, T231), whose operation already returns every nomination and who picked it; the host's own view is `GET /game-nights/{id}/host-call`, used by `get_my_nominations` |
| GET | /games/search?q= | Member | Search cached games, then BGG; each game carries `gameTypes` (T248) |
| POST | /game-nights/{id}/nominations | Member | `{ gameId, preferred, minPlayers?, maxPlayers?, tutorialLink?, teaching? }`; `teaching` defaults to `WatchVideo`. A game not on BGG is sent in place of `gameId` as `game: { name, minPlayers, maxPlayers, playingTimeMinutes, weight?, link?, imageUrl?, gameTypes? }` and saved in the club's games, where anyone can nominate it again by its `gameId` (FR-012d, T232, NM-28 answered 2026-12-10) |
| PUT | /games/{gameId} (name not confirmed) | Member, the game's host | Edit a game not on BGG: `{ name, minPlayers, maxPlayers, playingTimeMinutes, weight?, link?, imageUrl?, gameTypes? }`; refused for a BGG game (FR-012d, T232) |
| PUT | /game-nights/{id}/nominations/{nid}/tutorial | Member | `{ tutorialLink }`: the host's tutorial link for the game (FR-012a) |
| PUT | /game-nights/{id}/nominations/{nid}/teaching | Member | `{ teaching }`: `WatchVideo` ("Watch a video", the default), `WillingToTeach` ("Willing to teach") or `MustWatchVideo` ("Must watch a video"). A suggestion only; nothing is refused because of it (FR-012b) |
| DELETE | /game-nights/{id}/nominations/{nid} | Member | Withdraw own nomination |
| POST | /game-nights/{id}/nominations/{nid}/preferred | Member | Mark a nomination preferred |
| PUT | /game-nights/{id}/nominations/{nid}/players | Member | `{ minPlayers, maxPlayers }` (FR-037) |
| PUT | /game-nights/{id}/nominations/{nid}/table-teach | Member (the host) | The host turns table teach on or off for their own table (FR-046a, decided 2026-12-10, T221); body not named |
| POST · DELETE | /game-nights/{id}/nominations/{nid}/expansions | Member | Add `{ bggId?, name }`; remove `?name=` (FR-037) |
| PUT | /game-nights/{id}/ballots/me | Member | Own ballot, with the same optional `teach` as the club link ballot: "Needs a teach" (`NeedsTeach`) or "Knows the game" (`KnowsGame`) per listed game (FR-016d). The server never fills it in |
| GET · PUT | /me/emails | Member | Email on/off per message kind. Was `/me/channels`; renamed 2026-12-10 with the page (T218). The page is Notifications at `/me/notifications` (decided 2026-12-10), and the `/me/emails` page redirects there; the operation's name is not confirmed |
| GET | /club/look | — | Club name and theme, for every page's layout |

## Me (account holders, no club link)

The signed-in account holder's own journey; the MCP server's tools use these (contracts/mcp-tools.md). Each acts as the caller only, on the signed-in channel; without an account: 403 `members-only`.

| Method | Path | Returns |
| --- | --- | --- |
| GET | `/api/me` | `MeView` (id, name, role). Decided 2026-12-10 (FR-055a, T228): nothing about the club link is stored on the account; the app resolves the one club's current link itself |
| POST | `/api/me/claim-name` | `{ personId \| none }`: the one-time "Are you one of these people?" step; a name-only member's id merges it into your account (the merge's rules; audited; organisers get a notice), `none` ends the step; an account is refused. Decided 2026-12-10 (FR-006a, NM-29, T234) |
| GET | `/api/me/nights` | `AttendeeNightsView`: every upcoming night; `SignedInAs` is in a night's `RegisteredIds` when you're coming |
| GET | `/api/me/nights/{id}` | `OpenLinkView` for that night |
| PUT / DELETE | `/api/me/nights/{id}/registration` | Register / withdraw yourself |
| GET / PUT | `/api/me/nights/{id}/ballot` | `BallotView`; PUT takes `BallotInput` |
| GET | `/api/me/nights/{id}/table` | `MyTableView`: your published table, or `TablesPublished: false` |

## Organisers

| Method | Path | Purpose |
|---|---|---|
| PUT | /club/settings | Club defaults: default venue, closing time, optional table limit (none by default), optional capacity limit (none by default), default points per rank, newcomer nights (how many of a person's first game nights flag them as new; default 3), default selection mode and stage settings (how Democracy's phases close is among them since 2026-12-09; there is no registration close). The newcomer weight limit left this operation on 2026-12-09: it is the setting of the placement rule Newcomers off heavy games. Not built under this path: the part that is built is `GET · PUT /club/defaults` (see Scheduling, as built) |
| GET | /club/themes | The themes to choose from, with the club's current one (built, 9348788) |
| PUT | /club/theme | { theme }: neutral or ssbg (FR-038) |
| GET · POST | /series | List series; create one (recurrence, venue, times, table limit, selection mode with how each of its phases closes). Built without the table limit and the selection mode (see Scheduling, as built) |
| PUT · DELETE | /series/{id} | Change or end a series (applies from its next unopened night). Built as `PUT /series/{id}` to change and `POST /series/{id}/end` to end; there is no `DELETE` (see Scheduling, as built) |
| POST | /game-nights | Create a one-off game night (date, venue, selection mode). Built without the selection mode (see Scheduling, as built) |
| PUT | /game-nights/{id}/settings | Change a night's venue, closing time, table limit or capacity limit, and its selection mode before it opens (M50). Not built: an open night's phases are changed through Night control |
| PUT | /game-nights/{id}/seating/games-to-run | `{ count }`: the organiser sets or changes how many games run, up to the night's table limit where one is set; cleared, the strategy proposes the number |
| PUT | /game-nights/{id}/seating/points | `{ perRank: [3, 2, 1], ok: 0.5 }`: customise the points for this night; the club's values are the defaults (FR-021a) |
| POST | /game-nights/{id}/registration/close · /reopen | **To remove (T197)**: there is no registration phase (decided 2026-12-09). As built: close or reopen registration by hand, with `/extend` (see Scheduling, as built) |
| POST · PUT · DELETE | /game-nights/{id}/nominations/for/{personId} | Nominate, change or withdraw for any member, proxy, marked and audited (FR-012) |
| PUT | /members/{personId}/new | `{ isNew }`: mark or unmark a member as new, over the automatic flag; `{ isNew: null }` returns them to the automatic flag (FR-022b) |
| GET | /seating/placement-rules | The organiser's standing list: every placement rule by name, with its kind (hard or soft), its help text, whether it is built, whether it is on, its place in the order and its settings (FR-043, FR-044) |
| PUT | /seating/placement-rules | `{ rules: [{ name, on }] }`, in order: turn rules on or off and order them; audited PlacementRulesChanged (FR-043) |
| PUT | /seating/placement-rules/{name}/settings | A rule's own settings, for example `{ weightLimit: 3.0 }` for `NewcomersOffHeavyGames`; audited |
| GET · PUT · DELETE | /game-nights/{id}/seating/placement-rules | Read and override the list for one night: which rules are on and their order; `DELETE` returns the night to the standing list (as built, 21c2ecc); audited (FR-043) |
| GET · PUT | /series/{id}/policies | A series' policies (decided 2026-12-10, board 18, FR-044a, T222): inherits the club's until changed; which are on and their settings, in the club's order; audited |
| GET · PUT | /game-nights/{id}/policies | A night's policies (decided 2026-12-10, FR-044a, T222): inherits its series' or the club's until changed, and freezes when the night opens (decided by Martin 2026-12-10); an organiser can still change that night's policies; which are on and their settings, in the club's order; audited. How it relates to `/game-nights/{id}/seating/placement-rules` is settled in T222 |
| GET | /seating/placement-rules/KeepApart/pairs | The Keep-apart pairs rule's admin list; organisers only (FR-046) |
| POST | /seating/placement-rules/KeepApart/pairs | `{ personA, personB }`: add a pair; 409 when it exists or names one person twice; audited |
| DELETE | /seating/placement-rules/KeepApart/pairs/{pairId} | Remove a pair; audited |
| PUT | /game-nights/{id}/nominations/{nid}/teaching/for/{personId} | `{ teaching }`: set a nomination's teaching choice for its host, proxy, marked and audited (FR-012b) |
| GET · PUT | /members/{personId}/settings | Withdrawn 2026-12-10 (plan NM-35; to remove in T243): an organiser cannot open or change another member's settings. It read: read and change any member's settings for them, signed-in members included: display name and message choices; audited (FR-027a). Built as a `GET` here with `PUT /members/{personId}/name` and `PUT /members/{personId}/emails` (see Member settings and email setup, as built) |
| GET | /selection/strategies | Every stage strategy by name, with its settings and whether it is built |
| POST | /game-nights/{id}/seating/proposals | Build tables: run a named table building strategy on the night's seating snapshot, for a proposal, the strategy's draft (games that run, their number as set by the organiser or else proposed by the strategy, seats, unseated, and the strategy's own view); the night's placement rules are applied on top of the strategy, and the proposal returns each seat's rule results and the list of what the strategy could not satisfy, each with the rule and its reason (FR-045); each run publishes TablesBuilt for the audit trail; warnings returned, such as STV with 3 ranks or fewer. Preview (decided 2026-12-11, T254): this is the preview operation; any built strategy may be named, offered by the night or not; each proposal also returns the strategy's name and its "How it works" sentence (T118), and a strategy the ballots don't allow returns its reason (`ballots-disallow`, for example STV where OK marks were collected) instead of a draft. A proposal changes nothing until adopted; no separate `/tables/preview` operation |
| GET | /game-nights/{id}/seating/proposals/{pid}/analyses | Table analyses for a proposal, to compare drafts. Not built (T109) |
| POST | /game-nights/{id}/seating/proposals/{pid}/adopt | Make a proposal the draft (built, 1220743). Any built strategy may be adopted, offered or not, if the ballots allow it; adopting one the night did not offer is audited as a switch (T254). On Build tables this is the "Use this seating" button (boards 16 and 16b); Clear and undo then apply to the draft |
| POST | /game-nights/{id}/cancel · /move | Calendar exceptions. Built (see Scheduling, as built) |
| GET | /club-link | The club link, as a path (`/n/{link}`) |
| POST | /club-link/reset | Reset the club link: a new link; the old link and every cookie bound to it stop working; audited ClubLinkReset. Returns the members view |
| POST | /game-nights/{id}/phases/{kind}/close · /extend · /reopen | Phase control. Close is how a phase ends by default (the organiser decides); extend applies to a scheduled close. Built, with `/open`; `{kind}` is `HostCall` or `Voting` on a Democracy night. `Registration` as a kind is as built and to remove (T197; see Scheduling, as built) |
| POST | /people/name-only · /people/{id}/merge | Add and merge name-only members |
| POST | `/api/members/{id}/undo-merge` | Organiser: undo a member's self-merge, the "Undo merge" button on the person's row in Members (board 10); records NameClaimUndone (FR-006a, NM-29, T234). A full undo (decided by Martin 2026-12-11, "Take recommendations"): each module keeps a MergeRecord, and both people come back whole, with clashing entries kept, so nothing is lost |
| DELETE | `/api/members/{id}/claim-notice` | Organiser: dismiss the Dashboard line for this member's self-merge, which shows "until dismissed" (FR-006a; decided by Martin 2026-12-11, "Take recommendations"; M119, T234); MCP `dismiss_name_claim`, and `list_name_claims` lists the lines not yet dismissed. Not built |
| POST | /members/{personId}/make-organiser | Make a member with an account an organiser; a name-only member is refused (`organiser-needs-account`); audited RoleChanged (FR-042). Returns the members view |
| POST | /members/{personId}/step-down | Step an organiser down to member, the caller included; refused when it would leave no organiser (`organisers-last`) or, with two or more, fewer than two (`organisers-minimum`, 409); audited RoleChanged (FR-042). Returns the members view |
| PUT | /game-nights/{id}/registrations/{personId} · /ballots/{personId} | Proxy / override |
| GET | /dashboard | Where the current night stands, and the WhatsApp reminder |
| GET | /members | The club link, members and name-only members |
| GET | /seating/current | Draft tables, the unseated list, each offered game's points, Voters by game and the strategies offered (with the default, By hand in Democracy) for the current night; the same under every strategy and before any is run |
| GET | /game-nights/{id}/seating/voters | Points and Voters by game: each offered game's points, who voted for it, their rank for it, who marked it OK, each voter's teach answer and the game's count of "Needs a teach", who is new and whether they are seated; with the library (a later feature), the other owners of a game with more voters than seats |
| POST · DELETE · PUT | /game-nights/{id}/seating/tables | By hand (built, 1220743): `POST /seating/tables` `{ offerId }` adds a table for an offered game and its host; `DELETE /seating/tables/{tableNo}` drops a table; `PUT /seating/tables/{tableNo}/game` `{ offerId }` changes a table's game. 409 `one-game-per-host`, 409 `table-limit` |
| PUT | /game-nights/{id}/seating/games-that-run | `{ offerIds }`: the Runs tickboxes on Build tables: the offers (nominations) that run, one table each with its host seated; tables already running keep their place and seats; 409 `one-game-per-host` when a host has two, 409 `table-limit` past the night's table limit; audited GamesThatRunSet. Built in slice 1 beside `seating/tables` |
| POST | /game-nights/{id}/seating/build | `{ strategy, gamesToRun? }` (`ByHand`, `Borda` or `Stv`; `gamesToRun` the organiser's number of games, omitted for the strategy to propose one): run a table building strategy and take its draft at once, with any warnings (STV with 3 ranks or fewer, draws); audited TablesBuilt with the strategy, number and seed. Built in slice 1 beside proposals and adopt, which keep several drafts to compare (1220743) |
| GET · PUT | /game-nights/{id}/seating/draft | Read and edit draft tables (one table: `PUT /game-nights/{id}/seating/draft/tables/{tableNo}`). Each seat comes back with its placement rule results (a hard rule's block as a warning, a soft rule's prefer as a hint, each with its reason) and each table with its game's teaching choice. A `PUT` that seats someone against a hard rule is never refused: the organiser can override any rule on any seat; the seat keeps its warning and the override is audited with the rule's name (FR-045a) |
| GET | /game-nights/{id}/seating/check?personId=&tableNo= | What the night's placement rules say about seating this person at this table, before the organiser does it: each rule's verdict (allow, block or prefer) and reason. Not built: the draft returns each seat's rule results instead |
| POST | /game-nights/{id}/seating/publish | Publish (warnings returned, not blocking, seats that break a hard placement rule among them) |
| GET | /game-nights/{id}/reminder/whatsapp | Ready-to-paste text with the club link, opened on the night |
| GET | /game-nights/{id}/exports | The night on paper (FR-030), organisers only: `{ gameNightId, clubName, nightName, date, startTime, closingTime, venue, registrations: [{ name, registeredAt, channel, ranked, ok, no }], tablesPublished, tables: [{ tableNo, game, host, players }] }`, names in full, times in the club's time zone, a table's players host first. The print view (`/organiser/nights/{id}/print`) shows it |
| GET | /game-nights/{id}/exports/registrations.csv · /tables.csv | CSV downloads, UTF-8 with a byte order mark: registrations with votes (Name, Registered at, Through, 1st, 2nd, 3rd and further ranks, OK, Not for me) and the published tables, one row per player (Table, Game, Host, Player, Role; only the header until published). A field that starts with `=`, `+`, `-`, `@` or a tab is kept as text with a leading apostrophe. 403 `organisers-only`, 404 `night-not-found`. Built in slice 1 (in place of `/export/…`) |
| GET | /audit?night=&person=&kind=&from=&to=&page=&pageSize= | The audit trail, organisers only (FR-031): `{ entries: [{ at, when, actorId, actor, channel, kind, subject, before, after }], total, page, pageSize, kinds, nights, people }`, newest first. Every filter is optional: a night (entries whose subject is that night), a person (who did it or whom it was about), a kind (an action name, from `kinds`), and `from`/`to` dates (`yyyy-MM-dd`, the club's local dates, both included). `pageSize` is 1 to 200 (default 50). `actor` is a name, "Someone on the club link" or "The app"; `subject` names the night, person or game where it can. 403 `organisers-only`, 400 `dates-invalid` |

No game is chosen at voting time, so there is no operation that chooses the games that run on its
own: table building decides them with the seats (the two earlier operations, the scores read and the
games-that-run write, were removed on 2026-12-09). Later that day the organiser asked to see points
while seating by hand: each game's points now come back with Voters by game and `/seating/current`
as a view worked out by Seating, and a host gets the points for their own games with `GET /game-nights/{id}/host-call` (shown on the night's page, T231).
No operation takes a free-text comment.

Placement rules (decided 2026-12-09). The organiser chooses which rules apply; no member or
club link operation changes them. A rule's own admin operations sit under
`/seating/placement-rules/{name}/…` and are added through Seating's PlacementRules slot; the
rules of this slice are `KeepApart`, `NewcomersOffHeavyGames`, `NewcomersAtTeachingTables` and `NeedsATeachAtTeachingTables` (Players who need a teach at teaching tables; added 2026-12-09)
(`Fairness` is listed as not built). No operation refuses an organiser because of a rule. Keep-apart
pairs are returned to organisers only: every other caller gets a reason that does not name the pair.
Every game returned by the club link and member pages (`GET /n/{link}`, `GET /n/{link}/nights/{nightId}`,
`/game-nights/{id}/host-call`) carries its teaching choice.

Teach answers and the host switch (decided 2026-12-09). A voter's "Needs a teach" or "Knows the
game" travels only in their ballot; the game night page's open picks do not carry it, a host gets a
count, and organisers get each answer with Voters by game. The play data offer for signed-in members
(times played and how long ago; FR-016e) has no operation in this slice: it comes with play history
and BGG plays. "Volunteer as Table Host" is the Raffle host selection strategy's member setting
(feature 002): its operations will be added through Selection's HostSelection slot, for a member's
own profile, for a name-only member through the club link, and for an organiser acting for either;
none exists in this slice.

Later features (decided 2026-12-09) add no operation in this slice: club night history (past
nights with their tables, each table's game, host and players), the club library (paged, with
search, filters and each game's owners; every list operation takes a page and returns the total)
and the yearly summary for the club and for each member.

Later features decided 2026-12-09 that add no operation in this slice either: the standing open
table (FR-047; joining and leaving it will be Seating operations, signed in and under
`/n/{link}/nights/{nightId}`), the Going, Maybe and Can't make it answer on a registration (FR-048;
the registration operations will take the answer and the night's page will return the counts) and
visible raffle tickets (FR-049; added through Selection's HostSelection slot with Raffle).

## Scheduling, as built (organisers; FR-008 to FR-011)

Built on 2026-12-09 (a408d79, 94597c4). Every operation here is for a signed-in organiser: without
sign-in it is refused with 400 `sign-in-required` (`GET /night-control` answers 403 `organisers-only`),
and for anyone else with 403 `organisers-only`. Each change is audited. Of the refusals named below,
`night-not-open`, `phase-closed`, `phase-not-pending` and `tables-published` are 409,
`series-not-found`, `night-not-found` and `phase-not-found` are 404, and the rest are 400. The typed client is `ClubApi.Nights.cs` in GameKnights.Api.Client; the routes
are mapped in `GameNightsApi.cs` (GameNights), `NightControlEndpoints.cs` (GameKnights.Api) and
`MembershipApi.cs` (Membership). Dates are `yyyy-MM-dd`, times of day `HH:mm`, and a moment
(`until`) carries its UTC offset.

A **phase schedule** is a list of `{ phase, opens?, closes? }`, where `phase` is `HostCall` or `Voting`
(as built also `Registration`, to remove: T197) and `opens` and `closes` are each `{ day, time }`: a weekday and a time, taken as
the last one at or before the night starts, in the club's time zone. A phase with no `closes` stays
open until an organiser closes it; with no `opens` it opens when the phase before it closes (the
host call, at once). An empty schedule means every phase closes by hand, which is the default.

**Series** (nights that repeat)

| Method | Path | Body | What it does |
|---|---|---|---|
| GET | /series | — | Every series, active ones first: how it repeats (also as an iCalendar weekly `RRULE`), its skipped dates, its phase schedule, its next night and whether it has ended |
| POST | /series | `{ name, weekday, everyWeeks, startTime, closingTime, venue?, capacity?, firstNight, lastNight?, phaseSchedule? }` | Create a series that meets every `everyWeeks` weeks (1 to 8) on `weekday`; `firstNight` must fall on that weekday. An empty `venue`, `capacity` (the attendee limit) or `phaseSchedule` uses the club's. Its next night opens at once. Refused with `series-invalid` and the reason |
| PUT | /series/{id} | As `POST /series` | Change a series. Nights already open keep what they opened with. `series-not-found`, `series-invalid` |
| POST | /series/{id}/end | — | End a series: no more of its nights open; nights already open stay |
| POST | /series/{id}/skipped | `{ date }` | No night on that date. A night already open on it is cancelled and the series' next date opens. `not-a-series-date` when the series doesn't meet then |
| DELETE | /series/{id}/skipped/{date} | — | Put a skipped date back |

Each returns the series (the list, for `GET`).

**Nights**

| Method | Path | Body | What it does |
|---|---|---|---|
| POST | /game-nights | `{ date, startTime?, closingTime?, name?, venue?, capacity?, fitPhases? }` | Create a one-off night, outside any series. Empty times, venue and attendee limit use the club's (`capacity: 0` means no limit for this night); `fitPhases` (true when left out) uses the club's phase schedule, false leaves every phase to be closed by hand. `date-in-past` for a date before today |
| POST | /game-nights/{id}/cancel | — | Cancel an open night; it leaves the club link. `night-not-open` when it is already closed or cancelled |
| POST | /game-nights/{id}/move | `{ date }` | Move an open night to another date; registrations and votes stay. `date-in-past`, `night-not-open` |
| POST | /game-nights/{id}/registration/close | — | To remove (T197). Close registration now. Organisers can still add people |
| POST | /game-nights/{id}/registration/reopen | `{ until? }` | To remove (T197). Reopen registration until a time, or with no `until` until it is closed by hand. `reopen-in-past` |
| POST | /game-nights/{id}/registration/extend | `{ until }` | To remove (T197). Give registration a new closing time. `until-required`, `close-in-past` |

Each returns the night; an unknown night is `night-not-found`. The three registration routes have no
operation of their own in the typed client: the screens and the MCP tools change registration through
the phase routes below, with `Registration` as the kind.

**Night control**

| Method | Path | Body | What it does |
|---|---|---|---|
| GET | /night-control?night={id} | — | The upcoming nights, skipped series dates among them, and for one night (the next when `night` is left out) each phase: host call and voting (as built also registration, to remove: T197), whether it is pending, open or closed, when it opens or closes in the club's time zone, its count line (hosts and games offered, how many have picked, how many signed up against the limit) and whether it is locked because tables are published |
| POST | /game-nights/{id}/phases/{kind}/close | — | Close the phase now; the next phase opens. A phase that hadn't opened opens and closes at once. `phase-closed` when it is already closed |
| POST | /game-nights/{id}/phases/{kind}/open | — | Open a phase that hasn't opened yet, now. `phase-not-pending` otherwise |
| POST | /game-nights/{id}/phases/{kind}/reopen | `{ until? }` | Reopen a closed phase until a time, or with no `until` until it is closed by hand. `reopen-in-past` |
| POST | /game-nights/{id}/phases/{kind}/extend | `{ until? }` | Give an open phase a new closing time, or with no `until` leave it open until it is closed by hand; a phase that opens when this one closes moves with it. `close-before-open` |

`{kind}` is `HostCall` or `Voting` (any case); anything else is `phase-not-found`. As built
`Registration` is a third kind, to remove (T197): there is no registration phase.
The body may be left out. As built, for `Registration` the same four actions act on the night's registration
window: `open` is the same as `reopen`, and `extend` with no `until` leaves it open until closed by
hand. Host call and voting changes are refused with `tables-published` once tables are published.
Each returns the night control view for that night, as `GET /night-control` does.

**Club defaults** (what a new night starts from)

| Method | Path | Body | What it does |
|---|---|---|---|
| GET | /club/defaults | — | `{ clubName, venue, meetingDay, startTime, closingTime, tables, capacity?, phaseSchedule }`: the club's name, venue, usual weekday, times, table limit, attendee limit (empty means none) and phase schedule. To add (M118, T247; decided by Martin 2026-12-11, "Take recommendations"): optional `cost` (shown on the welcome page as a fact, for example "Free") and `mapLink`, also returned by `GET /club/look` for the welcome page |
| PUT | /club/defaults | The same | Save them; returns them as saved. Nights already open keep theirs; a series with no venue, attendee limit or phase schedule of its own takes the club's for its next night. `capacity` empty or 0 means no attendee limit |

Here `phaseSchedule` is text, one part per phase separated by `;`, each `Phase=opens/closes` with a
three-letter weekday and a time, either side optional: for example
`HostCall=Tue 09:00/Wed 00:00;Voting=/Thu 00:00`. Empty text means every phase closes by hand.

The table limit is 12 by default as built; decided 2026-12-09: none by default (T202).

Not built here: a selection mode or a table limit on a series or a night, changing an open night's
venue, times or limits (`/game-nights/{id}/settings`), and telling people when a night is cancelled
or moved.

## Selection mode (M49; T100 not built; `GET /selection/strategies` built 2026-12-10)

Decided 2026-12-09: the club has a default selection mode, a series can override it and a night
can until it opens; a night keeps the mode it opened with. The mode's settings are shown under the
mode. The fields are those of SelectionMode in data-model.md; they travel as `selectionMode` in
`PUT /club/defaults`, `POST /series`, `PUT /series/{id}`, `POST /game-nights` and `PUT
/game-nights/{id}/settings`, and come back from the matching reads. Left out, the level above
applies.

| Field | Holds | Democracy's value |
|---|---|---|
| `preset` | The preset's name, where one was chosen | `Democracy` |
| `hostSelection` | `{ strategy, settings }` | `open-host-call` (Open host call; decided 2026-12-10, NM-27; as built `Volunteer`, renamed with a data migration of stored nights by T219); games each host may run: 1 |
| `gameOffering` | `{ strategy, settings }` | `HostPicks`; games per host: 3 |
| `participantChoice` | `{ strategy, settings }` | `RankedChoice`; maximum ranks 3, minimum 1 |
| `tableBuilding` | `{ offered: [strategy], default }` | offered `ByHand`, `Borda`, `Stv`; default `ByHand` |
| `phases` | for each phase of the mode, `{ phase, opens?, closes? }` as in a phase schedule | `HostCall` then `Voting`, each closed by hand |

Refusals: 409 when the combination is not compatible (Borda and STV need ranked ballots; By hand
takes any ballot or none), naming the stage and the reason; 400 for a strategy that is not built
(Raffle, Curated and Players claim seats are feature 002). STV with a maximum of 3 ranks or fewer
is saved with a warning, never refused. `GET /selection/strategies` lists every stage strategy by
name, with its settings and whether it is built, so the screens draw the choices from it. Audited
SelectionModeChanged.

## Member settings and email setup, as built (organisers)

Built on 2026-12-09 (770e82f, 6880742, fc006b7). Every operation here is for a signed-in organiser:
without sign-in it is refused with 400 `sign-in-required`, and for anyone else with 403
`organisers-only`. Each change is audited. The typed client is `ClubApi.MemberSettings.cs` and
`ClubApi.EmailSetup.cs` in GameKnights.Api.Client; the routes are mapped in `MemberEndpoints.cs` and
`EmailSetupEndpoints.cs` (GameKnights.Api).

**A member's settings, changed for them** (FR-027a; the screen is `/organiser/members/{id}/settings`,
reached from Members). Withdrawn 2026-12-10 (plan NM-35): an organiser cannot open or change
another member's settings; these operations are removed by T243.

| Method | Path | Body | What it does |
|---|---|---|---|
| GET | /members/{id}/settings | — | `{ personId, name, hasAccount, emails: [{ kind, label, on }] }`: the member's display name and, for an account holder, each kind of email and whether they get it. `emails` is empty for a name-only member, who gets no email. 404 `person-not-found` |
| PUT | /members/{id}/name | `{ name }` | Change the member's display name, 1 to 40 characters, signed-in members included. 409 `name-taken` when someone else in the club uses it; 404 `person-not-found`; the same name again changes nothing |
| PUT | /members/{id}/emails | `{ kind, on }` | Turn one kind of email on or off for a member with an account; `kind` is one of those `GET` returns. 400 `needs-account` for a name-only member; 404 `person-not-found` |

Each returns the settings as `GET` does. A change is audited as MemberSettingsChanged on the proxy
channel with the organiser as actor, the old and new value as before and after; setting what is
already set is not audited. A member's sign-in and email address are not settings and cannot be
changed here.

**The club's email** (the screen is `/organiser/email`, Email in the organiser menu; decided
2026-12-09: it moves to the System admin area at `/admin/email`, system admins only (decided 2026-12-10), not built, T192; see System admin area)

| Method | Path | Body | What it does |
|---|---|---|---|
| GET | /club/email | — | `{ on, host, port, from, userName?, hasPassword, useSsl }`: the club's own mail account (SMTP) and whether email is on. The password is never returned, only whether one is stored. Before any setup: off, port 587, `useSsl` true |
| PUT | /club/email | `{ on, host, port, from, userName?, password?, useSsl }` | Save the account and switch email on or off. `password` left out keeps the stored one, empty removes it, anything else replaces it; it is stored encrypted with Data Protection. 400 `email-port` (not 1 to 65535), `email-from` (not an email address), `email-incomplete` (switched on with no server or from address), `email-host` (too long). Audited as EmailSetupChanged, never with the password. Returns the setup as `GET` does |
| POST | /club/email/test | — | Send a test email to the organiser's own address through the club's account: `{ to, sent, message }`. A mail server that refuses comes back as `sent: false` with the reason in `message`, not as a refusal. 400 `email-off` while email is off; 400 `no-email` when the organiser's account has no address |

Email is off until an organiser sets it up here, and nobody gets any email until then. The
deployment's `Email:*` configuration is for development only (Aspire's mail catcher); the account
set up in the app wins.

**A role change is emailed** (FR-042; no operation of its own). After `POST
/members/{id}/make-organiser` or `/step-down` by another organiser, the person gets "You're now an
organiser of …" or "You're no longer an organiser of …", unless they turned that email off
(`RoleChanged` in `GET · PUT /me/emails`). Nobody is emailed about a change they made themselves.

## System admin area (planned; decided 2026-12-09 and 2026-12-10)

Decided 2026-12-09 (FR-050 to FR-054; docs/design.md, System admin area; tasks T099 and T191 to
T196) and 2026-12-10 (plan.md, NM-1 to NM-4, NM-24, NM-26). The System admin area is separate from the organiser
screens and holds Theme, Email setup, System admins, Import, Export and Backup. Each moment has its screen, its API
operation and its MCP tool (contracts/mcp-tools.md), unless the journey list exempts it with a
reason. Only a **system admin** may call these operations (a new role: whoever ran first run, plus
the people a system admin names); as built, the Theme and Email setup operations are for organisers
and change to system admins (T192, T212). A caller who is not a system admin is refused with 403
`not-system-admin` (decided 2026-12-10, NM-24). Pages: `/admin/theme`, `/admin/email`,
`/admin/people`, `/admin/import`, `/admin/export`, `/admin/backups`. The whole area is slice 1,
Import, Export and Backup included (decided 2026-12-10, NM-26); the new pages are built only once
Martin has approved their designs. The new operations are named to match their tools
(`ImportClubHistory`, `ExportClubData`, `ListBackups`, `TakeBackup`, `RestoreBackup`,
`GetBackupSchedule`, `SetBackupSchedule`); their paths below are as first written and are not yet
confirmed, except the System admins ones, which are decided. Import and export are for system admins
 only, never organisers (decided by Martin 2026-12-11, "Take recommendations"); the organiser import built as `/organiser/import` moves here (T193).

| Method | Path | Auth | Purpose | State |
|---|---|---|---|---|
| GET | /club/themes | system admin | Theme (FR-051): the themes to choose from. Page `/admin/theme` (T192). The contrast check shown on the page is removed (decided 2026-12-10, T214) | Operation built for organisers; the move is not |
| PUT | /club/theme | system admin | Theme (FR-051): choose the club's theme | Operation built for organisers; the move is not |
| GET · PUT | /club/email | system admin | Email setup (FR-051a): the club's own SMTP account, set in the app; off by default (see Member settings and email setup, as built). Page `/admin/email` (T196, T192) | Operations built for organisers; the move is not |
| POST | /club/email/test | system admin | Email setup (FR-051a): the test send | Operation built for organisers; the move is not |
| PUT | /admin/system-admins/{personId} | system admin | `AddSystemAdmin` (decided 2026-12-10, NM-24): make a club member who has an account a system admin. Page `/admin/people` "System admins". 403 `not-system-admin`. Audited | Not built (T227) |
| DELETE | /admin/system-admins/{personId} | system admin | `RemoveSystemAdmin`: take the role away; there is always at least one system admin, so removing the last is refused. Audited | Not built (T227) |
| POST | /import (path not confirmed) | system admin | `ImportClubHistory`: load the club's history from the club import file (contracts/club-import.md); the same import the build-time import uses (FR-052). Page `/admin/import` | Not built; slice 1, NM-26 (T193) |
| GET | /export (path not confirmed) | system admin | `ExportClubData`: the whole club's data as one JSON file in the shape of the club import file (FR-053); not the per-night CSVs of FR-030. Page `/admin/export` | Not built; slice 1, NM-26 (T194) |
| GET | /backups (path not confirmed) | system admin | `ListBackups`: see the backups in blob storage (FR-054). Page `/admin/backups` | Not built; slice 1, NM-26 (T195) |
| POST | /backups (path not confirmed) | system admin | `TakeBackup`: take one now, into the blob container (FR-054) | Not built; slice 1, NM-26 (T195) |
| POST | /backups/{id}/restore (path not confirmed) | system admin | `RestoreBackup`: restore one (FR-054). The body carries the club's name, typed to confirm; a backup is taken automatically first | Not built; slice 1, NM-26 (T195) |
| GET · PUT | /backups/schedule (path not confirmed) | system admin | `GetBackupSchedule`, `SetBackupSchedule` (decided 2026-12-10, NM-26): how often backups run and how long they are kept, chosen by the system admin on `/admin/backups`. SSBG's values: weekly on Tuesday, kept 30 days; the product default is not decided | Not built (T213) |
| GET · PUT | not confirmed (was `/admin/welcome`) | organiser | `SetWelcomeContent` (name not confirmed; decided 2026-12-10, FR-001e): the public welcome page's text, as markdown, and its list of links (label and address). Edited by organisers in Club settings (decided by Martin 2026-12-10, "accept recommendations"; NM-37 closed) | Not built (T246) |

Backups are also taken by a scheduled worker into the blob container (T213); it has no operation
of its own; it follows the backup schedule above.
Whether sign-in setup or the BGG token get operations here is not decided; as built, the BGG token
is in Key Vault.

## Published tables (on the club link)

There is no read-only tables link since 2026-12-09: `GET /t/{tables}`, its `/api/t/{tables}` and the
signed tables token were removed when the one club link replaced them. The published tables come
back with a night on the club link, `GET /n/{link}/nights/{nightId}` (or `GET /n/{link}` for the
current night): first names only, each table with its game's teaching choice and its tutorial link
when the host gave one. No placement rule result is shown there. `GET /n/{link}/nights` says
whether each night's tables are published.

## Sign-in, notices and pages for what can't go ahead (not under `/api`)

Built 2026-12-09. These are addresses a browser opens, not API operations.

| Method | Path | Auth | Purpose |
|---|---|---|---|
| GET | /sign-in?returnUrl= | — | The site's one sign-in address: challenges with whichever sign-in the deployment is configured with (Auth0 at `/auth/sign-in`, or the development sign-in at `/dev/sign-in`), then returns to `returnUrl` when it is a local address, the home page by default. The header and the home page link to it |
| GET | /join/{link} | — | See Members. Refusals redirect to `/notice/{code}`: `invite-invalid` when the link is not the club's current one, otherwise the join's own refusal code (for example `suspended`) |
| GET | /setup/{token} | — | The one-time setup link (FR-035). Refusals redirect to `/notice/{code}`: `already-set-up` once the club is set up, otherwise the set-up's own refusal code (for example `club-name-required`) |
| GET | /auth/sign-in-failed | — | Kept for older links: redirects to `/notice/sign-in-failed`. A sign-in method that fails at Auth0 goes straight to that notice |
| GET | /notice/{code} | — | A page in the club's layout and theme that says what happened. Only the code travels in the address; the page holds the wording. Codes: `invite-invalid` (the link is not valid), `suspended` (membership suspended), `already-set-up`, `club-name-required`, `sign-in-failed`; any other code shows a plain fallback |
| GET | any other page address | — | "Page not found" in the club's layout and theme, answered 404 |
| GET | /error | — | "Something went wrong", where the host sends a request that failed on the server |

A page that needs an account, opened by someone not signed in, shows "Sign in first" with a link to
`/sign-in`.

## Live updates

SignalR hub `/hubs/votes`: `RankedCounts(gameNightId, [{ gameId, count }])`, a change signal: pages then reload everyone's picks (FR-018).

## Game type (added 2026-12-11, FR-013, FR-018a, T248; board 32 approved 2026-12-11)

Every game view (offered games, the vote screen's games, game search results, Collection and Find a
game) gains `gameTypes`: an array of `Strategy`, `Thematic`, `Wargames`, `Family`, `Party`,
`Abstract`, `Customizable` or `ChildrensGames`; empty means Unclassified. The shared game finder's
filter gains `gameTypes` (repeatable, `Unclassified` allowed): a game matches any type given and every
other filter used. A game not on BGG takes `gameTypes?` when it is added or edited. Routes are not
confirmed; the parity moment is added with T248.

## Past nights (decided 2026-12-11; boards 20 v2, 33 and 33b approved; T235)

| Method | Path | Auth | Purpose |
|---|---|---|---|
| GET | /past-nights?q=&year=&page= | Member | Past nights, newest first, compact rows: the date with its year, tables and people; search by game, host or player; year filter; paging. Not built |
| GET | /past-nights/{date} | Member | One past night, read only: the date with its year, venue and time; a summary; the published tables, each with its host and a player count that includes the host once; the games offered, each ran or no table; who came, by first name; previous and next nights, skipping cancelled ones. MCP `get_past_night`. Not built |

## Stats (decided 2026-12-11; boards 34 and 34b approved; T249)

| Method | Path | Auth | Purpose |
|---|---|---|---|
| GET | /stats/club?year= | Member | The club's stored stats for a year or all time, with when they were last updated. MCP `get_club_stats`. Not built |
| GET | /stats/me?year= | Member | The caller's own stored stats; "Played with most" only to that member. Includes the weight comparison: the caller's average weight against the club's, the percentile of members they play heavier than, and their monthly averages, for the year (approved 2026-12-11). MCP `get_my_stats`. Not built |
| GET | /stats/my-collection?year= | Member | The caller's own My collection stats (decided 2026-12-11): Bring next, played from your collection, in demand, and on your shelf never played here; only to that member; empty with a `noBggUsername` flag when the caller has no BGG username. MCP `get_my_collection_stats`. Not built (T253) |

Stats are stored and recomputed when what they depend on changes; reads never compute.

## Night guidance (decided 2026-12-11; boards 35 to 36b awaiting approval; T250)

| Method | Path | Auth | Purpose |
|---|---|---|---|
| GET | /nights/{id}/guide | Open (club link) | How this night works and its First steps, built from the night's snapshot and each chosen strategy's guidance. MCP `get_night_guide`. Not built |
| GET | /club/guide | Open | The same for the club's default setup (`/how-it-works`). MCP `get_club_guide`. Not built |

The night guide's page route is open (plan NM-40; proposed `/n/{link}/nights/{date}/how`).

## Sign-in and notifications email (decided by Martin 2026-12-11; FR-027b, M120, T251; board 22 v3 awaiting approval)

| Method | Path | Auth | Purpose |
|---|---|---|---|
| GET | /me | Member | `MeView` gains `signIn` (`{ provider, display }`, read only, for "Signed in with Google as {name or email}") and `notificationsEmail` (`{ address?, confirmed }`). A person is found by their Auth0 identity, never by email |
| PUT | /me/notifications-email | Member | `{ email \| null }`: set, change or clear where emails go. Defaults to the verified email from first sign-in. With none, no emails are sent. MCP `set_notifications_email`. Not built |
| POST | /me/notifications-email/confirm | Open (the link's token) | Only if plan NM-39 (a) is accepted: confirms a changed address from the link emailed to it when SMTP is configured; with no SMTP the address is stored unconfirmed. MCP `confirm_notifications_email`. Not built |

There is no operation to change the sign-in. Whether organisers see a member's notifications email is
open (NM-39 (b), proposed: no).
