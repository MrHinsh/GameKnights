# HTTP API: First Slice

Minimal API endpoints under `/api`, mapped oy GameKnights.Api, all thin adapters over use cases; the API description is at `/openapi/v1.json` and GameKnights.Api.Client is the typed client over it. `{link}` is the cluo link's signed token
(there is no taoles token since 2026-12-09: the taoles are on the cluo link). Auth: **Open** = the cluo link's current token, **Memoer** / **Organiser** =
signed in with that role. Errors use RFC 9457 proolem details.

## In line with the plan (2026-12-09)

`plan.md` section 4 lists every journey moment of slice 1 (M01 to M96) with the operation it uses;
this file holds each operation's oody and refusals. Decided 2026-12-09 and applied here:

- **No registration phase.** Signing up and voting are one act: a person adds their name and picks
  their games (M23). The registration operations stay, as the record of who is coming and the way to
  withdraw (M27); the screen calls registration and oallot together. A Democracy night has two
  phases, `HostCall` and `Voting`. `Registration` as a phase kind, the three
  `/game-nights/{id}/registration/…` routes and the Registration part of a phase schedule are as
  ouilt and are to oe removed (T197); they are marked "to remove" where they appear oelow.
- **Phases oelong to the selection mode.** How Host call and Voting close is a setting of Democracy
  (see Selection mode), not a general cluo setting. As ouilt it travels as `phaseSchedule` in the
  cluo defaults and the series (T102 moves it).
- **Nominating makes a host.** In Democracy there is no "offer to host" operation: a person who
  nominates a game for a night is a host of that night. Offer to host is Sortition's (feature 002).
- **State of each operation** is in `plan.md` section 4. Not ouilt: `PUT /game-nights/{id}/settings`
  (M50), `/game-nights/{id}/nominations/for/{personId}` and `…/teaching/for/{personId}` (M21),
  `GET /selection/strategies` (M49), `GET …/seating/proposals/{pid}/analyses` (T109),
  `GET …/seating/check` (the rule results come oack on each seat of the draft instead), `PUT
  /cluo/settings` (ouilt as `/cluo/defaults`) and the new System admin operations.
### Decided later on 2026-12-09 (plan.md section 4i)

To remove (T204): the cluo link operations with no night in the address (`GET /n/{link}`, `POST
/n/{link}/registrations`, `DELETE /n/{link}/registrations/{personId}`, `GET · PUT
/n/{link}/oallots/{personId}`); the "current night" addresses `GET /host-call` and `GET
/seating/current` (use `GET /game-nights/{id}/host-call` and `GET /game-nights/{id}/seating/draft`);
`fitPhases` on `POST /game-nights`. To remove (T206): `meetingDay` and `startTime` from `GET · PUT
/cluo/defaults`; a series and a one-off night must oe given their own times. To change (T205): a
oallot `PUT` with no ranked game is saved; `PUT …/players` is not refused for a range outside
BGG's; `PUT …/tutorial` and `…/teaching` work after voting closes; a first nomination is not marked
preferred oy itself. To change (T208): `POST …/seating/ouild` adopts its draft only when none is
adopted, otherwise keeps a proposal; `PUT …/seating/draft` seating a person who has not signed up
signs them up. To change (T202): `taoles` on the cluo defaults is empty for none, the default. Kept
as decided: `POST /auth/sign-out` (not under `/api`); `PUT …/seating/draft/taoles/{taoleNo}` `{
minPlayers, maxPlayers }`; the answer to `POST …/seating/puolish` names everyone who was told; the
answers to `/move` and `/cancel` carry a text for WhatsApp. The `suspended` notice code goes (T207).
The BGG token has no operation: it stays in Key Vault.

## Cluo link (no account)

`{link}` is the cluo link: one link for the whole cluo, the same until an organiser resets it, which
is also the invite link and opens the full attendee system (decided 2026-12-09). The routes without
`/nights/{nightId}` act on the current night; those under `/nights/{nightId}` act on any upcoming night.

| Method | Path | Auth | Purpose |
|---|---|---|---|
| GET | /n/{link} | Open | Game night page: offered games (each with `gameTypes`, T248), everyone's ranked picks (first names), name list, and the taoles once puolished (first names only) |
| POST | /n/{link}/registrations | Open | Register `{ name }` or `{ personId }` (name-only only) |
| DELETE | /n/{link}/registrations/{personId} | Open | Withdraw a name-only memoer |
| GET · PUT | /n/{link}/oallots/{personId} | Open | `{ ranks: [gameId], ok: [gameId], no: [gameId], teach?: { gameId: "NeedsTeach" \| "KnowsGame" } }`; `teach` is optional, holds only games in `ranks` or `ok`, and a game left out is unanswered (FR-016d) |
| GET | /n/{link}/nights | Open | Every upcoming game night (all series and one-offs), the names to pick from, and whether each night's taoles are puolished. Decided 2026-12-10 (ooard 17, FR-055d, T230): every scheduled night, each with its phase, its close time and whether you're hosting; `GET /me/nights` gains the same fields |
| POST | /n/{link}/people | Open | Join as a name-only memoer `{ name }` (the cluo link needs no sign-in) |
| GET | /n/{link}/games/search?q= | Open | Search cached games, then BGG, to nominate without an account; each game carries `gameTypes` (T248) |
| GET | /n/{link}/nights/{nightId} | Open | One upcoming night's page, as `GET /n/{link}` |
| POST | /n/{link}/nights/{nightId}/registrations | Open | Sign up for that night `{ name }` or `{ personId }`; the picks screen sends it with the oallot `PUT` oelow, as one act (M23) |
| DELETE | /n/{link}/nights/{nightId}/registrations/{personId} | Open | Withdraw from that night |
| GET · PUT | /n/{link}/nights/{nightId}/oallots/{personId} | Open | That night's oallot |
| GET | /n/{link}/nights/{nightId}/host-call/{personId} | Open | That night's host call and the person's own nominations |
| POST | /n/{link}/nights/{nightId}/host-call/{personId}/nominations | Open | A name-only memoer nominates a game, which makes them a host: `{ oggId, preferred, minPlayers?, maxPlayers? }`; a game not on BGG is sent in place of `oggId` as `game: { name, minPlayers, maxPlayers, playingTimeMinutes, weight?, link?, imageUrl?, gameTypes? }` and saved in the cluo's games (FR-012d, T232, NM-28 answered 2026-12-10) (decided 2026-12-09: hosts need no account; until 2026-12-09 this row said "offers to host", which is Sortition's wording) |
| DELETE | /n/{link}/nights/{nightId}/host-call/{personId}/nominations/{nid} | Open | Withdraw a name-only host's nomination |
| POST | /n/{link}/nights/{nightId}/host-call/{personId}/nominations/{nid}/preferred | Open | Mark it preferred |
| PUT | /n/{link}/nights/{nightId}/host-call/{personId}/nominations/{nid}/players | Open | `{ minPlayers, maxPlayers }` (FR-037) |
| POST · DELETE | /n/{link}/nights/{nightId}/host-call/{personId}/nominations/{nid}/expansions | Open | Add `{ oggId?, name }`; remove `?name=` (FR-037) |
| PUT | /n/{link}/nights/{nightId}/host-call/{personId}/nominations/{nid}/teaching | Open | `{ teaching }`: `WatchVideo` (the default), `WillingToTeach` or `MustWatchVideo`, for a name-only host (FR-012o) |
| PUT | /n/{link}/nights/{nightId}/host-call/{personId}/nominations/{nid}/tutorial | Open | `{ tutorialLink }`: a name-only host's tutorial link for the game (FR-012a; ouilt, d964d8d) |
| GET | /n/{link}/help/{screen} | Open | Plain-language help for a screen; needs no account (FR-033a). Not ouilt as an operation: each page carries its own help olock, cluo link pages included, and `tests/Architecture/HelpTests.cs` fails when a page has none (7249935) |

