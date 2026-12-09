# HTTP API: First Slice

Minimal API endpoints under `/api`, mapped by GameKnights.Api, all thin adapters over use cases; the API description is at `/openapi/v1.json` and GameKnights.Api.Client is the typed client over it. `{link}` is the club link's signed token;
`{tables}` a signed tables token. Auth: **Open** = the club link's current token, **Member** / **Organiser** =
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
| GET · PUT | /n/{link}/ballots/{personId} | Open | `{ ranks: [gameId], ok: [gameId], no: [gameId] }` |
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
| GET | /join/{link} | — | The club link's sign-in landing: signed in, joins with the account; otherwise goes to /n/{link} to join by name, no sign-in; ?signin=1 ("Sign in instead") starts sign-in, then joins |
| GET | /host-call | Member | The current night's host call and the member's own nominations, each with its points (a host sees the points for their own games only) |
| GET | /games/search?q= | Member | Search cached games, then BGG |
| POST | /game-nights/{id}/nominations | Member | `{ gameId, preferred, minPlayers?, maxPlayers?, tutorialLink? }` |
| PUT | /game-nights/{id}/nominations/{nid}/tutorial | Member | `{ tutorialLink }`: the host's tutorial link for the game (FR-012a) |
| DELETE | /game-nights/{id}/nominations/{nid} | Member | Withdraw own nomination |
| POST | /game-nights/{id}/nominations/{nid}/preferred | Member | Mark a nomination preferred |
| PUT | /game-nights/{id}/nominations/{nid}/players | Member | `{ minPlayers, maxPlayers }` (FR-037) |
| POST · DELETE | /game-nights/{id}/nominations/{nid}/expansions | Member | Add `{ bggId?, name }`; remove `?name=` (FR-037) |
| PUT | /game-nights/{id}/ballots/me | Member | Own ballot |
| GET · PUT | /me/channels | Member | Email on/off per message kind |
| GET | /club/look | — | Club name and theme, for every page's layout |

## Organisers

| Method | Path | Purpose |
|---|---|---|
| PUT | /club/settings | Club defaults: default venue, closing time, optional table limit (none by default), optional capacity limit (none by default), how phases and registration close (manual by default, or scheduled), default points per rank, newcomer weight limit, default selection mode and stage settings |
| PUT | /club/theme | { theme }: neutral or ssbg (FR-038) |
| GET · POST | /series | List series; create one (recurrence, venue, times, table limit, how each phase and registration closes, selection mode) |
| PUT · DELETE | /series/{id} | Change or end a series (applies from its next unopened night) |
| POST | /game-nights | Create a one-off game night (date, venue, selection mode) |
| PUT | /game-nights/{id}/settings | Change a night's venue, table limit, capacity limit, how its phases and registration close, or selection mode before it opens |
| PUT | /game-nights/{id}/seating/games-to-run | `{ count }`: the organiser sets or changes how many games run, up to the night's table limit where one is set; cleared, the strategy proposes the number |
| PUT | /game-nights/{id}/seating/points | `{ perRank: [3, 2, 1], ok: 0.5 }`: customise the points for this night; the club's values are the defaults (FR-021a) |
| POST | /game-nights/{id}/registration/close · /reopen | Close or reopen registration by hand (the default way it closes) |
| POST · PUT · DELETE | /game-nights/{id}/nominations/for/{personId} | Nominate, change or withdraw for any member, proxy, marked and audited (FR-012) |
| PUT | /members/{personId}/new | `{ isNew }`: mark or unmark a member as new (FR-022b) |
| GET · PUT | /members/{personId}/settings | Read and change any member's settings for them, signed-in members included: display name and message choices; audited (FR-027a) |
| GET | /selection/strategies | Every stage strategy by name, with its settings and whether it is built |
| POST | /game-nights/{id}/seating/proposals | Build tables: run a named table building strategy on the night's seating snapshot, for a proposal, the strategy's draft (games that run, their number as set by the organiser or else proposed by the strategy, seats, unseated, and the strategy's own view); each run publishes TablesBuilt for the audit trail; warnings returned, such as STV with 3 ranks or fewer |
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
| GET | /game-nights/{id}/seating/voters | Points and Voters by game: each offered game's points, who voted for it, their rank for it, who marked it OK, who is new and whether they are seated; with the library (a later feature), the other owners of a game with more voters than seats |
| POST · DELETE | /game-nights/{id}/seating/tables | By hand: add a table for an offered game and its host; drop a table |
| GET · PUT | /game-nights/{id}/seating/draft | Read and edit draft tables |
| POST | /game-nights/{id}/seating/publish | Publish (warnings returned, not blocking) |
| GET | /game-nights/{id}/reminder/whatsapp | Ready-to-paste text with the club link, opened on the night |
| GET | /game-nights/{id}/export/registrations.csv · /tables.csv · /print | Exports |
| GET | /audit | Audit trail |

No game is chosen at voting time, so there is no operation that chooses the games that run on its
own: table building decides them with the seats (the two earlier operations, the scores read and the
games-that-run write, were removed on 2026-12-09). Later that day the organiser asked to see points
while seating by hand: each game's points now come back with Voters by game and `/seating/current`
as a view worked out by Seating, and a host gets the points for their own games with `/host-call`.
No operation takes a free-text comment.

## Read-only tables link

| Method | Path | Auth | Purpose |
|---|---|---|---|
| GET | /t/{tables} | Signed token | Published tables, first names only, each with its game's tutorial link when the host gave one |

## Live updates

SignalR hub `/hubs/votes`: `RankedCounts(gameNightId, [{ gameId, count }])`, a change signal: pages then reload everyone's picks (FR-018).
