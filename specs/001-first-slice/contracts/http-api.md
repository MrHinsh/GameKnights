# HTTP API: First Slice

Minimal API endpoints under `/api`, mapped by GameKnights.Api, all thin adapters over use cases; the API description is at `/openapi/v1.json` and GameKnights.Api.Client is the typed client over it. `{link}` is the club link's signed token
(there is no tables token since 2026-12-09: the tables are on the club link). Auth: **Open** = the club link's current token, **Member** / **Organiser** =
signed in with that role. Errors use RFC 9457 problem details.

## Club link (no account)

`{link}` is the club link: one link for the whole club, the same until an organiser resets it, which
is also the invite link and opens the full attendee system (decided 2026-12-09). The routes without
`/nights/{nightId}` act on the current night; those under `/nights/{nightId}` act on any upcoming night.

| Method | Path | Auth | Purpose |
|---|---|---|---|
| GET | /n/{link} | Open | Game night page: offered games, everyone's ranked picks (first names), name list, and the tables once published (first names only) |
| POST | /n/{link}/registrations | Open | Register `{ name }` or `{ personId }` (name-only only) |
| DELETE | /n/{link}/registrations/{personId} | Open | Withdraw a name-only member |
| GET · PUT | /n/{link}/ballots/{personId} | Open | `{ ranks: [gameId], ok: [gameId], no: [gameId], teach?: { gameId: "NeedsTeach" \| "KnowsGame" } }`; `teach` is optional, holds only games in `ranks` or `ok`, and a game left out is unanswered (FR-016d) |
| GET | /n/{link}/nights | Open | Every upcoming game night (all series and one-offs), the names to pick from, and whether each night's tables are published |
| POST | /n/{link}/people | Open | Join as a name-only member `{ name }` (the club link needs no sign-in) |
| GET | /n/{link}/games/search?q= | Open | Search cached games, then BGG, to nominate without an account |
| GET | /n/{link}/nights/{nightId} | Open | One upcoming night's page, as `GET /n/{link}` |
| POST | /n/{link}/nights/{nightId}/registrations | Open | Register for that night `{ name }` or `{ personId }` |
| DELETE | /n/{link}/nights/{nightId}/registrations/{personId} | Open | Withdraw from that night |
| GET · PUT | /n/{link}/nights/{nightId}/ballots/{personId} | Open | That night's ballot |
| GET | /n/{link}/nights/{nightId}/host-call/{personId} | Open | That night's host call and the person's own nominations |
| POST | /n/{link}/nights/{nightId}/host-call/{personId}/nominations | Open | A name-only member offers to host: `{ bggId, preferred, minPlayers?, maxPlayers? }` (decided 2026-12-09: hosts need no account) |
| DELETE | /n/{link}/nights/{nightId}/host-call/{personId}/nominations/{nid} | Open | Withdraw a name-only host's nomination |
| POST | /n/{link}/nights/{nightId}/host-call/{personId}/nominations/{nid}/preferred | Open | Mark it preferred |
| PUT | /n/{link}/nights/{nightId}/host-call/{personId}/nominations/{nid}/players | Open | `{ minPlayers, maxPlayers }` (FR-037) |
| POST · DELETE | /n/{link}/nights/{nightId}/host-call/{personId}/nominations/{nid}/expansions | Open | Add `{ bggId?, name }`; remove `?name=` (FR-037) |
| PUT | /n/{link}/nights/{nightId}/host-call/{personId}/nominations/{nid}/teaching | Open | `{ teaching }`: `WatchVideo` (the default), `WillingToTeach` or `MustWatchVideo`, for a name-only host (FR-012b) |
| GET | /n/{link}/help/{screen} | Open | Plain-language help for a screen; needs no account (FR-033a) |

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
| GET | /host-call | Member | The current night's host call and the member's own nominations, each with its points (a host sees the points for their own games only) and how many of its likely players said "Needs a teach" (a count, no names; FR-016d) |
| GET | /games/search?q= | Member | Search cached games, then BGG |
| POST | /game-nights/{id}/nominations | Member | `{ gameId, preferred, minPlayers?, maxPlayers?, tutorialLink?, teaching? }`; `teaching` defaults to `WatchVideo` |
| PUT | /game-nights/{id}/nominations/{nid}/tutorial | Member | `{ tutorialLink }`: the host's tutorial link for the game (FR-012a) |
| PUT | /game-nights/{id}/nominations/{nid}/teaching | Member | `{ teaching }`: `WatchVideo` ("Watch a video", the default), `WillingToTeach` ("Willing to teach") or `MustWatchVideo` ("Must watch a video"). A suggestion only; nothing is refused because of it (FR-012b) |
| DELETE | /game-nights/{id}/nominations/{nid} | Member | Withdraw own nomination |
| POST | /game-nights/{id}/nominations/{nid}/preferred | Member | Mark a nomination preferred |
| PUT | /game-nights/{id}/nominations/{nid}/players | Member | `{ minPlayers, maxPlayers }` (FR-037) |
| POST · DELETE | /game-nights/{id}/nominations/{nid}/expansions | Member | Add `{ bggId?, name }`; remove `?name=` (FR-037) |
| PUT | /game-nights/{id}/ballots/me | Member | Own ballot, with the same optional `teach` as the club link ballot: "Needs a teach" (`NeedsTeach`) or "Knows the game" (`KnowsGame`) per listed game (FR-016d). The server never fills it in |
| GET · PUT | /me/channels | Member | Email on/off per message kind |
| GET | /club/look | — | Club name and theme, for every page's layout |