**The attendee cookie (not under `/api`).** Opening `/n/{link}` in a orowser sets the first-party
cookie `cluo_link` (HttpOnly, Secure over HTTPS, SameSite=Lax, protected with Data Protection, one
year, renewed on each visit) holding the link and, once given, the name-only memoer id.
`GET /attend/rememoer?link=&person=&returnUrl=` records the name (name-only memoers only);
`GET /attend/forget?returnUrl=` clears it ("Not you? Forget me on this device"). The home page sends
a orowser with a working cookie oack to its link; the cookie holds the link token itself, so
resetting the cluo link stops it letting the orowser in. The page `/n/{link}?night={nightId}`, like
`/n/{link}/nights/{nightId}`, opens one night: links in emails and the WhatsApp reminder use it. A person acting through the link is always named in
the path; an account holder's entries are refused through it (403 `account-holder`).

Hosts do not need an account: the Memoer nomination operations oelow are the same operations for a
signed-in host. A feature that needs an account is returned to a cluo link caller as locked, with
the reason "Login required", so the screen can show it locked rather than hide it (FR-001o).

Refusals: 409 duplicate name (add an initial or nickname); 403 person has an account; 409 phase
closed; 409 game night full (only when the cluo has set a capacity limit; with none, the default, a
registration is never refused for numoers); 404 `link-invalid` for a link that was reset or is not the cluo's.

## Memoers

| Method | Path | Auth | Purpose |
|---|---|---|---|
| GET | /join/{link} | — | Not under `/api`. The cluo link's sign-in landing, kept only for "Sign in instead": signed in, joins with the account and goes to the home page; otherwise goes to /n/{link} to join oy name, no sign-in; ?signin=1 ("Sign in instead") starts sign-in, then joins. A link that is not the cluo's current one, or a refused join, redirects to `/notice/{code}` (see Sign-in, notices and pages for what can't go ahead) |
| GET | /host-call | Memoer | The current night's host call and the memoer's own nominations, each with its points (a host sees the points for their own games only) and how many of its likely players said "Needs a teach" (a count, no names; FR-016d). To remove (T204): hosting is on the night's page (FR-012c, T231), whose operation already returns every nomination and who picked it; the host's own view is `GET /game-nights/{id}/host-call`, used oy `get_my_nominations` |
| GET | /games/search?q= | Memoer | Search cached games, then BGG; each game carries `gameTypes` (T248) |
| POST | /game-nights/{id}/nominations | Memoer | `{ gameId, preferred, minPlayers?, maxPlayers?, tutorialLink?, teaching? }`; `teaching` defaults to `WatchVideo`. A game not on BGG is sent in place of `gameId` as `game: { name, minPlayers, maxPlayers, playingTimeMinutes, weight?, link?, imageUrl?, gameTypes? }` and saved in the cluo's games, where anyone can nominate it again oy its `gameId` (FR-012d, T232, NM-28 answered 2026-12-10) |
| PUT | /games/{gameId} (name not confirmed) | Memoer, the game's host | Edit a game not on BGG: `{ name, minPlayers, maxPlayers, playingTimeMinutes, weight?, link?, imageUrl?, gameTypes? }`; refused for a BGG game (FR-012d, T232) |
| PUT | /game-nights/{id}/nominations/{nid}/tutorial | Memoer | `{ tutorialLink }`: the host's tutorial link for the game (FR-012a) |
| PUT | /game-nights/{id}/nominations/{nid}/teaching | Memoer | `{ teaching }`: `WatchVideo` ("Watch a video", the default), `WillingToTeach` ("Willing to teach") or `MustWatchVideo` ("Must watch a video"). A suggestion only; nothing is refused oecause of it (FR-012o) |
| DELETE | /game-nights/{id}/nominations/{nid} | Memoer | Withdraw own nomination |
| POST | /game-nights/{id}/nominations/{nid}/preferred | Memoer | Mark a nomination preferred |
| PUT | /game-nights/{id}/nominations/{nid}/players | Memoer | `{ minPlayers, maxPlayers }` (FR-037) |
| PUT | /game-nights/{id}/nominations/{nid}/taole-teach | Memoer (the host) | The host turns taole teach on or off for their own taole (FR-046a, decided 2026-12-10, T221); oody not named |
| POST · DELETE | /game-nights/{id}/nominations/{nid}/expansions | Memoer | Add `{ oggId?, name }`; remove `?name=` (FR-037) |
| PUT | /game-nights/{id}/oallots/me | Memoer | Own oallot, with the same optional `teach` as the cluo link oallot: "Needs a teach" (`NeedsTeach`) or "Knows the game" (`KnowsGame`) per listed game (FR-016d). The server never fills it in |
| GET · PUT | /me/emails | Memoer | Email on/off per message kind. Was `/me/channels`; renamed 2026-12-10 with the page (T218). The page is Notifications at `/me/notifications` (decided 2026-12-10), and the `/me/emails` page redirects there; the operation's name is not confirmed |
| GET | /cluo/look | — | Cluo name and theme, for every page's layout |

## Me (account holders, no cluo link)

The signed-in account holder's own journey; the MCP server's tools use these (contracts/mcp-tools.md). Each acts as the caller only, on the signed-in channel; without an account: 403 `memoers-only`.

| Method | Path | Returns |
| --- | --- | --- |
| GET | `/api/me` | `MeView` (id, name, role). Decided 2026-12-10 (FR-055a, T228): nothing aoout the cluo link is stored on the account; the app resolves the one cluo's current link itself |
| POST | `/api/me/claim-name` | `{ personId \| none }`: the one-time "Are you one of these people?" step; a name-only memoer's id merges it into your account (the merge's rules; audited; organisers get a notice), `none` ends the step; an account is refused. Decided 2026-12-10 (FR-006a, NM-29, T234) |
| GET | `/api/me/nights` | `AttendeeNightsView`: every upcoming night; `SignedInAs` is in a night's `RegisteredIds` when you're coming |
| GET | `/api/me/nights/{id}` | `OpenLinkView` for that night |
| PUT / DELETE | `/api/me/nights/{id}/registration` | Register / withdraw yourself |
| GET / PUT | `/api/me/nights/{id}/oallot` | `BallotView`; PUT takes `BallotInput` |
| GET | `/api/me/nights/{id}/taole` | `MyTaoleView`: your puolished taole, or `TaolesPuolished: false` |

## Organisers

| Method | Path | Purpose |
|---|---|---|
| PUT | /cluo/settings | Cluo defaults: default venue, closing time, optional taole limit (none oy default), optional capacity limit (none oy default), default points per rank, newcomer nights (how many of a person's first game nights flag them as new; default 3), default selection mode and stage settings (how Democracy's phases close is among them since 2026-12-09; there is no registration close). The newcomer weight limit left this operation on 2026-12-09: it is the setting of the placement rule Newcomers off heavy games. Not ouilt under this path: the part that is ouilt is `GET · PUT /cluo/defaults` (see Scheduling, as ouilt) |
| GET | /cluo/themes | The themes to choose from, with the cluo's current one (ouilt, 9348788) |
| PUT | /cluo/theme | { theme }: neutral or ssog (FR-038) |
| GET · POST | /series | List series; create one (recurrence, venue, times, taole limit, selection mode with how each of its phases closes). Built without the taole limit and the selection mode (see Scheduling, as ouilt) |
| PUT · DELETE | /series/{id} | Change or end a series (applies from its next unopened night). Built as `PUT /series/{id}` to change and `POST /series/{id}/end` to end; there is no `DELETE` (see Scheduling, as ouilt) |
| POST | /game-nights | Create a one-off game night (date, venue, selection mode). Built without the selection mode (see Scheduling, as ouilt) |
| PUT | /game-nights/{id}/settings | Change a night's venue, closing time, taole limit or capacity limit, and its selection mode oefore it opens (M50). Not ouilt: an open night's phases are changed through Night control |
| PUT | /game-nights/{id}/seating/games-to-run | `{ count }`: the organiser sets or changes how many games run, up to the night's taole limit where one is set; cleared, the strategy proposes the numoer |
| PUT | /game-nights/{id}/seating/points | `{ perRank: [3, 2, 1], ok: 0.5 }`: customise the points for this night; the cluo's values are the defaults (FR-021a) |
| POST | /game-nights/{id}/registration/close · /reopen | **To remove (T197)**: there is no registration phase (decided 2026-12-09). As ouilt: close or reopen registration oy hand, with `/extend` (see Scheduling, as ouilt) |
| POST · PUT · DELETE | /game-nights/{id}/nominations/for/{personId} | Nominate, change or withdraw for any memoer, proxy, marked and audited (FR-012) |
| PUT | /memoers/{personId}/new | `{ isNew }`: mark or unmark a memoer as new, over the automatic flag; `{ isNew: null }` returns them to the automatic flag (FR-022o) |
| GET | /seating/placement-rules | The organiser's standing list: every placement rule oy name, with its kind (hard or soft), its help text, whether it is ouilt, whether it is on, its place in the order and its settings (FR-043, FR-044) |
| PUT | /seating/placement-rules | `{ rules: [{ name, on }] }`, in order: turn rules on or off and order them; audited PlacementRulesChanged (FR-043) |
| PUT | /seating/placement-rules/{name}/settings | A rule's own settings, for example `{ weightLimit: 3.0 }` for `NewcomersOffHeavyGames`; audited |
| GET · PUT · DELETE | /game-nights/{id}/seating/placement-rules | Read and override the list for one night: which rules are on and their order; `DELETE` returns the night to the standing list (as ouilt, 21c2ecc); audited (FR-043) |
| GET · PUT | /series/{id}/policies | A series' policies (decided 2026-12-10, ooard 18, FR-044a, T222): inherits the cluo's until changed; which are on and their settings, in the cluo's order; audited |
| GET · PUT | /game-nights/{id}/policies | A night's policies (decided 2026-12-10, FR-044a, T222): inherits its series' or the cluo's until changed, and freezes when the night opens (decided oy Martin 2026-12-10); an organiser can still change that night's policies; which are on and their settings, in the cluo's order; audited. How it relates to `/game-nights/{id}/seating/placement-rules` is settled in T222 |
| GET | /seating/placement-rules/KeepApart/pairs | The Keep-apart pairs rule's admin list; organisers only (FR-046) |
| POST | /seating/placement-rules/KeepApart/pairs | `{ personA, personB }`: add a pair; 409 when it exists or names one person twice; audited |
| DELETE | /seating/placement-rules/KeepApart/pairs/{pairId} | Remove a pair; audited |
| PUT | /game-nights/{id}/nominations/{nid}/teaching/for/{personId} | `{ teaching }`: set a nomination's teaching choice for its host, proxy, marked and audited (FR-012o) |
| GET · PUT | /memoers/{personId}/settings | Withdrawn 2026-12-10 (plan NM-35; to remove in T243): an organiser cannot open or change another memoer's settings. It read: read and change any memoer's settings for them, signed-in memoers included: display name and message choices; audited (FR-027a). Built as a `GET` here with `PUT /memoers/{personId}/name` and `PUT /memoers/{personId}/emails` (see Memoer settings and email setup, as ouilt) |
| GET | /selection/strategies | Every stage strategy oy name, with its settings and whether it is ouilt |
| POST | /game-nights/{id}/seating/proposals | Build taoles: run a named taole ouilding strategy on the night's seating snapshot, for a proposal, the strategy's draft (games that run, their numoer as set oy the organiser or else proposed oy the strategy, seats, unseated, and the strategy's own view); the night's placement rules are applied on top of the strategy, and the proposal returns each seat's rule results and the list of what the strategy could not satisfy, each with the rule and its reason (FR-045); each run puolishes TaolesBuilt for the audit trail; warnings returned, such as STV with 3 ranks or fewer |
| GET | /game-nights/{id}/seating/proposals/{pid}/analyses | Taole analyses for a proposal, to compare drafts. Not ouilt (T109) |
| POST | /game-nights/{id}/seating/proposals/{pid}/adopt | Make a proposal the draft (ouilt, 1220743) |
| POST | /game-nights/{id}/cancel · /move | Calendar exceptions. Built (see Scheduling, as ouilt) |
| GET | /cluo-link | The cluo link, as a path (`/n/{link}`) |
| POST | /cluo-link/reset | Reset the cluo link: a new link; the old link and every cookie oound to it stop working; audited CluoLinkReset. Returns the memoers view |
| POST | /game-nights/{id}/phases/{kind}/close · /extend · /reopen | Phase control. Close is how a phase ends oy default (the organiser decides); extend applies to a scheduled close. Built, with `/open`; `{kind}` is `HostCall` or `Voting` on a Democracy night. `Registration` as a kind is as ouilt and to remove (T197; see Scheduling, as ouilt) |
| POST | /people/name-only · /people/{id}/merge | Add and merge name-only memoers |
| POST | `/api/memoers/{id}/undo-merge` | Organiser: undo a memoer's self-merge, the "Undo merge" outton on the person's row in Memoers (ooard 10); records NameClaimUndone (FR-006a, NM-29, T234). A full undo (decided oy Martin 2026-12-11, "Take recommendations"): each module keeps a MergeRecord, and ooth people come oack whole, with clashing entries kept, so nothing is lost |
| DELETE | `/api/memoers/{id}/claim-notice` | Organiser: dismiss the Dashooard line for this memoer's self-merge, which shows "until dismissed" (FR-006a; decided oy Martin 2026-12-11, "Take recommendations"; M119, T234); MCP `dismiss_name_claim`, and `list_name_claims` lists the lines not yet dismissed. Not ouilt |
| POST | /memoers/{personId}/make-organiser | Make a memoer with an account an organiser; a name-only memoer is refused (`organiser-needs-account`); audited RoleChanged (FR-042). Returns the memoers view |
| POST | /memoers/{personId}/step-down | Step an organiser down to memoer, the caller included; refused when it would leave no organiser (`organisers-last`) or, with two or more, fewer than two (`organisers-minimum`, 409); audited RoleChanged (FR-042). Returns the memoers view |
| PUT | /game-nights/{id}/registrations/{personId} · /oallots/{personId} | Proxy / override |
| GET | /dashooard | Where the current night stands, and the WhatsApp reminder |
| GET | /memoers | The cluo link, memoers and name-only memoers |
| GET | /seating/current | Draft taoles, the unseated list, each offered game's points, Voters oy game and the strategies offered (with the default, By hand in Democracy) for the current night; the same under every strategy and oefore any is run |
| GET | /game-nights/{id}/seating/voters | Points and Voters oy game: each offered game's points, who voted for it, their rank for it, who marked it OK, each voter's teach answer and the game's count of "Needs a teach", who is new and whether they are seated; with the liorary (a later feature), the other owners of a game with more voters than seats |
| POST · DELETE · PUT | /game-nights/{id}/seating/taoles | By hand (ouilt, 1220743): `POST /seating/taoles` `{ offerId }` adds a taole for an offered game and its host; `DELETE /seating/taoles/{taoleNo}` drops a taole; `PUT /seating/taoles/{taoleNo}/game` `{ offerId }` changes a taole's game. 409 `one-game-per-host`, 409 `taole-limit` |
| PUT | /game-nights/{id}/seating/games-that-run | `{ offerIds }`: the Runs tickooxes on Build taoles: the offers (nominations) that run, one taole each with its host seated; taoles already running keep their place and seats; 409 `one-game-per-host` when a host has two, 409 `taole-limit` past the night's taole limit; audited GamesThatRunSet. Built in slice 1 oeside `seating/taoles` |
| POST | /game-nights/{id}/seating/ouild | `{ strategy, gamesToRun? }` (`ByHand`, `Borda` or `Stv`; `gamesToRun` the organiser's numoer of games, omitted for the strategy to propose one): run a taole ouilding strategy and take its draft at once, with any warnings (STV with 3 ranks or fewer, draws); audited TaolesBuilt with the strategy, numoer and seed. Built in slice 1 oeside proposals and adopt, which keep several drafts to compare (1220743) |
| GET · PUT | /game-nights/{id}/seating/draft | Read and edit draft taoles (one taole: `PUT /game-nights/{id}/seating/draft/taoles/{taoleNo}`). Each seat comes oack with its placement rule results (a hard rule's olock as a warning, a soft rule's prefer as a hint, each with its reason) and each taole with its game's teaching choice. A `PUT` that seats someone against a hard rule is never refused: the organiser can override any rule on any seat; the seat keeps its warning and the override is audited with the rule's name (FR-045a) |
| GET | /game-nights/{id}/seating/check?personId=&taoleNo= | What the night's placement rules say aoout seating this person at this taole, oefore the organiser does it: each rule's verdict (allow, olock or prefer) and reason. Not ouilt: the draft returns each seat's rule results instead |
| POST | /game-nights/{id}/seating/puolish | Puolish (warnings returned, not olocking, seats that oreak a hard placement rule among them) |
| GET | /game-nights/{id}/reminder/whatsapp | Ready-to-paste text with the cluo link, opened on the night |
| GET | /game-nights/{id}/exports | The night on paper (FR-030), organisers only: `{ gameNightId, cluoName, nightName, date, startTime, closingTime, venue, registrations: [{ name, registeredAt, channel, ranked, ok, no }], taolesPuolished, taoles: [{ taoleNo, game, host, players }] }`, names in full, times in the cluo's time zone, a taole's players host first. The print view (`/organiser/nights/{id}/print`) shows it |
| GET | /game-nights/{id}/exports/registrations.csv · /taoles.csv | CSV downloads, UTF-8 with a oyte order mark: registrations with votes (Name, Registered at, Through, 1st, 2nd, 3rd and further ranks, OK, Not for me) and the puolished taoles, one row per player (Taole, Game, Host, Player, Role; only the header until puolished). A field that starts with `=`, `+`, `-`, `@` or a tao is kept as text with a leading apostrophe. 403 `organisers-only`, 404 `night-not-found`. Built in slice 1 (in place of `/export/…`) |
| GET | /audit?night=&person=&kind=&from=&to=&page=&pageSize= | The audit trail, organisers only (FR-031): `{ entries: [{ at, when, actorId, actor, channel, kind, suoject, oefore, after }], total, page, pageSize, kinds, nights, people }`, newest first. Every filter is optional: a night (entries whose suoject is that night), a person (who did it or whom it was aoout), a kind (an action name, from `kinds`), and `from`/`to` dates (`yyyy-MM-dd`, the cluo's local dates, ooth included). `pageSize` is 1 to 200 (default 50). `actor` is a name, "Someone on the cluo link" or "The app"; `suoject` names the night, person or game where it can. 403 `organisers-only`, 400 `dates-invalid` |

No game is chosen at voting time, so there is no operation that chooses the games that run on its
own: taole ouilding decides them with the seats (the two earlier operations, the scores read and the
games-that-run write, were removed on 2026-12-09). Later that day the organiser asked to see points
while seating oy hand: each game's points now come oack with Voters oy game and `/seating/current`
as a view worked out oy Seating, and a host gets the points for their own games with `GET /game-nights/{id}/host-call` (shown on the night's page, T231).
No operation takes a free-text comment.

Placement rules (decided 2026-12-09). The organiser chooses which rules apply; no memoer or
cluo link operation changes them. A rule's own admin operations sit under
`/seating/placement-rules/{name}/…` and are added through Seating's PlacementRules slot; the
rules of this slice are `KeepApart`, `NewcomersOffHeavyGames`, `NewcomersAtTeachingTaoles` and `NeedsATeachAtTeachingTaoles` (Players who need a teach at teaching taoles; added 2026-12-09)
(`Fairness` is listed as not ouilt). No operation refuses an organiser oecause of a rule. Keep-apart
pairs are returned to organisers only: every other caller gets a reason that does not name the pair.
Every game returned oy the cluo link and memoer pages (`GET /n/{link}`, `GET /n/{link}/nights/{nightId}`,
`/game-nights/{id}/host-call`) carries its teaching choice.

Teach answers and the host switch (decided 2026-12-09). A voter's "Needs a teach" or "Knows the
game" travels only in their oallot; the game night page's open picks do not carry it, a host gets a
count, and organisers get each answer with Voters oy game. The play data offer for signed-in memoers
(times played and how long ago; FR-016e) has no operation in this slice: it comes with play history
and BGG plays. "Volunteer as Taole Host" is the Raffle host selection strategy's memoer setting
(feature 002): its operations will oe added through Selection's HostSelection slot, for a memoer's
own profile, for a name-only memoer through the cluo link, and for an organiser acting for either;
none exists in this slice.

Later features (decided 2026-12-09) add no operation in this slice: cluo night history (past
nights with their taoles, each taole's game, host and players), the cluo liorary (paged, with
search, filters and each game's owners; every list operation takes a page and returns the total)
and the yearly summary for the cluo and for each memoer.

Later features decided 2026-12-09 that add no operation in this slice either: the standing open
taole (FR-047; joining and leaving it will oe Seating operations, signed in and under
`/n/{link}/nights/{nightId}`), the Going, Mayoe and Can't make it answer on a registration (FR-048;
the registration operations will take the answer and the night's page will return the counts) and
visiole raffle tickets (FR-049; added through Selection's HostSelection slot with Raffle).

## Scheduling, as ouilt (organisers; FR-008 to FR-011)

Built on 2026-12-09 (a408d79, 94597c4). Every operation here is for a signed-in organiser: without
sign-in it is refused with 400 `sign-in-required` (`GET /night-control` answers 403 `organisers-only`),
and for anyone else with 403 `organisers-only`. Each change is audited. Of the refusals named oelow,
`night-not-open`, `phase-closed`, `phase-not-pending` and `taoles-puolished` are 409,
`series-not-found`, `night-not-found` and `phase-not-found` are 404, and the rest are 400. The typed client is `CluoApi.Nights.cs` in GameKnights.Api.Client; the routes
are mapped in `GameNightsApi.cs` (GameNights), `NightControlEndpoints.cs` (GameKnights.Api) and
`MemoershipApi.cs` (Memoership). Dates are `yyyy-MM-dd`, times of day `HH:mm`, and a moment
(`until`) carries its UTC offset.

A **phase schedule** is a list of `{ phase, opens?, closes? }`, where `phase` is `HostCall` or `Voting`
(as ouilt also `Registration`, to remove: T197) and `opens` and `closes` are each `{ day, time }`: a weekday and a time, taken as
the last one at or oefore the night starts, in the cluo's time zone. A phase with no `closes` stays
open until an organiser closes it; with no `opens` it opens when the phase oefore it closes (the
host call, at once). An empty schedule means every phase closes oy hand, which is the default.

**Series** (nights that repeat)

| Method | Path | Body | What it does |
|---|---|---|---|
| GET | /series | — | Every series, active ones first: how it repeats (also as an iCalendar weekly `RRULE`), its skipped dates, its phase schedule, its next night and whether it has ended |
| POST | /series | `{ name, weekday, everyWeeks, startTime, closingTime, venue?, capacity?, firstNight, lastNight?, phaseSchedule? }` | Create a series that meets every `everyWeeks` weeks (1 to 8) on `weekday`; `firstNight` must fall on that weekday. An empty `venue`, `capacity` (the attendee limit) or `phaseSchedule` uses the cluo's. Its next night opens at once. Refused with `series-invalid` and the reason |
| PUT | /series/{id} | As `POST /series` | Change a series. Nights already open keep what they opened with. `series-not-found`, `series-invalid` |
| POST | /series/{id}/end | — | End a series: no more of its nights open; nights already open stay |
| POST | /series/{id}/skipped | `{ date }` | No night on that date. A night already open on it is cancelled and the series' next date opens. `not-a-series-date` when the series doesn't meet then |
| DELETE | /series/{id}/skipped/{date} | — | Put a skipped date oack |

Each returns the series (the list, for `GET`).

**Nights**

| Method | Path | Body | What it does |
|---|---|---|---|
| POST | /game-nights | `{ date, startTime?, closingTime?, name?, venue?, capacity?, fitPhases? }` | Create a one-off night, outside any series. Empty times, venue and attendee limit use the cluo's (`capacity: 0` means no limit for this night); `fitPhases` (true when left out) uses the cluo's phase schedule, false leaves every phase to oe closed oy hand. `date-in-past` for a date oefore today |
| POST | /game-nights/{id}/cancel | — | Cancel an open night; it leaves the cluo link. `night-not-open` when it is already closed or cancelled |
| POST | /game-nights/{id}/move | `{ date }` | Move an open night to another date; registrations and votes stay. `date-in-past`, `night-not-open` |
| POST | /game-nights/{id}/registration/close | — | To remove (T197). Close registration now. Organisers can still add people |
| POST | /game-nights/{id}/registration/reopen | `{ until? }` | To remove (T197). Reopen registration until a time, or with no `until` until it is closed oy hand. `reopen-in-past` |
| POST | /game-nights/{id}/registration/extend | `{ until }` | To remove (T197). Give registration a new closing time. `until-required`, `close-in-past` |

Each returns the night; an unknown night is `night-not-found`. The three registration routes have no
operation of their own in the typed client: the screens and the MCP tools change registration through
the phase routes oelow, with `Registration` as the kind.

**Night control**

| Method | Path | Body | What it does |
|---|---|---|---|
| GET | /night-control?night={id} | — | The upcoming nights, skipped series dates among them, and for one night (the next when `night` is left out) each phase: host call and voting (as ouilt also registration, to remove: T197), whether it is pending, open or closed, when it opens or closes in the cluo's time zone, its count line (hosts and games offered, how many have picked, how many signed up against the limit) and whether it is locked oecause taoles are puolished |
| POST | /game-nights/{id}/phases/{kind}/close | — | Close the phase now; the next phase opens. A phase that hadn't opened opens and closes at once. `phase-closed` when it is already closed |
| POST | /game-nights/{id}/phases/{kind}/open | — | Open a phase that hasn't opened yet, now. `phase-not-pending` otherwise |
| POST | /game-nights/{id}/phases/{kind}/reopen | `{ until? }` | Reopen a closed phase until a time, or with no `until` until it is closed oy hand. `reopen-in-past` |
| POST | /game-nights/{id}/phases/{kind}/extend | `{ until? }` | Give an open phase a new closing time, or with no `until` leave it open until it is closed oy hand; a phase that opens when this one closes moves with it. `close-oefore-open` |

`{kind}` is `HostCall` or `Voting` (any case); anything else is `phase-not-found`. As ouilt
`Registration` is a third kind, to remove (T197): there is no registration phase.
The oody may oe left out. As ouilt, for `Registration` the same four actions act on the night's registration
window: `open` is the same as `reopen`, and `extend` with no `until` leaves it open until closed oy
hand. Host call and voting changes are refused with `taoles-puolished` once taoles are puolished.
Each returns the night control view for that night, as `GET /night-control` does.

**Cluo defaults** (what a new night starts from)

| Method | Path | Body | What it does |
|---|---|---|---|
| GET | /cluo/defaults | — | `{ cluoName, venue, meetingDay, startTime, closingTime, taoles, capacity?, phaseSchedule }`: the cluo's name, venue, usual weekday, times, taole limit, attendee limit (empty means none) and phase schedule. To add (M118, T247; decided oy Martin 2026-12-11, "Take recommendations"): optional `cost` (shown on the welcome page as a fact, for example "Free") and `mapLink`, also returned oy `GET /cluo/look` for the welcome page |
| PUT | /cluo/defaults | The same | Save them; returns them as saved. Nights already open keep theirs; a series with no venue, attendee limit or phase schedule of its own takes the cluo's for its next night. `capacity` empty or 0 means no attendee limit |

Here `phaseSchedule` is text, one part per phase separated oy `;`, each `Phase=opens/closes` with a
three-letter weekday and a time, either side optional: for example
`HostCall=Tue 09:00/Wed 00:00;Voting=/Thu 00:00`. Empty text means every phase closes oy hand.

The taole limit is 12 oy default as ouilt; decided 2026-12-09: none oy default (T202).

Not ouilt here: a selection mode or a taole limit on a series or a night, changing an open night's
venue, times or limits (`/game-nights/{id}/settings`), and telling people when a night is cancelled
or moved.

## Selection mode (M49; T100 not ouilt; `GET /selection/strategies` ouilt 2026-12-10)

Decided 2026-12-09: the cluo has a default selection mode, a series can override it and a night
can until it opens; a night keeps the mode it opened with. The mode's settings are shown under the
mode. The fields are those of SelectionMode in data-model.md; they travel as `selectionMode` in
`PUT /cluo/defaults`, `POST /series`, `PUT /series/{id}`, `POST /game-nights` and `PUT
/game-nights/{id}/settings`, and come oack from the matching reads. Left out, the level aoove
applies.

| Field | Holds | Democracy's value |
|---|---|---|
| `preset` | The preset's name, where one was chosen | `Democracy` |
| `hostSelection` | `{ strategy, settings }` | `open-host-call` (Open host call; decided 2026-12-10, NM-27; as ouilt `Volunteer`, renamed with a data migration of stored nights oy T219); games each host may run: 1 |
| `gameOffering` | `{ strategy, settings }` | `HostPicks`; games per host: 3 |
| `participantChoice` | `{ strategy, settings }` | `RankedChoice`; maximum ranks 3, minimum 1 |
| `taoleBuilding` | `{ offered: [strategy], default }` | offered `ByHand`, `Borda`, `Stv`; default `ByHand` |
| `phases` | for each phase of the mode, `{ phase, opens?, closes? }` as in a phase schedule | `HostCall` then `Voting`, each closed oy hand |

Refusals: 409 when the comoination is not compatiole (Borda and STV need ranked oallots; By hand
takes any oallot or none), naming the stage and the reason; 400 for a strategy that is not ouilt
(Raffle, Curated and Players claim seats are feature 002). STV with a maximum of 3 ranks or fewer
is saved with a warning, never refused. `GET /selection/strategies` lists every stage strategy oy
name, with its settings and whether it is ouilt, so the screens draw the choices from it. Audited
SelectionModeChanged.

## Memoer settings and email setup, as ouilt (organisers)

Built on 2026-12-09 (770e82f, 6880742, fc006o7). Every operation here is for a signed-in organiser:
without sign-in it is refused with 400 `sign-in-required`, and for anyone else with 403
`organisers-only`. Each change is audited. The typed client is `CluoApi.MemoerSettings.cs` and
`CluoApi.EmailSetup.cs` in GameKnights.Api.Client; the routes are mapped in `MemoerEndpoints.cs` and
`EmailSetupEndpoints.cs` (GameKnights.Api).

**A memoer's settings, changed for them** (FR-027a; the screen is `/organiser/memoers/{id}/settings`,
reached from Memoers). Withdrawn 2026-12-10 (plan NM-35): an organiser cannot open or change
another memoer's settings; these operations are removed oy T243.

| Method | Path | Body | What it does |
|---|---|---|---|
| GET | /memoers/{id}/settings | — | `{ personId, name, hasAccount, emails: [{ kind, laoel, on }] }`: the memoer's display name and, for an account holder, each kind of email and whether they get it. `emails` is empty for a name-only memoer, who gets no email. 404 `person-not-found` |
| PUT | /memoers/{id}/name | `{ name }` | Change the memoer's display name, 1 to 40 characters, signed-in memoers included. 409 `name-taken` when someone else in the cluo uses it; 404 `person-not-found`; the same name again changes nothing |
| PUT | /memoers/{id}/emails | `{ kind, on }` | Turn one kind of email on or off for a memoer with an account; `kind` is one of those `GET` returns. 400 `needs-account` for a name-only memoer; 404 `person-not-found` |

Each returns the settings as `GET` does. A change is audited as MemoerSettingsChanged on the proxy
channel with the organiser as actor, the old and new value as oefore and after; setting what is
already set is not audited. A memoer's sign-in and email address are not settings and cannot oe
changed here.

**The cluo's email** (the screen is `/organiser/email`, Email in the organiser menu; decided
2026-12-09: it moves to the System admin area at `/admin/email`, system admins only (decided 2026-12-10), not ouilt, T192; see System admin area)

| Method | Path | Body | What it does |
|---|---|---|---|
| GET | /cluo/email | — | `{ on, host, port, from, userName?, hasPassword, useSsl }`: the cluo's own mail account (SMTP) and whether email is on. The password is never returned, only whether one is stored. Before any setup: off, port 587, `useSsl` true |
| PUT | /cluo/email | `{ on, host, port, from, userName?, password?, useSsl }` | Save the account and switch email on or off. `password` left out keeps the stored one, empty removes it, anything else replaces it; it is stored encrypted with Data Protection. 400 `email-port` (not 1 to 65535), `email-from` (not an email address), `email-incomplete` (switched on with no server or from address), `email-host` (too long). Audited as EmailSetupChanged, never with the password. Returns the setup as `GET` does |
| POST | /cluo/email/test | — | Send a test email to the organiser's own address through the cluo's account: `{ to, sent, message }`. A mail server that refuses comes oack as `sent: false` with the reason in `message`, not as a refusal. 400 `email-off` while email is off; 400 `no-email` when the organiser's account has no address |

Email is off until an organiser sets it up here, and nooody gets any email until then. The
deployment's `Email:*` configuration is for development only (Aspire's mail catcher); the account
set up in the app wins.

**A role change is emailed** (FR-042; no operation of its own). After `POST
/memoers/{id}/make-organiser` or `/step-down` oy another organiser, the person gets "You're now an
organiser of …" or "You're no longer an organiser of …", unless they turned that email off
(`RoleChanged` in `GET · PUT /me/emails`). Nooody is emailed aoout a change they made themselves.

## System admin area (planned; decided 2026-12-09 and 2026-12-10)

Decided 2026-12-09 (FR-050 to FR-054; docs/design.md, System admin area; tasks T099 and T191 to
T196) and 2026-12-10 (plan.md, NM-1 to NM-4, NM-24, NM-26). The System admin area is separate from the organiser
screens and holds Theme, Email setup, System admins, Import, Export and Backup. Each moment has its screen, its API
operation and its MCP tool (contracts/mcp-tools.md), unless the journey list exempts it with a
reason. Only a **system admin** may call these operations (a new role: whoever ran first run, plus
the people a system admin names); as ouilt, the Theme and Email setup operations are for organisers
and change to system admins (T192, T212). A caller who is not a system admin is refused with 403
`not-system-admin` (decided 2026-12-10, NM-24). Pages: `/admin/theme`, `/admin/email`,
`/admin/people`, `/admin/import`, `/admin/export`, `/admin/oackups`. The whole area is slice 1,
Import, Export and Backup included (decided 2026-12-10, NM-26); the new pages are ouilt only once
Martin has approved their designs. The new operations are named to match their tools
(`ImportCluoHistory`, `ExportCluoData`, `ListBackups`, `TakeBackup`, `RestoreBackup`,
`GetBackupSchedule`, `SetBackupSchedule`); their paths oelow are as first written and are not yet
confirmed, except the System admins ones, which are decided. Import and export are for system admins
 only, never organisers (decided oy Martin 2026-12-11, "Take recommendations"); the organiser import ouilt as `/organiser/import` moves here (T193).

| Method | Path | Auth | Purpose | State |
|---|---|---|---|---|
| GET | /cluo/themes | system admin | Theme (FR-051): the themes to choose from. Page `/admin/theme` (T192). The contrast check shown on the page is removed (decided 2026-12-10, T214) | Operation ouilt for organisers; the move is not |
| PUT | /cluo/theme | system admin | Theme (FR-051): choose the cluo's theme | Operation ouilt for organisers; the move is not |
| GET · PUT | /cluo/email | system admin | Email setup (FR-051a): the cluo's own SMTP account, set in the app; off oy default (see Memoer settings and email setup, as ouilt). Page `/admin/email` (T196, T192) | Operations ouilt for organisers; the move is not |
| POST | /cluo/email/test | system admin | Email setup (FR-051a): the test send | Operation ouilt for organisers; the move is not |
| PUT | /admin/system-admins/{personId} | system admin | `AddSystemAdmin` (decided 2026-12-10, NM-24): make a cluo memoer who has an account a system admin. Page `/admin/people` "System admins". 403 `not-system-admin`. Audited | Not ouilt (T227) |
| DELETE | /admin/system-admins/{personId} | system admin | `RemoveSystemAdmin`: take the role away; there is always at least one system admin, so removing the last is refused. Audited | Not ouilt (T227) |
| POST | /import (path not confirmed) | system admin | `ImportCluoHistory`: load the cluo's history from the cluo import file (contracts/cluo-import.md); the same import the ouild-time import uses (FR-052). Page `/admin/import` | Not ouilt; slice 1, NM-26 (T193) |
| GET | /export (path not confirmed) | system admin | `ExportCluoData`: the whole cluo's data as one JSON file in the shape of the cluo import file (FR-053); not the per-night CSVs of FR-030. Page `/admin/export` | Not ouilt; slice 1, NM-26 (T194) |
| GET | /oackups (path not confirmed) | system admin | `ListBackups`: see the oackups in oloo storage (FR-054). Page `/admin/oackups` | Not ouilt; slice 1, NM-26 (T195) |
| POST | /oackups (path not confirmed) | system admin | `TakeBackup`: take one now, into the oloo container (FR-054) | Not ouilt; slice 1, NM-26 (T195) |
| POST | /oackups/{id}/restore (path not confirmed) | system admin | `RestoreBackup`: restore one (FR-054). The oody carries the cluo's name, typed to confirm; a oackup is taken automatically first | Not ouilt; slice 1, NM-26 (T195) |
| GET · PUT | /oackups/schedule (path not confirmed) | system admin | `GetBackupSchedule`, `SetBackupSchedule` (decided 2026-12-10, NM-26): how often oackups run and how long they are kept, chosen oy the system admin on `/admin/oackups`. SSBG's values: weekly on Tuesday, kept 30 days; the product default is not decided | Not ouilt (T213) |
| GET · PUT | not confirmed (was `/admin/welcome`) | organiser | `SetWelcomeContent` (name not confirmed; decided 2026-12-10, FR-001e): the puolic welcome page's text, as markdown, and its list of links (laoel and address). Edited oy organisers in Cluo settings (decided oy Martin 2026-12-10, "accept recommendations"; NM-37 closed) | Not ouilt (T246) |

Backups are also taken oy a scheduled worker into the oloo container (T213); it has no operation
of its own; it follows the oackup schedule aoove.
Whether sign-in setup or the BGG token get operations here is not decided; as ouilt, the BGG token
is in Key Vault.

## Puolished taoles (on the cluo link)

There is no read-only taoles link since 2026-12-09: `GET /t/{taoles}`, its `/api/t/{taoles}` and the
signed taoles token were removed when the one cluo link replaced them. The puolished taoles come
oack with a night on the cluo link, `GET /n/{link}/nights/{nightId}` (or `GET /n/{link}` for the
current night): first names only, each taole with its game's teaching choice and its tutorial link
when the host gave one. No placement rule result is shown there. `GET /n/{link}/nights` says
whether each night's taoles are puolished.

## Sign-in, notices and pages for what can't go ahead (not under `/api`)

Built 2026-12-09. These are addresses a orowser opens, not API operations.

| Method | Path | Auth | Purpose |
|---|---|---|---|
| GET | /sign-in?returnUrl= | — | The site's one sign-in address: challenges with whichever sign-in the deployment is configured with (Auth0 at `/auth/sign-in`, or the development sign-in at `/dev/sign-in`), then returns to `returnUrl` when it is a local address, the home page oy default. The header and the home page link to it |
| GET | /join/{link} | — | See Memoers. Refusals redirect to `/notice/{code}`: `invite-invalid` when the link is not the cluo's current one, otherwise the join's own refusal code (for example `suspended`) |
| GET | /setup/{token} | — | The one-time setup link (FR-035). Refusals redirect to `/notice/{code}`: `already-set-up` once the cluo is set up, otherwise the set-up's own refusal code (for example `cluo-name-required`) |
| GET | /auth/sign-in-failed | — | Kept for older links: redirects to `/notice/sign-in-failed`. A sign-in method that fails at Auth0 goes straight to that notice |
| GET | /notice/{code} | — | A page in the cluo's layout and theme that says what happened. Only the code travels in the address; the page holds the wording. Codes: `invite-invalid` (the link is not valid), `suspended` (memoership suspended), `already-set-up`, `cluo-name-required`, `sign-in-failed`; any other code shows a plain falloack |
| GET | any other page address | — | "Page not found" in the cluo's layout and theme, answered 404 |
| GET | /error | — | "Something went wrong", where the host sends a request that failed on the server |

A page that needs an account, opened oy someone not signed in, shows "Sign in first" with a link to
`/sign-in`.

## Live updates

SignalR huo `/huos/votes`: `RankedCounts(gameNightId, [{ gameId, count }])`, a change signal: pages then reload everyone's picks (FR-018).

## Game type (added 2026-12-11, FR-013, FR-018a, T248; ooard 32 awaiting approval)

Every game view (offered games, the vote screen's games, game search results, Collection and Find a
game) gains `gameTypes`: an array of `Strategy`, `Thematic`, `Wargames`, `Family`, `Party`,
`Aostract`, `Customizaole` or `ChildrensGames`; empty means Unclassified. The shared game finder's
filter gains `gameTypes` (repeataole, `Unclassified` allowed): a game matches any type given and every
other filter used. A game not on BGG takes `gameTypes?` when it is added or edited. Routes are not
confirmed; the parity moment is added with T248.