## Me (account holders, no club link)

The signed-in account holder's own journey; the MCP server's tools use these (contracts/mcp-tools.md). Each acts as the caller only, on the signed-in channel; without an account: 403 `members-only`.

| Method | Path | Returns |
| --- | --- | --- |
| GET | `/api/me` | `MeView` (id, name, role) |
| GET | `/api/me/nights` | `AttendeeNightsView`: every upcoming night; `SignedInAs` is in a night's `RegisteredIds` when you're coming |
| GET | `/api/me/nights/{id}` | `OpenLinkView` for that night |
| PUT / DELETE | `/api/me/nights/{id}/registration` | Register / withdraw yourself |
| GET / PUT | `/api/me/nights/{id}/ballot` | `BallotView`; PUT takes `BallotInput` |
| GET | `/api/me/nights/{id}/table` | `MyTableView`: your published table, or `TablesPublished: false` |

## Organisers

| Method | Path | Purpose |
|---|---|---|
| PUT | /club/settings | Club defaults: default venue, closing time, optional table limit (none by default), optional capacity limit (none by default), how phases and registration close (manual by default, or scheduled), default points per rank, newcomer nights (how many of a person's first game nights flag them as new; default 3), default selection mode and stage settings. The newcomer weight limit left this operation on 2026-12-09: it is the setting of the placement rule Newcomers off heavy games |
| PUT | /club/theme | { theme }: neutral or ssbg (FR-038) |
| GET · POST | /series | List series; create one (recurrence, venue, times, table limit, how each phase and registration closes, selection mode) |
| PUT · DELETE | /series/{id} | Change or end a series (applies from its next unopened night) |
| POST | /game-nights | Create a one-off game night (date, venue, selection mode) |
| PUT | /game-nights/{id}/settings | Change a night's venue, table limit, capacity limit, how its phases and registration close, or selection mode before it opens |
| PUT | /game-nights/{id}/seating/games-to-run | `{ count }`: the organiser sets or changes how many games run, up to the night's table limit where one is set; cleared, the strategy proposes the number |
| PUT | /game-nights/{id}/seating/points | `{ perRank: [3, 2, 1], ok: 0.5 }`: customise the points for this night; the club's values are the defaults (FR-021a) |
| POST | /game-nights/{id}/registration/close · /reopen | Close or reopen registration by hand (the default way it closes) |
| POST · PUT · DELETE | /game-nights/{id}/nominations/for/{personId} | Nominate, change or withdraw for any member, proxy, marked and audited (FR-012) |
| PUT | /members/{personId}/new | `{ isNew }`: mark or unmark a member as new, over the automatic flag; `{ isNew: null }` returns them to the automatic flag (FR-022b) |
| GET | /seating/placement-rules | The organiser's standing list: every placement rule by name, with its kind (hard or soft), its help text, whether it is built, whether it is on, its place in the order and its settings (FR-043, FR-044) |
| PUT | /seating/placement-rules | `{ rules: [{ name, on }] }`, in order: turn rules on or off and order them; audited PlacementRulesChanged (FR-043) |
| PUT | /seating/placement-rules/{name}/settings | A rule's own settings, for example `{ weightLimit: 3.0 }` for `NewcomersOffHeavyGames`; audited |
| GET · PUT | /game-nights/{id}/seating/placement-rules | Read and override the list for one night: which rules are on and their order; `PUT` with no body returns the night to the standing list; audited (FR-043) |
| GET | /seating/placement-rules/KeepApart/pairs | The Keep-apart pairs rule's admin list; organisers only (FR-046) |
| POST | /seating/placement-rules/KeepApart/pairs | `{ personA, personB }`: add a pair; 409 when it exists or names one person twice; audited |
| DELETE | /seating/placement-rules/KeepApart/pairs/{pairId} | Remove a pair; audited |
| PUT | /game-nights/{id}/nominations/{nid}/teaching/for/{personId} | `{ teaching }`: set a nomination's teaching choice for its host, proxy, marked and audited (FR-012b) |
| GET · PUT | /members/{personId}/settings | Read and change any member's settings for them, signed-in members included: display name and message choices; audited (FR-027a) |
| GET | /selection/strategies | Every stage strategy by name, with its settings and whether it is built |
| POST | /game-nights/{id}/seating/proposals | Build tables: run a named table building strategy on the night's seating snapshot, for a proposal, the strategy's draft (games that run, their number as set by the organiser or else proposed by the strategy, seats, unseated, and the strategy's own view); the night's placement rules are applied on top of the strategy, and the proposal returns each seat's rule results and the list of what the strategy could not satisfy, each with the rule and its reason (FR-045); each run publishes TablesBuilt for the audit trail; warnings returned, such as STV with 3 ranks or fewer |
| GET | /game-nights/{id}/seating/proposals/{pid}/analyses | Table analyses for a proposal, to compare drafts |
| POST | /game-nights/{id}/seating/proposals/{pid}/adopt | Make a proposal the draft |
| POST | /game-nights/{id}/cancel · /move | Calendar exceptions |
| GET | /club-link | The club link, as a path (`/n/{link}`) |
| POST | /club-link/reset | Reset the club link: a new link; the old link and every cookie bound to it stop working; audited ClubLinkReset. Returns the members view |
| POST | /game-nights/{id}/phases/{kind}/close · /extend · /reopen | Phase control. Close is how a phase ends by default (the organiser decides); extend applies to a scheduled close |
| POST | /people/name-only · /people/{id}/merge | Add and merge name-only members |
| POST | /members/{personId}/make-organiser | Make a member with an account an organiser; a name-only member is refused (`organiser-needs-account`); audited RoleChanged (FR-042). Returns the members view |
| POST | /members/{personId}/step-down | Step an organiser down to member, the caller included; refused when it would leave no organiser (`organisers-last`) or, with two or more, fewer than two (`organisers-minimum`, 409); audited RoleChanged (FR-042). Returns the members view |
| PUT | /game-nights/{id}/registrations/{personId} · /ballots/{personId} | Proxy / override |
| GET | /dashboard | Where the current night stands, and the WhatsApp reminder |
| GET | /members | The club link, members and name-only members |
| GET | /seating/current | Draft tables, the unseated list, each offered game's points, Voters by game and the strategies offered (with the default, By hand in Democracy) for the current night; the same under every strategy and before any is run |
| GET | /game-nights/{id}/seating/voters | Points and Voters by game: each offered game's points, who voted for it, their rank for it, who marked it OK, each voter's teach answer and the game's count of "Needs a teach", who is new and whether they are seated; with the library (a later feature), the other owners of a game with more voters than seats |
| POST · DELETE | /game-nights/{id}/seating/tables | By hand: add a table for an offered game and its host; drop a table |
| PUT | /game-nights/{id}/seating/games-that-run | `{ offerIds }`: the Runs tickboxes on Build tables: the offers (nominations) that run, one table each with its host seated; tables already running keep their place and seats; 409 `one-game-per-host` when a host has two, 409 `table-limit` past the night's table limit; audited GamesThatRunSet. Built in slice 1 in place of `seating/tables` |
| POST | /game-nights/{id}/seating/build | `{ strategy, gamesToRun? }` (`ByHand`, `Borda` or `Stv`; `gamesToRun` the organiser's number of games, omitted for the strategy to propose one): run a table building strategy and take its draft at once, with any warnings (STV with 3 ranks or fewer, draws); audited TablesBuilt with the strategy, number and seed. Built in slice 1 in place of proposals and adopt (comparing proposals is T134) |
| GET · PUT | /game-nights/{id}/seating/draft | Read and edit draft tables. Each seat comes back with its placement rule results (a hard rule's block as a warning, a soft rule's prefer as a hint, each with its reason) and each table with its game's teaching choice. A `PUT` that seats someone against a hard rule is never refused: the organiser can override any rule on any seat; the seat keeps its warning and the override is audited with the rule's name (FR-045a) |
| GET | /game-nights/{id}/seating/check?personId=&tableNo= | What the night's placement rules say about seating this person at this table, before the organiser does it: each rule's verdict (allow, block or prefer) and reason |
| POST | /game-nights/{id}/seating/publish | Publish (warnings returned, not blocking, seats that break a hard placement rule among them) |
| GET | /game-nights/{id}/reminder/whatsapp | Ready-to-paste text with the club link, opened on the night |
| GET | /game-nights/{id}/exports | The night on paper (FR-030), organisers only: `{ gameNightId, clubName, nightName, date, startTime, closingTime, venue, registrations: [{ name, registeredAt, channel, ranked, ok, no }], tablesPublished, tables: [{ tableNo, game, host, players }] }`, names in full, times in the club's time zone, a table's players host first. The print view (`/organiser/nights/{id}/print`) shows it |
| GET | /game-nights/{id}/exports/registrations.csv · /tables.csv | CSV downloads, UTF-8 with a byte order mark: registrations with votes (Name, Registered at, Through, 1st, 2nd, 3rd and further ranks, OK, Not for me) and the published tables, one row per player (Table, Game, Host, Player, Role; only the header until published). A field that starts with `=`, `+`, `-`, `@` or a tab is kept as text with a leading apostrophe. 403 `organisers-only`, 404 `night-not-found`. Built in slice 1 (in place of `/export/…`) |
| GET | /audit?night=&person=&kind=&from=&to=&page=&pageSize= | The audit trail, organisers only (FR-031): `{ entries: [{ at, when, actorId, actor, channel, kind, subject, before, after }], total, page, pageSize, kinds, nights, people }`, newest first. Every filter is optional: a night (entries whose subject is that night), a person (who did it or whom it was about), a kind (an action name, from `kinds`), and `from`/`to` dates (`yyyy-MM-dd`, the club's local dates, both included). `pageSize` is 1 to 200 (default 50). `actor` is a name, "Someone on the club link" or "The app"; `subject` names the night, person or game where it can. 403 `organisers-only`, 400 `dates-invalid` |

No game is chosen at voting time, so there is no operation that chooses the games that run on its
own: table building decides them with the seats (the two earlier operations, the scores read and the
games-that-run write, were removed on 2026-12-09). Later that day the organiser asked to see points
while seating by hand: each game's points now come back with Voters by game and `/seating/current`
as a view worked out by Seating, and a host gets the points for their own games with `/host-call`.
No operation takes a free-text comment.

Placement rules (decided 2026-12-09). The organiser chooses which rules apply; no member or
club link operation changes them. A rule's own admin operations sit under
`/seating/placement-rules/{name}/…` and are added through Seating's PlacementRules slot; the
rules of this slice are `KeepApart`, `NewcomersOffHeavyGames`, `NewcomersAtTeachingTables` and `NeedsATeachAtTeachingTables` (Players who need a teach at teaching tables; added 2026-12-09)
(`Fairness` is listed as not built). No operation refuses an organiser because of a rule. Keep-apart
pairs are returned to organisers only: every other caller gets a reason that does not name the pair.
Every game returned by the club link and member pages (`GET /n/{link}`, `GET /n/{link}/nights/{nightId}`,
`/host-call`) carries its teaching choice.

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
